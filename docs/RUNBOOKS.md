# Runbooks

Short procedures for common operations. For full setup and configuration see the [main README](../README.md).

---

## RabbitMQ

### Management UI

- **URL (local):** <http://localhost:15672>
- **Default credentials:** `guest` / `guest` (change in production; set via `RABBITMQ_DEFAULT_USER` / `RABBITMQ_DEFAULT_PASS` in Docker or your broker config.)
- **Docs:** [RabbitMQ Management](https://www.rabbitmq.com/management.html)

Use the UI to inspect queues, exchanges, connections, and message rates.

### List queues and exchanges (CLI)

From a host that can reach RabbitMQ (e.g. inside the container or with `rabbitmqctl` installed):

```bash
# List queues (name, message count, consumer count)
rabbitmqctl list_queues name messages consumers

# List exchanges
rabbitmqctl list_exchanges name type
```

### Inspect the dead-letter queue (DLQ)

Un message dont le traitement échoue est réessayé avec délai, puis copié dans une **file morte** (DLQ) propre à chaque file de consommation. Contrat : [catalogue des événements](events/catalogue-evenements.md).

- **Dead-letter exchange :** `healthy.dlx` (la file `<file>.dlq` y reste liée).
- **Nommage de la DLQ :** nom de la file principale + `.dlq` (ex. `billing.appointment.completed.dlq`).
- **Files de retry :** une file par palier distinct de `RetryDelays`, nommée `<file>.retry.<délai en ms>ms` (valeurs par défaut : `<file>.retry.5000ms`, `<file>.retry.30000ms`, `<file>.retry.120000ms`). Chaque file de retry est durable, porte un `x-message-ttl` égal à son délai et renvoie les messages expirés vers `<file>` (dead-letter vers l'exchange par défaut, routing key = `<file>`). Un message n'y reste donc que le temps du palier, puis revient dans la file principale.
- **Politique :** 1 tentative initiale puis `MaxRetryCount` retries (3 par défaut, soit 4 appels au plus). Au-delà, ou si le message est illisible (JSON invalide), le message est copié dans `<file>.dlq`, puis acquitté. **Échec définitif** (itération 02, D5) : si le gestionnaire lève une `PermanentIntegrationEventException` (un `Result` en échec de code `Validation`, donc une donnée jamais guérissable par un retry), le message va **directement** en `<file>.dlq`, sans retry ; son `x-retry-count` est celui du moment (souvent `0`) et `x-last-error` commence par le code d'erreur (`[Validation] …`). Un `NotFound`, un `Conflict` ou une erreur `Internal` restent des échecs transitoires (retry puis DLQ à l'épuisement) ; seul `Duplicate` est acquitté comme un succès.

Dans la console de management :

1. Ouvrir **Queues** et repérer la file dont le nom se termine par `.dlq`.
2. Cliquer sur la file, puis **Get messages** (mode `Nack message requeue true` pour ne pas la vider) pour lire le corps et les en-têtes.
3. Relever, dans les **Headers** :
   - `x-retry-count` : nombre de retries déjà effectués au moment de la copie (une valeur égale à `MaxRetryCount` indique un échec persistant ; absent ou `0` pour un message illisible mis directement en DLQ) ;
   - `x-last-error` : message de la dernière exception, tronqué à 1 000 caractères ;
   - `traceparent` : contexte de trace d'origine (utile pour retrouver la requête à l'origine).
4. Relever aussi les propriétés **MessageId** et **Timestamp**. La routing key affichée sur la copie est celle de la DLQ elle-même (la copie est publiée par l'exchange par défaut) : la **routing key d'origine** est celle de la liaison de la file principale, lisible dans la console (**Queues** puis `<file>` puis **Bindings**, ligne `healthy.exchange` -> `<routing key>`, ex. `appointment.completed`) ou dans le catalogue des événements.
5. Corriger la cause (base de données indisponible, donnée invalide, bogue) avant tout rejeu.

### Re-publish a message from the DLQ

**Rejeu : republier le corps, la routing key et le `MessageId` d'origine, sans l'en-tête `x-retry-count`.** Un message republié avec `x-retry-count = MaxRetryCount` retournerait immédiatement en DLQ au premier échec, et un `MessageId` différent contournerait l'idempotence du consommateur.

1. **Inspecter** le message dans la DLQ (voir ci-dessus) et noter le **corps**, la **routing key** et le **MessageId**.
2. **Rétablir la cause** de l'échec ; corriger au besoin le corps (donnée invalide). **Échec définitif** (message arrivé en DLQ sans retry, `x-last-error` de code `Validation`) : le rejeu à l'identique échouera de nouveau de la même façon ; corriger le corps (par exemple un identifiant vide) avant de republier, ou abandonner le message. Un `MessageId` déjà traité avec succès n'est pas rejoué (claim du store, voir ci-dessous) ; un échec définitif libère son claim, il peut donc être republié avec son `MessageId` d'origine une fois le corps corrigé.
3. **Publier dans le flux principal** :
   - console : **Exchanges** puis `healthy.exchange` (ou la valeur de `RabbitMQ:ExchangeName`) puis **Publish message** ;
   - **Routing key** : la routing key d'origine (liaison de la file principale, voir ci-dessus) ;
   - **Properties** : `message_id=<MessageId d'origine>` et `content_type=application/json` ;
   - **Headers** : ne **pas** ajouter `x-retry-count`, `x-last-error` ni `x-dotnet-pub-seq-no` (ne pas copier les en-têtes de la DLQ) ; `traceparent` peut être repris pour garder la trace ;
   - **Payload** : le corps JSON (camelCase), éventuellement corrigé ;
   - publier.
4. **Vérifier** que le gestionnaire a traité le message (effet métier constaté, journal du service).
5. **Retirer la copie de la DLQ** : Get messages en mode **Ack message requeue false** (message unique), ou **Purge messages** si toute la file est traitée. Sans cela, la copie resterait en DLQ.

Si le message n'est pas retraité alors que la cause est rétablie, vérifier que le `MessageId` n'a pas déjà été traité avec succès (claim d'idempotence : un doublon est acquitté sans traitement, c'est le comportement voulu). Même avec un autre `MessageId`, un événement dont l'effet métier existe déjà (même `EventId`, ou même clé naturelle : un rendez-vous pour Billing, un patient pour MedicalRecords) est acquitté sans second effet (idempotence métier, itération 02).

### Store d'idempotence des consommateurs : options `ProcessedMessages:*`

Chaque consommateur (Billing, MedicalRecords, Notification) enregistre les messages dans la table `ProcessedIntegrationMessages` de **sa** base (store durable, partagé entre instances et conservé au redémarrage). Un claim « en cours » expire vite, un message « traité » est conservé plus longtemps ; une purge supprime les lignes expirées. Section `ProcessedMessages` (valeurs par défaut du code, aucune clé n'est dans les `appsettings.json` ; toutes doivent être strictement positives) :

| Clé | Défaut | Effet |
| --- | --- | --- |
| `ProcessedMessages:ClaimTtlMinutes` | 5 | Durée d'un claim « en cours ». Un claim abandonné (instance tuée) redevient réclamable après ce délai ; **tant qu'il n'a pas expiré, la redélivrance du message n'est pas acquittée** : elle repasse par la file de retry du premier palier (sans consommer de tentative) puis est traitée après l'expiration (REV-02-001). À garder supérieure à la durée d'un traitement. |
| `ProcessedMessages:ProcessedTtlDays` | 7 | Durée de conservation d'un message « traité » (au-delà, seule la clé métier empêche le double effet). |
| `ProcessedMessages:PurgeIntervalMinutes` | 60 | Période de la purge des lignes expirées (`ProcessedMessagePurgeHostedService`). |

Une ligne dont `ProcessedAtUtc` est **nulle** est un claim « en cours » ; une ligne renseignée est un message « traité » (un message « en cours » non expiré n'est jamais acquitté sans traitement, un message « traité » l'est). Les files de retry du premier palier peuvent donc contenir temporairement des messages « en cours » : ce n'est pas un échec. Toutes les dates du store sont comparées avec l'horloge de la base.

Diagnostic : `SELECT count(*) FROM "ProcessedIntegrationMessages" WHERE "ExpiresAtUtc" < now();` (lignes en attente de purge) ; `SELECT "MessageId", "ExpiresAtUtc" FROM "ProcessedIntegrationMessages" WHERE "ProcessedAtUtc" IS NULL AND "ExpiresAtUtc" > now();` (claims en cours). Pour forcer le retraitement d'un `MessageId` précis (cas exceptionnel, après avoir vérifié l'effet métier) : `DELETE FROM "ProcessedIntegrationMessages" WHERE "MessageId" = '<MessageId>';`.

### Changer `RetryDelays` : supprimer les files d'un palier abandonné

Les files de retry sont déclarées au démarrage du consommateur pour chaque palier **courant** ; le changement de `RetryDelays` ne supprime pas les files des anciens paliers. Après modification :

1. Redémarrer les services consommateurs (les nouvelles files `<file>.retry.<ms>ms` sont créées).
2. Pour chaque palier abandonné, vérifier que sa file `<file>.retry.<ancien ms>ms` est vide (messages en attente d'expiration de leur TTL), attendre le délai du palier si nécessaire.
3. Supprimer la file : console (**Queues** puis la file puis **Delete**) ou `rabbitmqctl delete_queue <file>.retry.<ancien ms>ms`.

**Ne supprimer une ancienne file qu'une fois toutes les instances redémarrées** : pendant un redémarrage progressif, une instance encore sur l'ancienne configuration publie sa copie vers l'ancienne file. Si celle-ci a déjà été supprimée, le courtier renvoie la copie (`mandatory: true`) : l'instance journalise un avertissement (`Target queue … does not exist (copy returned by the broker); redeclaring it and retrying the copy once.`), **recrée la file** (déclaration idempotente, mêmes arguments) et retente la copie une seule fois. Aucun message n'est perdu et le nombre d'appels du gestionnaire reste borné (au plus `MaxRetryCount + 1`). L'ancienne file réapparaît donc tant qu'une instance tourne encore sur l'ancienne configuration : la supprimer de nouveau une fois toutes les instances redémarrées. Une DLQ supprimée est recréée de la même façon (avec sa liaison à `healthy.dlx`). Si la redéclaration échoue aussi sans fermer le canal, l'original n'est jamais acquitté : l'instance journalise en `Critical` (`Could not publish the copy to …; requeueing the original message after …`), attend 1 s puis le remet en file (au plus environ une redélivrance par seconde pour la file, sur l'instance). Si l'échec ferme le canal (cas d'une erreur de déclaration, par exemple `PRECONDITION_FAILED` sur des arguments différents), les deux journaux `Critical` apparaissent à la suite et le `nack` échoue aussi : l'instance journalise en `Critical` (`Could not nack the original message after a failed copy to …; the channel is closed …`), le courtier remet le message en file (aucune perte), mais **le consommateur de cette file reste arrêté sur l'instance jusqu'à son redémarrage**. Corriger alors la file en cause à la main (la vider puis la supprimer pour la laisser se recréer), puis **redémarrer l'instance**. Si l'hôte s'arrête pendant l'attente de 1 s (déploiement, redémarrage), l'attente est interrompue et l'échec du `nack` est journalisé en `Information` (`…the host is stopping…`) : sans objet.

Une file supprimée alors qu'elle contient encore des messages perd ces messages : ne la supprimer qu'une fois vide. Ne jamais modifier les arguments de `<file>` ni de `<file>.dlq` (le courtier répond `PRECONDITION_FAILED` ; en cas de besoin, vider puis supprimer la file concernée avant de la laisser se recréer).

---

## Outbox processor

The outbox processor runs **inside each API process** that uses the outbox (Appointment, Billing, Patient, Staff, Inventory, MedicalRecords). It is a hosted service that polls the outbox table and publishes to RabbitMQ.

- **“Restart the outbox processor”** = restart the API host (e.g. restart the app, pod, or container). There is no separate process.
- **Config:** `OutboxProcessor` section: `BatchSize` (capped at 100), `IntervalSeconds`, `MaxPublishAttempts`, `LeaseSeconds` (durée du bail, 60 par défaut, doit être > 0). See [README – Outbox failure policy](../README.md#communication-between-services) and each API’s `appsettings.json`.

### Bail des lignes (`LockedUntilUtc` / `LockedBy`)

Plusieurs instances d'un même service peuvent tourner côte à côte : chaque lot est **réservé** par un bail avant publication (`UPDATE … FOR UPDATE SKIP LOCKED`), ce qui évite la double publication.

- Table `OutboxMessages` de chaque service producteur, colonnes ajoutées par la migration `AddOutboxLease` :
  - `LockedUntilUtc` : fin du bail (nul = ligne libre) ;
  - `LockedBy` : identifiant de l'instance (`<MachineName>:<guid>`), pour diagnostic.
- Une ligne est publiable si `ProcessedAtUtc` est nul, que `AttemptCount` est sous `MaxPublishAttempts` (si configuré) et que `LockedUntilUtc` est nul ou échu. Après une publication, réussie ou non, l'instance qui détient le bail le remet à nul ; une instance qui a perdu son bail (repris par une autre) ne touche ni au bail ni aux compteurs de la ligne (`MarkFailedAsync` est conditionné à `LockedBy`).
- **Si une instance est tuée en plein lot**, ses lignes se débloquent seules à l'expiration du bail (`LeaseSeconds`). Pour les débloquer sans attendre, relever d'abord l'identifiant de l'instance **arrêtée** :

```sql
SELECT DISTINCT "LockedBy" FROM "OutboxMessages"
WHERE "ProcessedAtUtc" IS NULL AND "LockedUntilUtc" > now();
```

puis remettre à nul **uniquement** ses lignes (l'identifiant `<MachineName>:<guid>` est celui de l'instance morte ; le `<guid>` change à chaque démarrage, une instance redémarrée a donc un nouvel identifiant) :

```sql
UPDATE "OutboxMessages" SET "LockedUntilUtc" = NULL, "LockedBy" = NULL
WHERE "ProcessedAtUtc" IS NULL AND "LockedUntilUtc" IS NOT NULL
  AND "LockedBy" = '<MachineName>:<guid de l''instance arrêtée>';
```

**Ne jamais exécuter cette requête sans le filtre `LockedBy` quand d'autres instances tournent** : elle libérerait aussi les lignes qu'une instance vivante est en train de publier, qu'une autre instance publierait alors une seconde fois (doublon que le bail doit empêcher).

- **Message « Lease guard » dans les journaux** : `Lease guard: batch interrupted after N/M messages …` (niveau Warning). Le lot a dépassé la moitié du bail ; le processeur s'arrête pour ne pas publier des lignes qu'une autre instance pourrait réserver. Un message voisin, `Lease guard: publication of outbox message … exceeded the remaining half lease`, indique qu'**une seule publication** a dépassé la mi-bail (courtier dégradé) : elle est annulée, n'est pas comptée en échec (`AttemptCount` inchangé) et la ligne est reprise à l'expiration du bail. **Aucune action requise** : les lignes restantes sont reprises automatiquement à l'expiration du bail. Si le message est fréquent, augmenter `LeaseSeconds` ou réduire `BatchSize` (la publication est plus lente que prévu : courtier ou réseau dégradé).
- Lignes en échec : `AttemptCount` augmente et `Error` porte la dernière erreur ; à la reprise du courtier, la ligne est republiée avec le même `MessageId` (= `Id` de la ligne).

---

## Database migrations

Run EF Core migrations **per service** from the repository root. Use the same commands as in the [Quick start – Run migrations](../README.md#quick-start-first-time-setup):

```bash
cd Healthy.Patient/src/Healthy.Patient.Api && dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj && cd ../../..
cd Healthy.Staff/src/Healthy.Staff.Api && dotnet ef database update --project ../Healthy.Staff.Infrastructure/Healthy.Staff.Infrastructure.csproj && cd ../../..
cd Healthy.Billing/src/Healthy.Billing.Api && dotnet ef database update --project ../Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj && cd ../../..
cd Healthy.Inventory/src/Healthy.Inventory.Api && dotnet ef database update --project ../Healthy.Inventory.Infrastructure/Healthy.Inventory.Infrastructure.csproj && cd ../../..
cd Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api && dotnet ef database update --project ../Healthy.MedicalRecords.Infrastructure/Healthy.MedicalRecords.Infrastructure.csproj && cd ../../..
cd Healthy.Appointment/src/Healthy.Appointment.Api && dotnet ef database update --project ../Healthy.Appointment.Infrastructure/Healthy.Appointment.Infrastructure.csproj && cd ../../..
cd Healthy.Notification/src/Healthy.Notification.Api && dotnet ef database update --project ../Healthy.Notification.Infrastructure/Healthy.Notification.Infrastructure.csproj && cd ../../..
```

Requires the EF Core tool: `dotnet tool install --global dotnet-ef`. Ensure the correct connection string (env or config) for the environment before running.

**Pile complète en conteneurs (itération 06, Task 6).** Le service `migrations` de `docker-compose.full.yml` (image construite par `docker/migrations/Dockerfile`) applique les migrations des 7 services à chaque démarrage de la pile, avant les API (*bundles* `dotnet ef migrations bundle`, un par service, exécutés en séquence par `docker/migrations/run-migrations.sh`). Pour le rejouer seul : `docker compose -f docker-compose.yml -f docker-compose.full.yml run --rm migrations`. Variables : `POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_USER`, `POSTGRES_PASSWORD`.

## Pile complète en conteneurs (compose « full »)

```bash
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health        # 200 quand les 7 backends sont sains
docker compose -f docker-compose.yml -f docker-compose.full.yml down      # ajouter -v pour supprimer aussi les volumes de la pile
```

- **Ports hôte** : Gateway 5160, Appointment 5164, Patient 5165, Inventory 5166, MedicalRecords 5167, Staff 5168, Billing 5170, Notification 5171, Dashboard 4300, Keycloak 8080, RabbitMQ 5672 et 15672, PostgreSQL `POSTGRES_PORT` (5432 par défaut), Redis `REDIS_PORT` (6379 par défaut). Si un de ces ports est déjà pris sur le poste, surcharger `POSTGRES_PORT` et `REDIS_PORT` (les autres sont fixes).
- **Deux modes d'authentification** (variable `HEALTHY_AUTH_AUTHORITY`) : **Keycloak** par défaut (jetons émis par `http://localhost:8080/realms/healthy`, utilisateur de développement `e2e-admin` / `e2e-dev-password`, rôle `admin`, uniquement pour le développement et les E2E) ; **Development** avec `HEALTHY_AUTH_AUTHORITY=` (valeur vide : identité de développement administrateur, aucun jeton). Les conteneurs tournent en `ASPNETCORE_ENVIRONMENT=Development` (pile locale, pas un déploiement).
- **Émetteur Keycloak unique** : `KC_HOSTNAME=http://localhost:8080` et `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true` ; les conteneurs lisent les métadonnées sur `http://keycloak:8080` et acceptent les jetons dont l'émetteur est `http://localhost:8080/realms/healthy`.
- **Dashboard** : `http://localhost:4300` ; sa configuration (`DASHBOARD_GATEWAY_URL`, `DASHBOARD_KEYCLOAK_ENABLED`, `DASHBOARD_KEYCLOAK_URL`, `DASHBOARD_KEYCLOAK_REALM`, `DASHBOARD_KEYCLOAK_CLIENT_ID`) est injectée au démarrage du conteneur dans `env.js`.

### Itération 02 : contrôle de doublons avant les migrations d'index uniques

Quatre migrations de l'itération 02 créent des **index uniques** (`InvoiceAppointmentIdUnique` pour Billing, `RegistrationRecordUnique` pour MedicalRecords) ou des tables (`AddProcessedIntegrationMessages` pour MedicalRecords et Notification, `AddNotificationSourceEventId` pour Notification). Une migration d'index unique **échoue** si la table contient déjà des doublons, et elle ne peut pas demander d'arbitrage : **exécuter les contrôles ci-dessous sur chaque environnement avant `dotnet ef database update`**. Aucun résultat attendu ; en présence de lignes, **ne rien supprimer automatiquement** : faire arbitrer par le métier quelle ligne conserver (en général la plus ancienne, après vérification de ce qu'elle référence), puis corriger à la main et relancer.

```sql
-- Base HealthyBilling : plusieurs factures pour un même rendez-vous (D6 : une seule facture par rendez-vous, tous statuts)
SELECT "AppointmentId", count(*) FROM "Invoices"
WHERE "AppointmentId" IS NOT NULL GROUP BY "AppointmentId" HAVING count(*) > 1;

-- Base HealthyMedicalRecords : plusieurs dossiers « Registration » pour un même patient (suppression logique comprise : l'index la compte)
SELECT "PatientId", count(*) FROM "MedicalRecords"
WHERE "RecordType" = 'Registration' GROUP BY "PatientId" HAVING count(*) > 1;
```

Notification : aucun contrôle nécessaire (la colonne `SourceEventId` est ajoutée nulle et l'index unique exclut les lignes sans `SourceEventId`).

**Billing : historique EF des deux anciennes migrations.** `20260217200000_InitialCreate` et `20260302120000_AddAppointmentIdToInvoices` n'étaient pas attribuées à `BillingDbContext` (ni `[DbContext]` ni `[Migration]`) : EF Core ne les découvrait pas et ne les inscrivait jamais dans `__EFMigrationsHistory`. Elles sont désormais attribuées. Deux cas :

- **Base sans table `Invoices`** (par exemple une base locale créée avant la correction : l'historique ne contient que les migrations d'outbox) : rien à faire, `dotnet ef database update` crée la table, puis applique `InvoiceAppointmentIdUnique`.
- **Base où `Invoices` existe déjà** (créée par un autre moyen) mais dont l'historique n'a pas ces deux lignes : `CREATE TABLE "Invoices"` échouerait. Vérifier d'abord (`SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1;` et `\d "Invoices"`), puis, **si la structure correspond bien à ces deux migrations** (colonne `AppointmentId` et index `IX_Invoices_AppointmentId_Draft_Unique` présents), inscrire les deux identifiants avant la mise à jour :

```sql
INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
  ('20260217200000_InitialCreate', '10.0.6'),
  ('20260302120000_AddAppointmentIdToInvoices', '10.0.6');
```

Contrôler le résultat avec les contrôles de doublons ci-dessus **avant** `dotnet ef database update` (l'ancien index `IX_Invoices_AppointmentId_Draft_Unique` est supprimé et remplacé par `IX_Invoices_AppointmentId_Unique` sur tous les statuts).

### Itération 03 : migrations Staff jamais découvertes par EF Core

Les migrations `20260217170000_AddServiceAndSpecialties`, `20260217180000_AddSchedule` et `20260217190000_DepartmentRepresentsService` du service Staff n'étaient attribuées à `StaffDbContext` ni par `[DbContext]` ni par `[Migration]` (et n'avaient pas de fichier `.Designer.cs`) : EF Core ne les découvrait pas et ne les inscrivait jamais dans `__EFMigrationsHistory`. Elles sont désormais attribuées ; le snapshot du modèle les intégrait déjà (`dotnet ef migrations has-pending-model-changes` : aucune modification en attente). Effet net une fois les trois appliquées : colonnes `Specialties` et `Schedule` ajoutées à `Staff`, colonne `Service` ajoutée puis supprimée (le service est porté par `Department`), index `IX_Staff_Department` créé. Deux cas :

- **Base Staff sans ces colonnes** (cas normal : une base créée par `dotnet ef database update` avant la correction n'a jamais reçu ces trois migrations) : rien à faire, le prochain `dotnet ef database update` les applique dans l'ordre. Tant qu'elles ne le sont pas, toute lecture ou création de membre du personnel échoue en 500 (`column s.Schedule does not exist`).
- **Base où les colonnes existent déjà** (schéma créé ou complété par un autre moyen, par exemple à la main) : `AddColumn` échouerait. Vérifier d'abord l'état réel, puis **ne rien inscrire si la structure ne correspond pas exactement** :

```sql
-- Base HealthyStaff : historique et structure de la table Staff
SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1;
SELECT column_name FROM information_schema.columns WHERE table_name = 'Staff' AND column_name IN ('Specialties', 'Schedule', 'Service');
SELECT indexname FROM pg_indexes WHERE tablename = 'Staff' AND indexname IN ('IX_Staff_Department', 'IX_Staff_Service');
```

Si `Specialties` et `Schedule` sont présentes, `Service` et `IX_Staff_Service` absentes et `IX_Staff_Department` présente (état exact après les trois migrations), inscrire les trois identifiants avant la mise à jour ; dans tout autre état (structure partielle), corriger la structure à la main pour la ramener à l'un des deux cas, ou la recréer, avant de lancer la mise à jour :

```sql
INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
  ('20260217170000_AddServiceAndSpecialties', '10.0.6'),
  ('20260217180000_AddSchedule', '10.0.6'),
  ('20260217190000_DepartmentRepresentsService', '10.0.6');
```

---

### Itération 06 : compteur annuel de numérotation (Patient, Staff, Billing)

La migration `AddAnnualNumberCounter` de chacun des trois services crée la table `AnnualNumberCounters` (`Year` clé primaire, `LastValue` dernier numéro attribué) ; aucune donnée n'est insérée et aucun contrôle préalable n'est nécessaire. Le compteur d'une année est initialisé **à la première création de l'année** après la migration, à partir du plus grand numéro existant de l'année (lignes supprimées logiquement comprises) : une base existante continue sans collision. Ordre : appliquer la migration (`dotnet ef database update`), puis déployer l'API. Des trous de numérotation sont possibles si une création échoue après l'incrément (accepté, D21). Pour inspecter un compteur : `SELECT * FROM "AnnualNumberCounters";` ; ne jamais le faire baisser sous le plus grand numéro de l'année (collision sur l'index unique).

## Gateway health and timeouts

- **Health:** The Gateway’s `/health` endpoint aggregates backend health. If any backend is unhealthy, the Gateway returns **503**. See [README – Health and probes](../README.md#service-discovery-and-topology).
- **Timeouts:** To avoid slow or stuck backends holding connections, each cluster has an activity timeout and a connect timeout. See [Healthy.Gateway README – Timeouts](../Healthy.Gateway/README.md#timeouts-gateway--backends) and `ReverseProxy:Clusters:<id>:HttpRequest:ActivityTimeout`, `CircuitBreaker:ConnectTimeoutSeconds`.
