# Runbooks

Procédures courtes pour les opérations courantes. Pour l'installation et la configuration complètes, voir le [README](../README.md).

---

## RabbitMQ

### Console de management

- **URL (en local) :** <http://localhost:15672>
- **Identifiants par défaut :** `guest` / `guest` (à changer en production ; ils se règlent par `RABBITMQ_USER` et `RABBITMQ_PASSWORD` dans `.env` pour la pile Docker, ou dans la configuration de votre courtier de messages).
- **Documentation :** [RabbitMQ Management](https://www.rabbitmq.com/management.html)

La console permet de consulter les files, les exchanges, les connexions et les débits de messages.

### Lister les files et les exchanges (ligne de commande)

Depuis une machine qui atteint RabbitMQ (par exemple dans le conteneur, ou avec `rabbitmqctl` installé) :

```bash
# Lister les files (nom, nombre de messages, nombre de consommateurs)
rabbitmqctl list_queues name messages consumers

# Lister les exchanges
rabbitmqctl list_exchanges name type

# Avec la pile Docker du dépôt (conteneur healthy-rabbitmq)
docker exec healthy-rabbitmq rabbitmqctl list_queues name messages consumers
```

### Inspecter la file de messages en échec (dead-letter queue, DLQ)

Un message dont le traitement échoue est réessayé avec délai, puis copié dans la **DLQ** propre à chaque file de consommation. Contrat : [catalogue des événements](events/catalogue-evenements.md).

- **Dead-letter exchange :** `healthy.dlx` (la file `<file>.dlq` y reste liée).
- **Nommage de la DLQ :** nom de la file principale + `.dlq` (ex. `billing.appointment.completed.dlq`).
- **Files de retry :** une file par palier distinct de `RetryDelays`, nommée `<file>.retry.<délai en ms>ms` (valeurs par défaut : `<file>.retry.5000ms`, `<file>.retry.30000ms`, `<file>.retry.120000ms`). Chaque file de retry est durable, porte un `x-message-ttl` égal à son délai et renvoie les messages expirés vers `<file>` (dead-letter vers l'exchange par défaut, routing key = `<file>`). Un message n'y reste donc que le temps du palier, puis revient dans la file principale.
- **Politique :** 1 tentative initiale puis `MaxRetryCount` retries (3 par défaut, soit 4 appels au plus). Au-delà, ou si le message est illisible (JSON invalide), le message est copié dans `<file>.dlq`, puis acquitté. **Échec définitif** (itération 02, D5) : si le gestionnaire lève une `PermanentIntegrationEventException` (un `Result` en échec de code `Validation`, donc une donnée jamais guérissable par un retry), le message va **directement** en `<file>.dlq`, sans retry ; son `x-retry-count` est celui du moment (souvent `0`) et `x-last-error` contient le code d'erreur entre crochets (`… : [Validation] …`). Un `NotFound`, un `Conflict` ou une erreur `Internal` restent des échecs transitoires (retry puis DLQ à l'épuisement) ; seul `Duplicate` est acquitté comme un succès.

Dans la console de management :

1. Ouvrir **Queues** et repérer la file dont le nom se termine par `.dlq`.
2. Cliquer sur la file, puis **Get messages** (mode `Nack message requeue true` pour ne pas la vider) pour lire le corps et les en-têtes.
3. Relever, dans les **Headers** :
   - `x-retry-count` : nombre de retries déjà effectués au moment de la copie (une valeur égale à `MaxRetryCount` indique un échec persistant ; absent ou `0` pour un message illisible mis directement en DLQ) ;
   - `x-last-error` : message de la dernière exception, tronqué à 1 000 caractères (pour un échec définitif, le code d'erreur y figure entre crochets, par exemple « Failed to create draft invoice for appointment …: [Validation] Patient ID is required. ») ;
   - `traceparent` : contexte de trace d'origine, présent si le message d'origine le portait (utile pour retrouver la requête à l'origine).
4. Relever aussi les propriétés **MessageId** et **Timestamp** (posé par le producteur : absent d'un message publié à la main). La routing key affichée sur la copie est celle de la DLQ elle-même (la copie est publiée par l'exchange par défaut) : la **routing key d'origine** est celle de la liaison de la file principale, lisible dans la console (**Queues** puis `<file>` puis **Bindings**, ligne `healthy.exchange` -> `<routing key>`, ex. `appointment.completed`) ou dans le catalogue des événements.
5. Corriger la cause (base de données indisponible, donnée invalide, bogue) avant tout rejeu.

### Rejouer un message de la DLQ

**Rejeu : republier le corps, la routing key et le `MessageId` d'origine, sans l'en-tête `x-retry-count`.** Un message republié avec `x-retry-count = MaxRetryCount` retournerait immédiatement en DLQ au premier échec, et un `MessageId` différent contournerait l'idempotence du consommateur.

1. **Inspecter** le message dans la DLQ (voir ci-dessus) et noter le **corps**, la **routing key** et le **MessageId**.
2. **Rétablir la cause** de l'échec ; corriger au besoin le corps (donnée invalide). **Échec définitif** (message arrivé en DLQ sans retry, `x-last-error` de code `Validation`) : le rejeu à l'identique échouera de nouveau de la même façon ; corriger le corps (par exemple un identifiant vide) avant de republier, ou abandonner le message. Un `MessageId` déjà traité avec succès n'est pas rejoué (claim du magasin, voir ci-dessous) ; un échec définitif libère son claim, il peut donc être republié avec son `MessageId` d'origine une fois le corps corrigé.
3. **Publier dans le flux principal** :
   - console : **Exchanges** puis `healthy.exchange` (ou la valeur de `RabbitMQ:ExchangeName`) puis **Publish message** ;
   - **Routing key** : la routing key d'origine (liaison de la file principale, voir ci-dessus) ;
   - **Properties** : `message_id=<MessageId d'origine>` et `content_type=application/json` ;
   - **Headers** : ne **pas** ajouter `x-retry-count`, `x-last-error` ni `x-dotnet-pub-seq-no` (ne pas copier les en-têtes de la DLQ) ; `traceparent` peut être repris pour garder la trace ;
   - **Payload** : le corps JSON (camelCase), éventuellement corrigé ;
   - publier.
4. **Vérifier** que le gestionnaire a traité le message (effet métier constaté, journal du service).
5. **Retirer la copie de la DLQ** : Get messages en mode **Ack message requeue false** (message unique), ou **Purge messages** si toute la file est traitée. Sans cela, la copie resterait en DLQ.

**Équivalent par l'API HTTP de la console** (mêmes appels que ceux de l'interface ; `<file>` et `<routing key>` sont à remplacer, `<hôte>:<port>` est celui de la console, `localhost:15672` par défaut). Procédure rejouée le 30/11/2026 sur un message en échec définitif de `billing.appointment.completed` (identifiant de patient vide), puis republié corrigé avec son `MessageId` d'origine : la facture brouillon a été créée et la DLQ est revenue à zéro.

```bash
# Identifiants de la console : variables RABBITMQ_USER et RABBITMQ_PASSWORD (celles du fichier .env de la pile Docker)
# 1. Lire le message sans le retirer (équivalent de « Nack message requeue true »)
curl -s -u "${RABBITMQ_USER}:${RABBITMQ_PASSWORD}" -H "content-type: application/json" -X POST \
  "http://<hôte>:<port>/api/queues/%2F/<file>.dlq/get" \
  -d '{"count":1,"ackmode":"reject_requeue_true","encoding":"auto"}'

# 2. Republier le corps corrigé sur l'exchange principal, avec la routing key et le MessageId d'origine
curl -s -u "${RABBITMQ_USER}:${RABBITMQ_PASSWORD}" -H "content-type: application/json" -X POST \
  "http://<hôte>:<port>/api/exchanges/%2F/healthy.exchange/publish" \
  -d '{"routing_key":"<routing key>","properties":{"message_id":"<MessageId>","content_type":"application/json"},"payload":"<corps JSON échappé>","payload_encoding":"string"}'

# 3. Après vérification de l'effet, retirer la copie de la DLQ (équivalent de « Ack message requeue false »)
curl -s -u "${RABBITMQ_USER}:${RABBITMQ_PASSWORD}" -H "content-type: application/json" -X POST \
  "http://<hôte>:<port>/api/queues/%2F/<file>.dlq/get" \
  -d '{"count":1,"ackmode":"ack_requeue_false","encoding":"auto"}'
```

Si le message n'est pas retraité alors que la cause est rétablie, vérifier que le `MessageId` n'a pas déjà été traité avec succès (claim d'idempotence : un doublon est acquitté sans traitement, c'est le comportement voulu). Même avec un autre `MessageId`, un événement dont l'effet métier existe déjà (même `EventId`, ou même clé naturelle : un rendez-vous pour Billing, un patient pour MedicalRecords) est acquitté sans second effet (idempotence métier, itération 02).

### Magasin d'idempotence des consommateurs : options `ProcessedMessages:*`

Chaque consommateur (Billing, MedicalRecords, Notification) enregistre les messages dans la table `ProcessedIntegrationMessages` de **sa** base (magasin durable, partagé entre instances et conservé au redémarrage). Un claim « en cours » expire vite, un message « traité » est conservé plus longtemps ; une purge supprime les lignes expirées. Section `ProcessedMessages` (valeurs par défaut du code, aucune clé n'est dans les `appsettings.json` ; toutes doivent être strictement positives) :

| Clé | Défaut | Effet |
| --- | --- | --- |
| `ProcessedMessages:ClaimTtlMinutes` | 5 | Durée d'un claim « en cours ». Un claim abandonné (instance tuée) redevient réclamable après ce délai ; **tant qu'il n'a pas expiré, la redélivrance du message n'est pas acquittée** : elle repasse par la file de retry du premier palier (sans consommer de tentative) puis est traitée après l'expiration (REV-02-001). À garder supérieure à la durée d'un traitement. |
| `ProcessedMessages:ProcessedTtlDays` | 7 | Durée de conservation d'un message « traité » (au-delà, seule la clé métier empêche le double effet). |
| `ProcessedMessages:PurgeIntervalMinutes` | 60 | Période de la purge des lignes expirées (`ProcessedMessagePurgeHostedService`). |

Une ligne dont `ProcessedAtUtc` est **nulle** est un claim « en cours » ; une ligne renseignée est un message « traité » (un message « en cours » non expiré n'est jamais acquitté sans traitement, un message « traité » l'est). Les files de retry du premier palier peuvent donc contenir temporairement des messages « en cours » : ce n'est pas un échec. Toutes les dates du magasin sont comparées avec l'horloge de la base.

Diagnostic : `SELECT count(*) FROM "ProcessedIntegrationMessages" WHERE "ExpiresAtUtc" < now();` (lignes en attente de purge) ; `SELECT "MessageId", "ExpiresAtUtc" FROM "ProcessedIntegrationMessages" WHERE "ProcessedAtUtc" IS NULL AND "ExpiresAtUtc" > now();` (claims en cours). Pour forcer le retraitement d'un `MessageId` précis (cas exceptionnel, après avoir vérifié l'effet métier) : `DELETE FROM "ProcessedIntegrationMessages" WHERE "MessageId" = '<MessageId>';`.

### Changer `RetryDelays` : supprimer les files d'un palier abandonné

Les files de retry sont déclarées au démarrage du consommateur pour chaque palier **courant** ; le changement de `RetryDelays` ne supprime pas les files des anciens paliers. Après modification :

1. Redémarrer les services consommateurs (les nouvelles files `<file>.retry.<ms>ms` sont créées).
2. Pour chaque palier abandonné, vérifier que sa file `<file>.retry.<ancien ms>ms` est vide (messages en attente d'expiration de leur TTL), attendre le délai du palier si nécessaire.
3. Supprimer la file : console (**Queues** puis la file puis **Delete**) ou `rabbitmqctl delete_queue <file>.retry.<ancien ms>ms`.

**Ne supprimer une ancienne file qu'une fois toutes les instances redémarrées** : pendant un redémarrage progressif, une instance encore sur l'ancienne configuration publie sa copie vers l'ancienne file. Si celle-ci a déjà été supprimée, le courtier renvoie la copie (`mandatory: true`) : l'instance journalise un avertissement (`Target queue … does not exist (copy returned by the broker); redeclaring it and retrying the copy once.`), **recrée la file** (déclaration idempotente, mêmes arguments) et retente la copie une seule fois. Aucun message n'est perdu et le nombre d'appels du gestionnaire reste borné (au plus `MaxRetryCount + 1`). L'ancienne file réapparaît donc tant qu'une instance tourne encore sur l'ancienne configuration : la supprimer de nouveau une fois toutes les instances redémarrées. Une DLQ supprimée est recréée de la même façon (avec sa liaison à `healthy.dlx`). Si la redéclaration échoue aussi sans fermer le canal, l'original n'est jamais acquitté : l'instance journalise en `Critical` (`Could not publish the copy to …; requeueing the original message after …`), attend 1 s puis le remet en file (au plus environ une redélivrance par seconde pour la file, sur l'instance). Si l'échec ferme le canal (cas d'une erreur de déclaration, par exemple `PRECONDITION_FAILED` sur des arguments différents), les deux journaux `Critical` apparaissent à la suite et le `nack` échoue aussi : l'instance journalise en `Critical` (`Could not nack the original message after a failed copy to …; the channel is closed …`), le courtier remet le message en file (aucune perte), mais **le consommateur de cette file reste arrêté sur l'instance jusqu'à son redémarrage**. Corriger alors la file en cause à la main (la vider puis la supprimer pour la laisser se recréer), puis **redémarrer l'instance**. Si l'hôte s'arrête pendant l'attente de 1 s (déploiement, redémarrage), l'attente est interrompue et l'échec du `nack` est journalisé en `Information` (`…the host is stopping…`) : sans objet.

Une file supprimée alors qu'elle contient encore des messages perd ces messages : ne la supprimer qu'une fois vide. Ne jamais modifier les arguments de `<file>` ni de `<file>.dlq` (le courtier répond `PRECONDITION_FAILED` ; en cas de besoin, vider puis supprimer la file concernée avant de la laisser se recréer).

---

## Processeur de l'outbox

Le processeur de l'outbox tourne **dans chaque processus d'API** qui utilise l'outbox (Appointment, Billing, Patient, Staff, Inventory, MedicalRecords). C'est un service hébergé qui interroge périodiquement la table `OutboxMessages` et publie dans RabbitMQ.

- **« Redémarrer le processeur de l'outbox »** signifie redémarrer l'hôte de l'API (application, pod ou conteneur) : il n'existe pas de processus séparé.
- **Configuration :** section `OutboxProcessor` : `BatchSize` (50 par défaut, plafonné à 100), `IntervalSeconds` (5 par défaut), `MaxPublishAttempts` (0 par défaut, soit sans limite), `LeaseSeconds` (durée du bail, 60 par défaut, doit être > 0). Voir la [politique d'échec de l'outbox du README](../README.md#résilience-de-la-messagerie-nouvelles-tentatives-et-idempotence) et le fichier `appsettings.json` de chaque API (aucune de ces clés n'y figure : les valeurs par défaut du code s'appliquent).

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

## Migrations de bases de données

Les migrations EF Core se lancent **service par service** depuis la racine du dépôt, avec les mêmes commandes que dans le [démarrage rapide du README](../README.md#démarrage-rapide-première-installation) :

```bash
cd Healthy.Patient/src/Healthy.Patient.Api && dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyPatient;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Staff/src/Healthy.Staff.Api && dotnet ef database update --project ../Healthy.Staff.Infrastructure/Healthy.Staff.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyStaff;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Billing/src/Healthy.Billing.Api && dotnet ef database update --project ../Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyBilling;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Inventory/src/Healthy.Inventory.Api && dotnet ef database update --project ../Healthy.Inventory.Infrastructure/Healthy.Inventory.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyInventory;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api && dotnet ef database update --project ../Healthy.MedicalRecords.Infrastructure/Healthy.MedicalRecords.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyMedicalRecords;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Appointment/src/Healthy.Appointment.Api && dotnet ef database update --project ../Healthy.Appointment.Infrastructure/Healthy.Appointment.Infrastructure.csproj --context AppointmentDbContext --connection "Host=localhost;Port=5432;Database=HealthyAppointment;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Notification/src/Healthy.Notification.Api && dotnet ef database update --project ../Healthy.Notification.Infrastructure/Healthy.Notification.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyNotification;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Payment/src/Healthy.Payment.Api && dotnet ef database update --project ../Healthy.Payment.Infrastructure/Healthy.Payment.Infrastructure.csproj --context PaymentDbContext --connection "Host=localhost;Port=5432;Database=HealthyPayment;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
```

L'outil EF Core est nécessaire : `dotnet tool install --global dotnet-ef`. Depuis l'itération 09 (D2), les migrations s'exécutent sous `healthy_migrator`, propriétaire des tables : l'option `--connection` fournit sa chaîne de connexion (la variable `HEALTHY_DB_MIGRATOR_PASSWORD` contient son mot de passe, `healthy_migrator_dev` en développement, valeur de `.env.example`). Sans cette option, la commande utiliserait la chaîne des `appsettings.json` (rôle `healthy_app`), qui n'a pas le droit de créer ni de modifier des tables. Vérifier la chaîne de connexion de l'environnement (variable d'environnement ou configuration) avant de lancer les migrations.

**Pile complète en conteneurs (itération 06, Task 6).** Le service `migrations` de `docker-compose.full.yml` (image construite par `docker/migrations/Dockerfile`) applique les migrations des 7 services à chaque démarrage de la pile, avant les API (*bundles* `dotnet ef migrations bundle`, un par service, exécutés en séquence par `docker/migrations/run-migrations.sh`). Pour le rejouer seul : `docker compose -f docker-compose.yml -f docker-compose.full.yml run --rm migrations`. Variables : `POSTGRES_HOST`, `POSTGRES_PORT`, `HEALTHY_DB_MIGRATOR_USER` (`healthy_migrator` par défaut), `HEALTHY_DB_MIGRATOR_PASSWORD` (obligatoire). Les migrations ne s'exécutent plus sous le superutilisateur `postgres` (itération 09, D2).

### Montée de PostgreSQL 16 vers 18 ou plus : recréer le volume local

Depuis la décision D16 de l'itération 08, `docker-compose.yml` monte le volume sur `/var/lib/postgresql` (convention des images PostgreSQL 18 et plus ; l'image `postgres:19-alpine` refuse un montage sur `/var/lib/postgresql/data`). Avec un volume créé par une image 16, le conteneur `healthy-postgres` ne démarre pas : il s'arrête avec le code 1 et le journal (`docker logs healthy-postgres`) affiche `Error: in 18+, these Docker images are configured to store database data in a format which is compatible with "pg_ctlcluster"…` suivi de `there appears to be PostgreSQL data in: /var/lib/postgresql` (comportement observé sous WSL, voir la note de l'itération 08). Les anciennes données restent intactes dans le volume, mais ne sont pas lisibles par PostgreSQL 19 sans migration (`pg_upgrade`) : en **développement**, le plus simple est de recréer le volume, ce qui **supprime les données locales**.

1. Arrêter la pile : `docker compose down` (ajouter `-f docker-compose.full.yml` si la pile complète tourne).
2. Repérer le volume : `docker volume ls | grep healthy_postgres_data`. Son nom est `<projet>_healthy_postgres_data`, le projet étant par défaut le nom du dossier du dépôt en minuscules (par exemple `healthy_healthy_postgres_data`).
3. Le supprimer : `docker volume rm <nom du volume>`. Vérifier d'abord qu'aucun conteneur d'un autre projet ne l'utilise.
4. Redémarrer : `docker compose up -d` ; le script `docker/postgres/init.sh` recrée les rôles `healthy_migrator` et `healthy_app` et les sept bases.
5. Appliquer les migrations de tous les services (bloc du [README](../README.md#démarrage-rapide-première-installation), ou `docker compose -f docker-compose.yml -f docker-compose.full.yml run --rm migrations` pour la pile complète).

Pour conserver des données, les exporter avant (`pg_dump` depuis l'ancien conteneur) puis les réimporter dans la nouvelle base.

### Séparation des rôles PostgreSQL (itération 09, D2) : convertir une base existante

Depuis l'itération 09, les services se connectent avec `healthy_app` et les migrations avec `healthy_migrator` ; le superutilisateur `postgres` ne sert plus qu'à l'administration. `docker/postgres/init.sh` ne s'exécute qu'à la **création** du volume : une base créée avant l'itération 09 n'a pas ces rôles et ses tables appartiennent à `postgres`. Deux solutions : en développement, recréer le volume (section précédente, **efface les données locales**) ; pour conserver les données, appliquer la procédure ci-dessous, **base par base**.

**N'utilisez pas `REASSIGN OWNED BY postgres TO healthy_migrator`** : PostgreSQL refuse la commande pour le superutilisateur d'amorçage, propriétaire d'objets système. Le changement de propriétaire se fait objet par objet.

Prérequis : arrêter les API et le job de migrations (`docker compose -f docker-compose.yml -f docker-compose.full.yml stop` pour la pile complète) ; avoir la pile d'infrastructure en marche. Les commandes supposent le conteneur `healthy-postgres` et le superutilisateur `postgres` ; adapter `-U` si `POSTGRES_USER` a été modifié.

1. Choisir les mots de passe (valeurs de `.env.example` en développement ; reporter les mêmes dans `.env`) :

```bash
export HEALTHY_DB_APP_PASSWORD=healthy_app_dev
export HEALTHY_DB_MIGRATOR_PASSWORD=healthy_migrator_dev
```

2. Créer les deux rôles, **une seule fois** (le rôle est commun aux sept bases) :

```bash
docker exec -i healthy-postgres psql -v ON_ERROR_STOP=1 -U postgres -d postgres \
  -v app_password="$HEALTHY_DB_APP_PASSWORD" -v migrator_password="$HEALTHY_DB_MIGRATOR_PASSWORD" <<'SQL'
CREATE ROLE healthy_migrator LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'migrator_password';
CREATE ROLE healthy_app LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'app_password';
SQL
```

3. Pour **chacune** des sept bases (`HealthyPatient`, `HealthyStaff`, `HealthyBilling`, `HealthyInventory`, `HealthyMedicalRecords`, `HealthyAppointment`, `HealthyNotification`), changer le propriétaire de la base, du schéma `public` et de chaque table et séquence (`__EFMigrationsHistory` comprise), puis accorder les droits à `healthy_app`, d'abord sur les objets existants (`GRANT … ON ALL`), ensuite par privilèges par défaut pour les objets que les migrations créeront :

```bash
for db in HealthyPatient HealthyStaff HealthyBilling HealthyInventory HealthyMedicalRecords HealthyAppointment HealthyNotification; do
  docker exec -i healthy-postgres psql -v ON_ERROR_STOP=1 -U postgres -d "$db" -v database="$db" <<'SQL'
ALTER DATABASE :"database" OWNER TO healthy_migrator;
GRANT CONNECT ON DATABASE :"database" TO healthy_app;
ALTER SCHEMA public OWNER TO healthy_migrator;
DO $$
DECLARE r record;
BEGIN
  FOR r IN SELECT tablename FROM pg_tables WHERE schemaname = 'public' LOOP
    EXECUTE format('ALTER TABLE public.%I OWNER TO healthy_migrator', r.tablename);
  END LOOP;
  -- Une séquence liée à une colonne (identité) change de propriétaire avec sa table : l'exclure, sinon PostgreSQL refuse.
  FOR r IN
    SELECT s.sequencename FROM pg_sequences s
    WHERE s.schemaname = 'public'
      AND NOT EXISTS (
        SELECT 1 FROM pg_depend d
        WHERE d.classid = 'pg_class'::regclass
          AND d.objid = format('public.%I', s.sequencename)::regclass
          AND d.deptype IN ('a', 'i'))
  LOOP
    EXECUTE format('ALTER SEQUENCE public.%I OWNER TO healthy_migrator', r.sequencename);
  END LOOP;
END
$$;
GRANT USAGE ON SCHEMA public TO healthy_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO healthy_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO healthy_app;
ALTER DEFAULT PRIVILEGES FOR ROLE healthy_migrator IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO healthy_app;
ALTER DEFAULT PRIVILEGES FOR ROLE healthy_migrator IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO healthy_app;
SQL
done
```

4. Vérifier : aucun rôle des services n'est superutilisateur ni `BYPASSRLS`, et plus aucune table de `public` n'appartient à `postgres` (résultat attendu : `healthy_app` et `healthy_migrator` avec `f` et `f`, puis aucune ligne) :

```bash
docker exec healthy-postgres psql -U postgres -d postgres -c "SELECT rolname, rolsuper, rolbypassrls FROM pg_roles WHERE rolname LIKE 'healthy_%';"
docker exec healthy-postgres psql -U postgres -d HealthyPatient -c "SELECT schemaname, tablename, tableowner FROM pg_tables WHERE schemaname = 'public' AND tableowner <> 'healthy_migrator';"
```

5. Appliquer les migrations avec la nouvelle commande (section « Migrations de bases de données » : `dotnet ef database update --connection <chaîne healthy_migrator>`), puis redémarrer les API : elles utilisent `healthy_app` (chaîne `Username=healthy_app` des `appsettings.json` ou de `docker-compose.full.yml`).

Les rôles étant globaux à l'instance, une base ajoutée plus tard se crée comme celles de `docker/postgres/init-database.sql` (propriétaire `healthy_migrator`, mêmes droits).

### Migration de données sur une table multi-établissements (RLS `FORCE`)

`EnableEstablishmentRls` active `ENABLE` et `FORCE ROW LEVEL SECURITY` : le propriétaire de la table y est soumis, donc `healthy_migrator` aussi (propriétaire non superutilisateur, sans `BYPASSRLS`). Une migration s'exécute sans `app.establishment_id` : un `UPDATE` ou un `DELETE` de reprise de données sur une table multi-établissements **touche 0 ligne sans erreur**, et un `INSERT` de données de référence est **refusé** (`42501`, violation de la politique). Aucune table n'est concernée à ce jour (premières tables à l'itération 12).

Procédé à retenir dans la migration (`migrationBuilder.Sql`), dans la transaction de la migration :

- **Par établissement** : `SELECT set_config('app.establishment_id', '<uuid>', true);` (portée de la transaction) avant l'instruction, répété pour chaque établissement ; pour une reprise portant sur tous, boucler sur la liste des établissements.
- **Ou un rôle de maintenance distinct** doté de `BYPASSRLS`, jamais utilisé par les services ni par les migrations courantes, réservé aux reprises exceptionnelles et nominativement tracé.

Ne jamais accorder `BYPASSRLS` à `healthy_app` ni à `healthy_migrator`, et ne jamais retirer `FORCE` pour contourner le problème. Vérifier la migration par un test d'intégration sur deux établissements (nombre de lignes touchées).

## Pile complète en conteneurs (compose « full »)

```bash
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health        # 200 quand les 9 backends sont sains
docker compose -f docker-compose.yml -f docker-compose.full.yml down      # ajouter -v pour supprimer aussi les volumes de la pile
```

- **Ports hôte** : Gateway 5160, Appointment 5164, Patient 5165, Inventory 5166, MedicalRecords 5167, Staff 5168, Billing 5170, Notification 5171, Directory 5172, Compliance 5173, Dashboard 4300, MinIO 9000 et 9001, Mailpit 8025 et 1025, Keycloak 8080, RabbitMQ 5672 et 15672, PostgreSQL `POSTGRES_PORT` (5432 par défaut), Redis `REDIS_PORT` (6379 par défaut). Si un de ces ports est déjà pris sur le poste, surcharger `POSTGRES_PORT` et `REDIS_PORT` (les autres sont fixes).
- **Deux modes d'authentification** (variables `HEALTHY_AUTH_AUTHORITY` pour le realm `professionals` et `HEALTHY_AUTH_AUTHORITY_PATIENTS` pour le realm `patients`) : **Keycloak** par défaut (jetons émis par `http://localhost:8080/realms/professionals` ou `.../realms/patients`, utilisateurs de développement dans [Identité](#identité-realms-keycloak-simulateur-sms-et-sessions-itération-11), uniquement pour le développement et les E2E) ; **Development** avec `HEALTHY_AUTH_AUTHORITY= HEALTHY_AUTH_AUTHORITY_PATIENTS=` (**les deux** vides : identité de développement administrateur, aucun jeton). Une seule des deux renseignée : seul ce realm est accepté. Les conteneurs tournent en `ASPNETCORE_ENVIRONMENT=Development` (pile locale, pas un déploiement).
- **Émetteur Keycloak unique** : `KC_HOSTNAME=http://localhost:8080` et `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true` ; les conteneurs lisent les métadonnées sur `http://keycloak:8080` et acceptent les jetons dont l'émetteur est `http://localhost:8080/realms/professionals` ou `http://localhost:8080/realms/patients` (le schéma est choisi par le chemin `/realms/<nom>` de `iss`). Pour l'application Patient sur émulateur Android : `HEALTHY_KC_HOSTNAME=http://10.0.2.2:8080` (émetteur public vu depuis l'émulateur ; la console d'administration reste sur `HEALTHY_KC_HOSTNAME_ADMIN`, `http://localhost:8080` par défaut).
- **Dashboard** : `http://localhost:4300` ; sa configuration (`DASHBOARD_GATEWAY_URL`, `DASHBOARD_KEYCLOAK_ENABLED`, `DASHBOARD_KEYCLOAK_URL`, `DASHBOARD_KEYCLOAK_REALM`, `DASHBOARD_KEYCLOAK_CLIENT_ID`) est injectée au démarrage du conteneur dans `env.js`.

### Itération 02 : contrôle de doublons avant les migrations d'index uniques

Cinq migrations de l'itération 02 créent des **index uniques** (`InvoiceAppointmentIdUnique` pour Billing, `RegistrationRecordUnique` pour MedicalRecords) ou des tables (`AddProcessedIntegrationMessages` pour MedicalRecords et Notification, `AddNotificationSourceEventId` pour Notification). Une migration d'index unique **échoue** si la table contient déjà des doublons, et elle ne peut pas demander d'arbitrage : **exécuter les contrôles ci-dessous sur chaque environnement avant `dotnet ef database update`**. Aucun résultat attendu ; en présence de lignes, **ne rien supprimer automatiquement** : faire arbitrer par le métier quelle ligne conserver (en général la plus ancienne, après vérification de ce qu'elle référence), puis corriger à la main et relancer.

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

## Identité : realms Keycloak, simulateur SMS et sessions (itération 11)

Deux realms, importés au premier démarrage de la pile : `patients` (connexion par numéro de téléphone et code SMS, client `healthy-patient-web` et `healthy-patient-mobile`) et `professionals` (clients `healthy-pro-web`, `healthy-pro-mobile`, `healthy-backoffice`, et `healthy-e2e` pour le flux par mot de passe des E2E). Le realm `healthy` n'existe plus. Utilisateurs de développement (mots de passe **de développement**, jamais ceux d'un environnement réel) :

| Realm | Utilisateur | Mot de passe | Usage |
| --- | --- | --- | --- |
| `professionals` | `e2e-admin` | `e2e-dev-password` | rôle `admin` : back-office, E2E |
| `professionals` | `recette-user` | `recette-dev-password` | aucun rôle métier : cas « accès refusé », aucun établissement |
| `professionals` | `pro-multi` | `pro-dev-password` | rôle `doctor`, deux établissements (`1111…` praticien, `2222…` secrétaire) |
| `professionals` | `pro-estab-admin` | `pro-dev-password` | un établissement, `establishment_admin`, TOTP exigé |
| `professionals` | `platform-admin`, `platform-verifier`, `platform-support` | `pro-dev-password` | rôles de plateforme (TOTP exigé pour les deux premiers) |
| `patients` | `+2250700000000` | _(connexion par code SMS)_ | patient de démonstration |

### Code à usage unique (TOTP) des comptes exigeant la double authentification

Les comptes qui portent `mfa_required` doivent saisir, après le mot de passe, un code TOTP : `platform_admin` et `verifier` l'incluent, et Staff le pose pour un `establishment_admin`. La politique OTP est celle par défaut de Keycloak : 6 chiffres renouvelés toutes les 30 secondes.

- **Première connexion** : Keycloak affiche un QR code. On le scanne avec une application d'authentification (FreeOTP, Google Authenticator, Microsoft Authenticator), puis on saisit le code affiché par l'application.
- **Connexions suivantes** : la page demande le code à 6 chiffres affiché par cette application. Son libellé le précise (surcharge `loginOtpOneTime` dans `localizationTexts` du realm, fr et en ; RCT-12-11).
- **Application perdue ou changement de téléphone** : console d'administration `http://localhost:8080/admin`, realm `professionals`, **Users**, le compte, onglet **Credentials** : supprimer l'identifiant `otp`. L'enrôlement est redemandé à la connexion suivante. Procédure complète (vérification, sessions, trace) : « Téléphone perdu d'un professionnel » ci-dessous.

**Realm déjà importé.** `--import-realm` n'importe un realm que s'il n'existe pas : une modification de `realm-professionals.json` ne s'applique pas à une pile déjà démarrée (voir aussi « Réimport des realms Keycloak »). Il faut soit recréer le conteneur `healthy-keycloak` (`docker compose up -d --force-recreate keycloak` ; les comptes et enrôlements créés à la main sont alors perdus), soit appliquer la modification par l'API d'administration. Exemple pour les libellés de la page du code :

```bash
docker exec healthy-keycloak bash -c '/opt/keycloak/bin/kcadm.sh config credentials --server http://localhost:8080 --realm master --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" --config /tmp/k.config'
docker exec -i healthy-keycloak /opt/keycloak/bin/kcadm.sh create realms/professionals/localization/fr --config /tmp/k.config -f - <<< '{"loginOtpOneTime":"Code à 6 chiffres affiché par votre application d’authentification (FreeOTP, Google Authenticator ou Microsoft Authenticator), configurée lors de votre première connexion"}'
docker exec -i healthy-keycloak /opt/keycloak/bin/kcadm.sh create realms/professionals/localization/en --config /tmp/k.config -f - <<< '{"loginOtpOneTime":"6-digit code shown by your authenticator application (FreeOTP, Google Authenticator or Microsoft Authenticator), set up at your first sign-in"}'
docker exec healthy-keycloak rm -f /tmp/k.config
```

### Lire un code SMS avec le simulateur

Le fournisseur « OTP SMS » n'envoie aucun SMS en développement : le simulateur (activé explicitement par `KC_SPI_SMS_SENDER__PROVIDER=simulator` et `KC_SPI_SMS_SENDER__SIMULATOR__ENABLED=true`, valeurs de `docker-compose.yml`) garde les derniers messages par numéro en mémoire. Après avoir saisi le numéro sur la page de connexion :

```bash
curl "http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000000"
```

Le code à 6 chiffres est dans le texte du dernier message (le plus récent est en dernier) ; il vaut 5 minutes et accepte 3 essais. Sans l'option `KC_SPI_SMS_SENDER__SIMULATOR__ENABLED=true` (faux par défaut, y compris pour l'image construite), le simulateur et la ressource ne sont pas enregistrés : la route répond `404` et un fournisseur `sms-sender` doit être configuré (production). Le code n'est écrit dans aucun journal. Depuis l'émulateur Android, l'hôte est `10.0.2.2` pour l'application, mais la commande ci-dessus s'exécute sur le poste.

### Révoquer une session (CT-11-006)

Un jeton de rafraîchissement hors ligne (application Patient) est refusé dès que la session correspondante est supprimée dans Keycloak ; l'application renvoie alors vers la connexion par code SMS.

1. Console d'administration `http://localhost:8080` (admin / admin) : realm `patients` > Users > l'utilisateur (numéro de téléphone) > onglet **Sessions** : « Sign out » sur la session (le type « Offline » est la session hors ligne de l'application). L'onglet **Consents** propose aussi « Revoke » pour le jeton hors ligne du client.
2. En ligne de commande, déconnexion de toutes les sessions d'un utilisateur :

```bash
TOKEN=$(curl -s -d client_id=admin-cli -d username=admin -d password=admin -d grant_type=password http://localhost:8080/realms/master/protocol/openid-connect/token | sed -E 's/.*"access_token":"([^"]+)".*//')
USER_ID=$(curl -s -H "Authorization: Bearer $TOKEN" "http://localhost:8080/admin/realms/patients/users?username=%2B2250700000000" | sed -E 's/.*"id":"([^"]+)".*//')
curl -X POST -H "Authorization: Bearer $TOKEN" "http://localhost:8080/admin/realms/patients/users/$USER_ID/logout"
```

La révocation d'un appareil depuis le web est un écran de l'itération 13 ; ici la console suffit.

### Plafonds d'envoi de SMS et client `healthy-patient-admin` (itération 13)

- **Plafonds** (REV-11-011) : 5 envois par heure et par numéro (RG-002), **20 par adresse IP** et **1000 au total par heure** (valeurs par défaut du fournisseur). Réglage par `KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_PER_NUMBER`, `..._MAX_SENDS_PER_ADDRESS`, `..._MAX_SENDS_GLOBAL` et `..._TRUSTED_PROXIES` (adresses ou blocs CIDR des proxys dont `X-Forwarded-For` est cru ; vide : en-tête ignoré). La pile de développement relève le plafond par adresse à 200 (`HEALTHY_SMS_MAX_SENDS_PER_ADDRESS`) et celui par numéro à 50 (`HEALTHY_SMS_MAX_SENDS_PER_NUMBER` ; **5 partout ailleurs**, RG-002). Le compteur ne se remet pas à zéro à la main : au-delà, attendre une heure. Un refus affiche « Trop de codes demandés… » avec l'heure de nouvel essai ; derrière un Ingress, sans `trusted-proxies`, tous les clients comptent pour la même adresse. Détail : [Healthy.Keycloak/README.md](../Healthy.Keycloak/README.md).
- **Client d'administration** : `healthy-patient-admin` (realm `patients`, secret `HEALTHY_KC_PATIENT_ADMIN_SECRET`, valeur de développement dans le realm exporté et `.env.example` seulement), rôles `view-users` et `manage-users` du realm `patients` uniquement. Patient l'utilise pour le claim `patient_id`, le changement de numéro, la fermeture des sessions et la suppression de compte.

### Keycloak 26.8.4 : migration depuis la 25.0 (itération 14, D14)

- **Image** : `quay.io/keycloak/keycloak:26.8.4` (épinglée par digest dans `docker/keycloak/Dockerfile`) et fournisseur « OTP SMS » compilé contre la même version (`keycloak.version` du `pom.xml`) ; la 25.0.6 portait 109 vulnérabilités au scan Trivy, ce qui bloquait la publication de l'image. Reconstruire l'image après tout changement (`docker compose build keycloak`, ou la pile complète en série : `COMPOSE_PARALLEL_LIMIT=1 COMPOSE_BAKE=false docker compose -f docker-compose.yml -f docker-compose.full.yml build`).
- **Compte d'amorçage** : Keycloak 26 lit `KC_BOOTSTRAP_ADMIN_USERNAME` et `KC_BOOTSTRAP_ADMIN_PASSWORD` (les anciennes `KEYCLOAK_ADMIN` et `KEYCLOAK_ADMIN_PASSWORD` sont dépréciées). **Ces noms sont utilisés partout, sans conversion** : `.env` (modèle `.env.example`), `deploy/secrets.recette.env` (modèle `deploy/secrets.recette.env.example`), Secret `healthy-secrets`, `docker-compose.yml` et `deploy/k8s/base/keycloak/deployment.yaml`. **Migration d'un poste existant** : dans `.env` et `deploy/secrets.recette.env`, renommer `KEYCLOAK_ADMIN` en `KC_BOOTSTRAP_ADMIN_USERNAME` et `KEYCLOAK_ADMIN_PASSWORD` en `KC_BOOTSTRAP_ADMIN_PASSWORD` (valeurs inchangées) ; sur le cluster de recette, recréer le Secret avec `bash deploy/scripts/create-secrets-recette.sh` (la clé de Secret change de nom) puis `kubectl -n healthy rollout restart deployment/keycloak`. Le compte n'est créé qu'au **premier démarrage** d'un realm `master` vide.
- **Base persistante sur k3s, pas en Compose** : les deux démarrent `start-dev --import-realm`, mais le cluster de recette garde la base Keycloak sur le volume `keycloak-data` (constaté le 30/12/2026) : un `rollout restart` y conserve les comptes **et** les anciens réglages des realms (voir « Réimport des realms Keycloak »). Ce qui suit vaut pour la pile Compose, sans volume : la montée de version consiste à reconstruire l'image et à recréer le conteneur (`docker compose up -d --force-recreate keycloak` ; Kubernetes : `rollout restart deployment/keycloak`). Les realms sont réimportés depuis `docker/keycloak/` ; les comptes créés à la main sont perdus (même effet que « Realm déjà importé » ci-dessus).
- **Options du fournisseur** : `KC_SPI_SMS_SENDER__*` et `KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__*` (valeurs inchangées) ; formes acceptées et avertissements de Keycloak 26 : [Healthy.Keycloak/README.md](../Healthy.Keycloak/README.md).
- **Particularités de Keycloak 26 (realms de ce dépôt)** : (1) l'API d'administration contrôle son audience : les clients `healthy-staff-admin` et `healthy-patient-admin` portent les portées par défaut `basic` et `kc-admin-api` ; sans elles, `401` (journal : `Expected audience not available in the token`, visible avec `KC_LOG_LEVEL=INFO,org.keycloak.services:debug`) ; (2) l'audience `healthy-api` est posée par `included.custom.audience` (`healthy-api` n'est pas un client) ; (3) le realm `professionals` a son flux d'inscription `pro-registration` (mot de passe demandé sur le formulaire, `always_set_password_on_register_form`) ; (4) les cookies de connexion sont `Secure; SameSite=None` sur `localhost` et en HTTPS, `SameSite=Lax` sans `Secure` sur une origine HTTP non locale comme `10.0.2.2` : un client de test sans navigateur doit donc garder les cookies sans tenir compte de `Secure` (`LoopbackCookieHandler`, `LocalCookieJar`). Sous WSL, le JDK 21 de la VM n'a pas `javac` : `JAVA_HOME=/usr/lib/jvm/java-25-openjdk-amd64` pour `./mvnw` (le bytecode reste en Java 21).
- **Preuves** attendues d'une montée de version : `./mvnw -B clean verify` (tests d'intégration du fournisseur, Docker donc WSL, copie **sans** `target/`), intégrations Staff et Patient (Keycloak réel), E2E (`E2E__AuthMode=Keycloak`), scan Trivy de l'image à 0 comme dans `images.yml`.

### Téléphone perdu d'un professionnel : retirer le TOTP ou une clé d'accès (itération 16)

Le « mot de passe oublié » du realm `professionals` exige le code TOTP existant (flux `pro-reset-credentials`) : il ne réinitialise **pas** le second facteur. Il n'existe pas de code de récupération. Un professionnel qui a perdu son téléphone se connecte par une clé d'accès enrôlée sur un autre appareil s'il en a une ; sinon le support intervient.

1. **Vérifier l'identité du demandeur : rappel et confirmation** (règle du 24/12/2026, **à faire valider par le DPO avant toute donnée réelle**). Un message reçu de l'adresse du compte, ou la maîtrise de cette boîte, ne prouve rien (c'est précisément ce que le flux refuse).
   - Le support rappelle le **numéro de l'établissement enregistré avant la demande** (`Establishment.Phone`, service Directory), jamais un numéro donné par le demandeur. Aucun téléphone personnel de professionnel n'est enregistré.
   - Un **autre** `establishment_admin` actif de l'établissement, joint par ce rappel, confirme la demande.
   - **Pas de numéro, pas de second administrateur, ou numéro modifié récemment : aucun retrait.** Le support remonte au responsable et au DPO. La durée qui rend une modification « récente » reste à fixer.
2. Console d'administration (`http://localhost:8080/admin` en local), realm `professionals`, **Users**, le compte, onglet **Credentials** : supprimer l'identifiant `otp` (TOTP) et, pour l'appareil perdu, l'identifiant `webauthn-passwordless` correspondant (le libellé choisi à l'enrôlement l'identifie).
3. Onglet **Sessions** : **Logout all sessions**. Le jeton d'accès déjà émis expire sous 5 minutes.
4. **Vérifier la trace et consigner à la main.** Keycloak enregistre automatiquement les événements d'administration du realm `professionals` (auteur, compte, date, adresse IP, **sans** le contenu modifié ; expiration réglée à 5 ans, durée choisie par l'utilisateur, à confirmer par le DPO) : console, realm `professionals`, **Events**, onglet **Admin events**, filtrer le chemin de ressource `users/<identifiant du compte>*` ; on doit y lire les suppressions d'identifiants (`users/…/credentials/…`) et la fermeture des sessions (`users/…/logout`). La trace ne dit pas si l'identifiant retiré était un TOTP ou une clé, ni pourquoi. Le support consigne donc à la main, dans un **registre non versionné** (durée de conservation à fixer) : le motif, le numéro rappelé, le nom de la personne qui confirme, les identifiants retirés, qui a fait le retrait et quand. Utiliser un compte d'administration **nominatif** : avec le compte partagé `admin`, la trace ne désigne pas la personne. **Limites** : la base de Keycloak n'est pas persistante en Compose (événements perdus à la recréation du conteneur, quelle que soit l'expiration réglée) ; elle l'est sur k3s (volume `keycloak-data`) ; le retrait d'une clé par la personne elle-même n'est pas tracé ; rien n'est écrit dans `admin_audit_log`.
5. Le professionnel se reconnecte **sans tarder** par mot de passe : un compte `mfa_required` doit alors enrôler un nouveau TOTP avant d'entrer. Jusqu'à cet enrôlement, le mot de passe seul suffit à l'enrôler (même situation qu'à la première connexion) : en cas de doute sur le mot de passe, le faire changer avant.

### Construire et tester l'authenticator (Maven)

Maven n'est pas installé : wrapper versionné, JDK 21.

```bash
cd Healthy.Keycloak/healthy-keycloak-sms-otp
./mvnw -v          # vérifie le wrapper
./mvnw -B test     # tests unitaires, sans Docker
./mvnw -B verify   # + test d'intégration (Testcontainers : Docker, donc WSL sur ce poste)
```

Détail et versions : [Healthy.Keycloak/README.md](../Healthy.Keycloak/README.md).

## Professionnels, établissements et vérification (itération 12)

Services nouveaux : **Directory** (port hôte 5172, base `HealthyDirectory`, PostGIS) et **Compliance** (port 5173, base `HealthyCompliance`) ; Staff (5168) et Notification (5171) sont étendus. Toutes les routes passent par la Gateway (`http://localhost:5160`).

### Conteneurs à nom fixe : un seul projet compose par poste

Les conteneurs de `docker-compose.yml` portent un `container_name` fixe (`healthy-postgres`, `healthy-rabbitmq`, `healthy-redis`, `healthy-keycloak`, `healthy-minio`, `healthy-mailpit`). **Deux projets compose ne peuvent donc pas coexister** (`Conflict. The container name ... is already in use`, y compris avec des conteneurs arrêtés d'un autre projet). Pour une seconde pile (recette sous WSL, par exemple), écrire un fichier d'override local, hors dépôt, qui retire les noms (`container_name: !reset null` pour chaque service) et utiliser un projet distinct (`docker compose -p hy-it12 -f docker-compose.yml -f docker-compose.full.yml -f override.local.yml up -d --build`) ; changer aussi les ports hôte si l'autre pile tourne (`POSTGRES_PORT`, `REDIS_PORT`, `MINIO_PORT`, ...).

### MinIO : stockage des justificatifs

- **Image** : construite depuis les sources (`docker/minio/Dockerfile`, tag `RELEASE.2025-10-15T17-29-55Z`), le dépôt amont étant archivé ; l'image est reconstruite par `docker compose up -d --build`. Un volume `healthy_minio_data` créé par une ancienne révision de la branche peut empêcher le démarrage : `docker compose down -v`.
- **Accès** : API S3 `http://localhost:9000`, console `http://localhost:9001` ; identifiants `MINIO_ROOT_USER` et `MINIO_ROOT_PASSWORD` (valeurs de développement dans `.env.example`, jamais celles d'un environnement réel). Chiffrement côté serveur par la clé statique `MINIO_KMS_SECRET_KEY` (développement ; OpenBao à l'itération 19).
- **Seau** `healthy-verification-documents` : privé, créé au démarrage de Compliance. Les fichiers ont pour clé `documents/{identifiant}` (jamais le nom d'origine).
- **Liens signés de 5 minutes** : Compliance les émet avec `DocumentStore:PublicEndpoint` (`http://localhost:9000` en pile locale), l'adresse que le navigateur sait joindre, distincte de `DocumentStore:ServiceUrl` (`http://minio:9000`, réseau Docker). Un lien qui ne s'ouvre pas depuis le navigateur signale presque toujours un `PublicEndpoint` interne ; un lien expiré répond `403`.
- **Simulateur** : `DocumentStore:Provider=Simulator` (mémoire) pour les tests ; refusé en `Production`.
- **Limite** : un dépôt est limité à 12 Mio de corps (10 Mo de fichier plus la marge multipart), à la Gateway et à Compliance ; au-delà de 10 Mo de fichier : `compliance.file_too_large`.

### Mailpit : lire les e-mails de développement

Mailpit reçoit les e-mails de Keycloak (vérification de l'adresse à l'inscription, realm `professionals`) et de Notification (invitation, profil vérifié ou refusé, établissement vérifié, refusé ou suspendu, alerte de soumission). Boîte web `http://localhost:8025`, API `curl "http://localhost:8025/api/v1/messages"`, SMTP `localhost:1025` (`mailpit:1025` dans la pile). Aucun relais SMTP réel avant la recette de l'itération 13 ; les SMS simulés de Notification y arrivent aussi (voir « Comptes patients ») ; l'adresse de l'équipe de vérification est `Notification:VerificationTeamEmail`. Le lien d'invitation est dans le corps du message ; il n'est jamais journalisé.

### Lien d'invitation : `HEALTHY_INVITATIONS_BASE_URL`

Staff construit le lien d'invitation par `Invitations:BaseUrl` (jeton ajouté à la fin). Dans la pile complète : variable `HEALTHY_INVITATIONS_BASE_URL`, par défaut `http://localhost:4202/invitation` (port du portail pro, `ng serve pro-portal`). En déploiement, la renseigner avec l'adresse publique du portail pro, sinon les e-mails portent un lien local.

### Synchronisation Keycloak des professionnels : vérifier et rejouer

Staff recopie `professional_id`, `establishments` et `mfa_required` dans les attributs du compte Keycloak (client `healthy-staff-admin`, secret `HEALTHY_KC_STAFF_ADMIN_SECRET`, valeur de développement dans le realm exporté et `.env.example` seulement ; fournisseur `Keycloak:Admin:Provider` = `Http`, `Simulator` refusé en `Production`). La synchronisation est **déclenchée par les événements** `staff.professional-registered` et `staff.membership-changed` (files `staff.identity-sync.professional-registered` et `staff.identity-sync.membership-changed`) et **recalcule l'attribut complet** depuis la base : elle est insensible à l'ordre et rejouable.

1. Constater : dans la console Keycloak (realm `professionals`, Users, attributs) ou, côté portail, un jeton rafraîchi qui ne porte pas encore le claim attendu (le portail attend 30 s au plus, puis affiche « création en cours »). Jeton d'accès valable 5 minutes.
2. Diagnostiquer : journaux de `staff-api` (échec d'appel d'administration, secret absent ou erroné, Keycloak indisponible) ; file `staff.identity-sync.<routing key>.dlq` dans la console RabbitMQ.
3. Rejouer : corriger la cause, puis rejouer les messages de la DLQ selon [Rejouer un message de la DLQ](#rejouer-un-message-de-la-dlq) (la file cible est la file de synchronisation). Le rejeu est sans effet de bord : l'attribut est recalculé en entier, et rejouer un message déjà traité ne change rien.
4. Équivalent manuel (sans message) : republier un `staff.membership-changed` n'est pas nécessaire ; tout nouvel événement du professionnel (modification d'un rôle, acceptation d'une invitation) recalcule la valeur.

Limite connue : le rôle `manage-users` du client `healthy-staff-admin` est large (permissions fines à l'itération 19).

### Consulter le journal d'audit des actions administratives

Pas d'écran au MVP (D14) : requête SQL en lecture sur la base `HealthyCompliance`, table `admin_audit_log` (ajout seul : le rôle applicatif n'a ni `UPDATE`, ni `DELETE`, ni `TRUNCATE`). Les actions (`verify`, `reject`, `suspend`, `lift-suspension`, `upsert-referential`, `support-view`, `read-document`, `read-documents`) y arrivent par les événements `staff.admin-action-recorded` et `directory.admin-action-recorded` et par les lectures de justificatifs de Compliance.

```bash
docker exec -e PGPASSWORD=healthy_migrator_dev healthy-postgres \
  psql -h 127.0.0.1 -U healthy_migrator -d HealthyCompliance \
  -c "SELECT occurred_at, actor_id, action, subject_kind, subject_id, reason FROM admin_audit_log ORDER BY occurred_at DESC LIMIT 20;"
```

Colonnes en `snake_case` (voir la migration de Compliance) ; adapter la clause `WHERE` à l'acteur (`actor_id`), à l'action ou au sujet (`subject_kind`, `subject_id`). Le rôle `healthy_migrator` est utilisé ici en lecture seule ; ne jamais modifier la table à la main.

## Annuaire : projection de recherche et `rebuild-search` (itération 14)

La recherche publique lit la table `SearchEntries` de Directory (projection sans RLS, sans donnée de santé ni contact, exception figée par `PublicTablesArchitectureTests`). Elle est tenue à jour par les événements `staff.professional-profile-changed`, `staff.act-changed`, `staff.membership-changed`, `staff.professional-*`, `appointment.slots-changed` et `compliance.coverage-catalog-imported`, et par les commandes de l'établissement.

**Reconstruction complète** (idempotente : rejouée, elle ne change rien ; sans effet si la projection est déjà exacte) :

```bash
cd Healthy.Directory/src/Healthy.Directory.Api
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=HealthyDirectory;Username=healthy_app;Password=$HEALTHY_DB_APP_PASSWORD" \
ConnectionStrings__DirectorySystem="Host=localhost;Port=5432;Database=HealthyDirectory;Username=healthy_directory_system;Password=$HEALTHY_DB_DIRECTORY_SYSTEM_PASSWORD" \
dotnet run -- rebuild-search
```

(ou `dotnet Healthy.Directory.Api.dll rebuild-search` depuis l'image). Il n'y a aucune route HTTP. Le processus affiche le nombre d'établissements recalculés et se termine ; les événements `directory.listing-changed` (nom ou publication modifiés) sont écrits dans l'outbox et partent au démarrage suivant du service. À utiliser après une restauration, un défaut prolongé de la messagerie ou un écart constaté entre une fiche et la recherche.


**Rattrapage des sites vers Appointment (`publish-sites`, itération 15, D4)** : Appointment projette les sites par `directory.site-changed`. Pour un environnement dont des sites existent avant la mise en service du consommateur (ou après une perte de messages), lancer `dotnet Healthy.Directory.Api.dll publish-sites` (même contexte de connexion que `rebuild-search` ; `kubectl -n healthy exec deploy/directory-api -- dotnet Healthy.Directory.Api.dll publish-sites`). La commande écrit dans l'outbox un événement par site existant de chaque établissement non supprimé, affiche leur nombre et s'arrête ; les événements partent au démarrage suivant de Directory. Idempotente : le consommateur d'Appointment est un upsert daté, la rejouer est sans effet de bord.

**Réservation en ligne des actes publiés (itération 15, D10)** : la fiche publique expose `onlineBooking` pour chaque acte (colonne `OnlineBooking` de `PublicActs`, présente depuis la migration `AddSearchProjection`, alimentée par `staff.act-changed` ; aucune migration nouvelle). La valeur est donc exacte pour tout acte dont l'événement a été reçu ; **après le déploiement, aucune action n'est requise pour les actes déjà projetés**. Si un environnement a été restauré ou a perdu des événements `staff.act-changed`, republier les actes depuis Staff (`republish-directory`) ; `rebuild-search` recalcule seulement les lignes de recherche à partir de `PublicActs`, il ne relit pas Staff.

**Amorçage d'un environnement existant (REV-14-003)** : les projections de Directory ne se remplissent que par les événements. Un professionnel inscrit et un acte créé **avant** le déploiement de l'itération 14 n'ont ni profil ni acte dans Directory tant que rien ne les republie, et `directory_listings` de Patient (favoris) ne connaît aucune fiche : `addFavorite` répond `404 directory.not_found`. À jouer **une fois** à la mise en service de l'itération 14 sur un environnement qui contient déjà des données (la recette k3s notamment), dans cet ordre :

1. **Staff**, republier l'existant : `dotnet Healthy.Staff.Api.dll republish-directory`. La commande écrit dans l'outbox un `staff.professional-profile-changed` par professionnel (tous établissements), puis un `staff.act-changed` par acte et un `staff.membership-changed` par appartenance (établissement par établissement, sous le contexte d'établissement ; appartenances depuis la recette de l'itération 15), à la date courante, affiche les compteurs et s'arrête (aucun serveur HTTP). Les événements partent au démarrage suivant du service : **le service Staff doit être démarré** pour les publier. Idempotente : Directory recalcule par clé et ignore un événement plus ancien que son état.
2. Attendre l'écoulement : file d'attente de Directory vide (`directory.staff.professional-profile-changed`, `directory.staff.act-changed`, console RabbitMQ), outbox de Staff sans message non publié.
3. **Directory**, republier les fiches vers Patient : `dotnet Healthy.Directory.Api.dll rebuild-search --republish`. Après le recalcul, la commande écrit un `directory.listing-changed` pour **chaque** cible publiée (`published = true`) et chaque cible connue non publiée (établissements, praticiens ayant un profil ; `published = false`), même sans changement. Volume : une ligne d'outbox par cible. Le consommateur de Patient est un upsert par (nature, cible), daté : rejouer l'étape est sans effet de bord. Le service Directory doit être démarré pour publier.
4. Attendre la file `patient.directory.listing-changed`, puis contrôler : `GET /api/v1/directory/search` trouve un praticien antérieur à l'itération 14, et `POST /api/v1/patients/me/favorites` réussit pour lui.

`staff.act-changed` est consommé par Directory et, depuis l'itération 15, par Appointment (projection `Acts`) : la republication n'a pas d'effet de bord sur les rendez-vous ni sur les périodes occupées (tests `ActRepublicationNoSideEffectTests`). **Recette k3s** : les commandes se lancent dans les pods existants, sans manifeste ni Job supplémentaire :

```bash
kubectl -n healthy exec deploy/staff-api -- dotnet Healthy.Staff.Api.dll republish-directory
kubectl -n healthy exec deploy/directory-api -- dotnet Healthy.Directory.Api.dll rebuild-search --republish
```

(le pod garde ses variables d'environnement, donc ses chaînes de connexion). Un second passage ne change rien, hormis la republication des mêmes événements.
Seuil de similarité du texte : `Directory:Search:SimilarityThreshold` (défaut 0,5).

## Catalogue CMU : import et historique (itération 14)

Le catalogue de couverture CMU (prestations couvertes, part restant à la charge du patient, établissements conventionnés) est tenu par **Compliance** (`coverage_catalog_versions` et `coverage_catalog_services`, sans RLS, versions en ajout seul). Information déclarative : aucune convention avec la CNAM, aucune donnée officielle n'est livrée. La version en vigueur est la plus récemment importée ; les précédentes sont conservées.

**Importer** (rôle `platform_admin`) : écran « Catalogue CMU » du back-office (dépôt du fichier JSON, aperçu du nombre de prestations et d'établissements, confirmation, historique des versions), ou par l'API :

```bash
# Jeton du compte platform-admin du realm de développement (client healthy-e2e, flux par mot de passe : développement et pile Compose seulement)
TOKEN_PLATFORM_ADMIN=$(curl -s -d grant_type=password -d client_id=healthy-e2e -d username=platform-admin -d password=pro-dev-password \
  http://localhost:8080/realms/professionals/protocol/openid-connect/token | python3 -c "import sys,json; print(json.load(sys.stdin)['access_token'])")
curl -X PUT http://localhost:5160/api/v1/admin/coverage/catalog \
  -H "Authorization: Bearer $TOKEN_PLATFORM_ADMIN" -H "Content-Type: application/json" \
  -H "Idempotency-Key: $(uuidgen)" \
  --data @docs/realisation/recette/donnees/catalogue-cmu-recette.json
```

Format du fichier : `source` (200 caractères au plus), `referenceDate` (`AAAA-MM-JJ`, non future), `coveredServices` (au moins une prestation : `code` unique, `label`, `patientShareRate` de 0 à 1), `conventionedEstablishmentIds` (UUID uniques des établissements conventionnés, éventuellement aucun). Toute erreur renvoie `400` `compliance.invalid_coverage_catalog` et **rien** n'est écrit. Le jeu **fictif** de recette est `docs/realisation/recette/donnees/catalogue-cmu-recette.json` (remplacer les identifiants d'établissements par ceux de la recette). Commande jouée le 18/12/2026 sur la pile Compose : `200`, nouvelle version visible dans l'historique (`/api/v1/admin/coverage/catalog/versions`) ; les identifiants du fichier sont des valeurs fictives, le jeu de données de recette (voir plus bas) les remplace par ceux des établissements créés.

L'import écrit dans une seule transaction la version, la ligne `import-coverage-catalog` du journal d'audit (voir « Consulter le journal d'audit ») et l'événement `compliance.coverage-catalog-imported` (outbox), consommé par Directory pour `accepts_cmu` des fiches ; un rejeu avec la même `Idempotency-Key` ne crée pas de deuxième version. **Lire** : `GET /api/v1/coverage/catalog` (anonyme ; `404` `compliance.coverage_catalog_missing` avant tout import) et `GET /api/v1/admin/coverage/catalog/versions` (historique, `platform_admin`). Revenir à une version précédente : réimporter son contenu (une nouvelle version est créée).

## Agenda et disponibilités (itération 15)

Appointment tient l'agenda de la plateforme (plages, blocages, créneaux calculés, prochaine disponibilité). Contrat : [README du service](../Healthy.Appointment/README.md) ; décisions : [note de l'itération 15](realisation/implementation-notes/iteration-15.md).

### Rôle système `healthy_appointment_system` sur un volume ou un cluster déjà initialisé

Le rôle lit les deux vues système `professional_availability_windows` et `professional_occupied_periods` (chevauchement entre établissements, RG-033 ; ni `SUPERUSER`, ni `BYPASSRLS`). `docker/postgres/init.sh` ne s'exécute qu'à la **création** du volume : sur un PostgreSQL existant (poste de développement, cluster k3s de recette), le rôle se crée **à la main, avant** de lancer la migration `AddAgenda`. Cette migration n'accorde ses droits (vues, colonnes de `AvailabilityRules` et de `Slots`, politiques `system_read_windows` et `system_read_occupied`) **que si le rôle existe** et, sinon, émet un `WARNING` PostgreSQL (`healthy_appointment_system is missing: system grants skipped`) qui apparaît dans le journal du Job `migrations` (REV-15-002) : à rechercher avant de poursuivre (`kubectl -n healthy logs job/migrations | grep -i "is missing"`). Sans le rôle, les routes de plages et de créneaux échouent (connexion du contexte système refusée).

1. **Clé du mot de passe** : `HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD`, dans `.env` (développement, valeur de `.env.example` : `healthy_appointment_system_dev`) et dans `deploy/secrets.recette.env` (recette). `create-secrets-recette.sh` **refuse** un fichier sans cette clé (« Missing value ») ; ne pas relancer `--init` (il refuse d'écraser le fichier, et regénérerait tous les mots de passe) : ajouter la ligne à la main, puis rejouer le script pour mettre à jour le Secret `healthy-secrets` :

```bash
echo "HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD=$(openssl rand -base64 33 | tr -d '/+=\n' | cut -c1-32)" >> deploy/secrets.recette.env
bash deploy/scripts/create-secrets-recette.sh
```

2. **Créer le rôle** (superutilisateur `postgres`), puis les droits de connexion et l'extension, avec le **même** mot de passe que le Secret ou `.env` :

```bash
# Pile Compose (conteneur healthy-postgres) ; HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD exporté dans le shell
docker exec -i healthy-postgres psql -v ON_ERROR_STOP=1 -U postgres -d postgres -v pw="$HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD" <<'SQL'
CREATE ROLE healthy_appointment_system LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'pw';
SQL
docker exec -i healthy-postgres psql -v ON_ERROR_STOP=1 -U postgres -d HealthyAppointment < docker/postgres/init-appointment.sql

# Cluster k3s de recette : même SQL dans le pod PostgreSQL
PW=$(kubectl -n healthy get secret healthy-secrets -o jsonpath='{.data.HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD}' | base64 -d)
kubectl -n healthy exec -i sts/postgres -- psql -v ON_ERROR_STOP=1 -U postgres -d postgres -v pw="$PW" <<'SQL'
CREATE ROLE healthy_appointment_system LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'pw';
SQL
kubectl -n healthy exec -i sts/postgres -- psql -v ON_ERROR_STOP=1 -U postgres -d HealthyAppointment < docker/postgres/init-appointment.sql
```

3. **Migrer** (`--context AppointmentDbContext`, voir « Migrations de bases de données » ; sur k3s, le Job `migrations` par `deploy/scripts/deploy-local-images.sh --build --restart`), puis redémarrer `appointment-api` (il lit la clé au démarrage : `kubectl -n healthy rollout restart deploy/appointment-api`).
4. **Si la migration `AddAgenda` a déjà été appliquée sans le rôle** : créer le rôle (étape 2), puis accorder les droits à la main, en superutilisateur, dans `HealthyAppointment` :

```sql
GRANT SELECT ON professional_availability_windows TO healthy_appointment_system;
GRANT SELECT ("ProfessionalId", "EstablishmentId", "Weekday", "StartTime", "EndTime", "ValidFrom", "ValidTo") ON "AvailabilityRules" TO healthy_appointment_system;
CREATE POLICY system_read_windows ON "AvailabilityRules" FOR SELECT TO healthy_appointment_system USING (true);
GRANT SELECT ON professional_occupied_periods TO healthy_appointment_system;
GRANT SELECT ("ProfessionalId", "Start", "End") ON "Slots" TO healthy_appointment_system;
CREATE POLICY system_read_occupied ON "Slots" FOR SELECT TO healthy_appointment_system USING (true);
```

5. **Contrôle** : `SELECT rolname, rolsuper, rolbypassrls FROM pg_roles WHERE rolname = 'healthy_appointment_system';` (faux, faux) ; `GET /api/v1/slots?professionalId=<id>&actId=<id>` répond `200` (liste vide si le praticien n'a pas de plage), non une erreur serveur.

Un cluster où seule la clé du Secret a été ajoutée, sans le rôle, voit `appointment-api` démarrer mais échouer à la première lecture d'un créneau ou à la première création de plage (authentification du rôle refusée).

### Rattrapage des sites (`publish-sites`)

Appointment valide le site d'une plage à partir de sa projection `Sites`, alimentée par `directory.site-changed`. Après la mise en service de l'itération 15 sur un environnement qui a déjà des sites (ou après une perte de messages), une création de plage répond `400` `appointment.invalid_availability_rule` (site inconnu) tant que la projection est vide. Rattrapage : `dotnet Healthy.Directory.Api.dll publish-sites` (k3s : `kubectl -n healthy exec deploy/directory-api -- dotnet Healthy.Directory.Api.dll publish-sites`), détaillé dans « Annuaire : projection de recherche et `rebuild-search` ». De même, les **actes**, **appartenances** et **noms affichés** ne parviennent à Appointment que par `staff.act-changed`, `staff.membership-changed` et `staff.professional-profile-changed` : un environnement antérieur les reçoit par `dotnet Healthy.Staff.Api.dll republish-directory` (même procédure d'amorçage que l'annuaire, étape 1), à jouer **après** le déploiement d'Appointment (ses files existent alors). Les paramètres d'établissement (`directory.establishment-settings-changed`) sont rejoués par la modification d'un paramètre ; à défaut, Appointment applique les défauts de 60 jours d'horizon et 2 heures de délai.

### Prochaine disponibilité : recalcul horaire et rattrapage

- **Publication** : `appointment.slots-changed` (par praticien et par site) est écrit dans l'outbox **seulement si la valeur calculée change** (création, modification ou suppression d'une plage, blocage, levée, projections modifiées). La table `NextAvailabilities` garde la dernière valeur publiée.
- **Tâche horaire** : un service hébergé d'Appointment (période d'une heure) recalcule chaque couple (établissement, praticien) qui a des plages, sous un verrou `FOR UPDATE SKIP LOCKED` (deux instances ne traitent pas le même praticien) ; elle fait avancer la valeur quand le temps passe (un créneau entre dans l'horizon, le premier créneau est dépassé) et rattrape un recalcul qui avait échoué après l'enregistrement d'une plage. Elle reprend aussi les praticiens qui n'ont plus de plage mais gardent une valeur publiée non nulle (recalcul échoué à la suppression de leur dernière plage, REV-15-003) ; limite : seuls les établissements qui ont encore au moins une plage sont parcourus (le rôle système ne lit que les vues). Un recalcul sans changement ne publie rien.
- **Révocation d'une appartenance** : quand `staff.membership-changed` retire à un praticien son appartenance active de praticien (`revoked`, `expired` ou rôle retiré), Appointment supprime ses plages et ses blocages de cet établissement et recalcule la prochaine disponibilité (REV-15-001) ; une suspension ne supprime rien. Une suppression par erreur se rattrape en recréant les plages.
- **Forcer un recalcul** : redémarrer le pod `appointment-api` (la tâche s'exécute au démarrage, puis toutes les heures) ou, pour un seul praticien, modifier puis rétablir une de ses plages. La liste des valeurs : `SELECT "ProfessionalId", "SiteId", "NextAvailableAt", "PublishedAt" FROM "NextAvailabilities";` (sous le rôle `healthy_migrator`, la RLS s'applique par établissement : positionner `SET app.establishment_id = '<id>'` ou lire en superutilisateur).
- **Désactiver** : `Agenda__NextAvailability__Enabled=false` (variable d'environnement du déploiement `appointment-api`, ou `Agenda:NextAvailability:Enabled` dans `appsettings`) ; à réserver à une instance de maintenance ou à un test : sans la tâche, une valeur nulle ne devient jamais non nulle sans événement.
- **Côté annuaire** : `directory.search_entries.next_available_at` suit `appointment.slots-changed` ; le tri par disponibilité et le filtre « disponible avant » en dépendent. Si un message est perdu (DLQ `directory.appointment.slots-changed.dlq`), rejouer la DLQ (« Rejouer un message de la DLQ ») ou, plus simplement, forcer le recalcul ci-dessus après avoir fait modifier la valeur (la publication n'a lieu qu'au changement : un recalcul identique ne republie pas). **Limite** : il n'existe pas de commande de republication totale ; une valeur perdue pour un praticien dont rien ne change se corrige en modifiant puis rétablissant une plage.

### Heure locale et fuseau

Plages et créneaux sont en heure locale `Africa/Abidjan` (`Agenda:TimeZone`, UTC+0 sans changement d'heure) ; une date sans fuseau reçue par `GET /slots` est lue comme UTC. Changer le fuseau recalcule les créneaux à la volée mais ne republie les prochaines disponibilités qu'au prochain changement ou à la prochaine passe horaire.

## Réservation et notifications (itération 16)

Appointment tient les rendez-vous, la liste d'attente et les projections `guardianships` et `Listings` ; Notification planifie et envoie les SMS. Contrats : [catalogue](events/catalogue-evenements.md) ; décisions et limites : [note de l'itération 16](realisation/implementation-notes/iteration-16.md).

### Données de l'ancien modèle de rendez-vous : perdues

La migration `AddBooking` d'Appointment **supprime puis recrée** la table `Appointments`. Les rendez-vous de l'ancien modèle sont perdus, sans reprise ni retour arrière (le `Down` ne les rend pas). Aucune donnée de production n'existe à ce jour (pilote non ouvert). Sur un poste ou un cluster de recette, le jeu `Seed` recrée des rendez-vous. **Avant tout environnement avec des données réelles**, vérifier que la table est vide.

### Rattrapage des projections nouvelles

Les projections ne se remplissent que par les événements. Sur un environnement qui contient déjà des données, déployer d'abord Appointment et Notification (les files doivent exister), puis jouer, dans cet ordre :

```bash
# 1. Noms des praticiens, actes et appartenances
kubectl -n healthy exec deploy/staff-api -- dotnet Healthy.Staff.Api.dll republish-directory
# 2. Sites (Appointment et noms de site des SMS de Notification)
kubectl -n healthy exec deploy/directory-api -- dotnet Healthy.Directory.Api.dll publish-sites
# 3. Fiches publiées (table Listings d'Appointment) : sans elle, ni créneau ni réservation
kubectl -n healthy exec deploy/directory-api -- dotnet Healthy.Directory.Api.dll rebuild-search --republish
# 4. Consentements au traitement des données en vigueur (contrôle à la réservation)
kubectl -n healthy exec deploy/compliance-api -- dotnet Healthy.Compliance.Api.dll republish-consents
# 5. Profils des comptes et personnes à charge (contrôle du profil, et liens de responsabilité d'Appointment)
kubectl -n healthy exec deploy/patient-api -- dotnet Healthy.Patient.Api.dll republish-profiles
```

**Sans les commandes 4 et 5, les patients existants ne peuvent plus réserver** (`409 appointment.consent_required` ou `appointment.profile_incomplete`) : un consentement ou un profil inconnu d'Appointment est refusé. Les jouer après avoir appliqué les migrations (`AddBookingEligibility` d'Appointment, `AddConsentRepublication` de Compliance) et après le déploiement d'Appointment (ses files doivent exister). Elles écrivent dans l'outbox (Compliance et Patient doivent tourner pour publier), affichent le nombre d'événements et s'arrêtent ; elles sont rejouables, ne déclenchent ni SMS ni synchronisation Keycloak (`patient.registered` n'est pas republié) et n'écrivent aucune donnée personnelle dans les journaux. `republish-consents` ne rejoue que les consentements en vigueur, pas les retraits : un `compliance.consent-revoked` perdu se rejoue depuis la DLQ. `republish-profiles` ne reprend pas les fiches sans compte ni responsable (anciennes fiches créées par le personnel).

Hors cluster, les mêmes commandes se lancent comme à la section « Annuaire ». Les services Staff et Directory doivent tourner pour publier l'outbox. Contrôle : `GET /api/v1/slots?professionalId=<id>&actId=<id>` rend des créneaux pour un praticien publié. Sans la troisième commande, une fiche **absente** de `Listings` vaut « non publiée ».

Deux cas particuliers :

- **Paramètres d'établissement** (délai d'annulation, paiement sur place, rappels) : une modification d'un paramètre les rejoue. D'ici là, les défauts s'appliquent : 24 h d'annulation gratuite, paiement sur place autorisé, rappels `D-1@18:00` et `PT2H`.
- **Proches déclarés avant le déploiement** : tant que la commande 5 (`republish-profiles`) n'est pas jouée, `guardianships` d'Appointment est vide et la réservation pour ce proche répond `404` `appointment.patient_not_found`. La commande publie `patient.dependent-added` pour chaque responsable de chaque personne à charge.

### Rappels et SMS en échec

Chaque SMS de rendez-vous ou d'offre est une ligne de `ScheduledNotifications` (base `HealthyNotification`, sans RLS, sans texte ni téléphone) : `scheduled`, `sent`, `cancelled` ou `failed`. La tâche passe toutes les 15 secondes (`Notification:Delivery:Enabled`). Après **trois essais** (attentes de 1 puis 5 minutes, `Notification:Delivery:RetryDelays`), la ligne passe à `failed` : journal `Notification <id> abandoned after 3 attempts (<code>).`, événement `notification.delivery-failed` (aucun consommateur), métrique `notification.delivery.failed` (instrument `Healthy.Notification`, visible seulement si OpenTelemetry est exporté). Codes : `provider_error`, `invalid_recipient`, `timeout`, `unknown`.

```bash
docker exec -e PGPASSWORD=healthy_migrator_dev healthy-postgres \
  psql -h 127.0.0.1 -U healthy_migrator -d HealthyNotification \
  -c 'SELECT "Id", "Kind", "Status", "Attempts", "DueAt", "NextAttemptAt", "Code" FROM "ScheduledNotifications" ORDER BY "DueAt" DESC LIMIT 30;'
# cluster k3s : kubectl -n healthy exec -i sts/postgres -- psql -U postgres -d HealthyNotification -c '...'
```

**Aucune commande ne relance un envoi `failed`** : le SMS est perdu et aucune notification de l'application n'est créée pour lui. Le rendez-vous reste valable et visible dans « Mes rendez-vous ». Corriger la cause (fournisseur, contact absent de `PatientContacts`) pour les envois suivants. Des envois restés `scheduled` bien après `NextAttemptAt` : vérifier que `notification-api` tourne et que la tâche n'est pas désactivée.

### Simulateur SMS en mode échec (recette)

`Sms:FailureMode` (variable de pile `HEALTHY_SMS_FAILURE_MODE`) vaut `none`, `provider_error`, `timeout` ou `invalid_recipient`. Il fait échouer **tous** les SMS de Notification (ceux du compte patient compris), pas les codes de connexion de Keycloak. Refusé en Production.

```bash
# Pile Compose
HEALTHY_SMS_FAILURE_MODE=provider_error docker compose -f docker-compose.yml -f docker-compose.full.yml up -d notification-api
# retour à la normale : la même commande avec HEALTHY_SMS_FAILURE_MODE=none

# Cluster k3s de recette
kubectl -n healthy set env deployment/notification-api Sms__FailureMode=provider_error
kubectl -n healthy set env deployment/notification-api Sms__FailureMode-     # retour à la normale
```

Un envoi atteint `failed` après environ 6 minutes. Si Flux est amorcé, il peut annuler la variable posée à la main : geler d'abord (`flux suspend kustomization healthy-recette`), puis `flux resume`.

### Offres de liste d'attente

Une offre vaut **30 minutes** (valeur du code, non réglable). La tâche d'Appointment passe chaque minute (`Agenda:WaitlistOffers:Enabled`, défaut `true`) : elle fait échoir les offres et passe à l'inscrit suivant. Désactivée, les offres restent ouvertes.

### Réimport des realms Keycloak

`--import-realm` ignore un realm qui existe. Le thème `seneya-pro`, les flux (clé d'accès, « mot de passe oublié »), les traces d'administration et l'attribut `mfa_logout_pending` ne s'appliquent donc qu'après un réimport. En Compose, la base de Keycloak n'est pas persistante : recréer le conteneur suffit. **Sur k3s, elle l'est** (volume `keycloak-data`) : redémarrer ne suffit pas, le journal affiche `Realm 'professionals' already exists. Import skipped`. Il faut repartir d'un volume neuf, et donc recréer aussi les données des services, qui ne seraient plus rattachées à aucun compte.

```bash
docker compose up -d --build --force-recreate keycloak        # pile Compose (le thème est dans l'image)
# Cluster k3s : un redémarrage ne réimporte rien (volume keycloak-data), voir ci-dessus
```

**Perte** : tous les comptes et enrôlements (TOTP, clés d'accès) créés à la main, et aussi les comptes créés par les services (patients inscrits, professionnels invités). Les bases des services gardent leurs profils, qui ne sont plus rattachés. Pour un environnement cohérent, repartir de zéro : `docker compose -f docker-compose.yml -f docker-compose.full.yml down -v` (toutes les données), redémarrer, relancer le jeu `Seed`.

### Pile complète sous WSL : mémoire et arrêt de k3s

La machine virtuelle WSL du poste a **7 815 Mo** au total. Relevé de l'itération 16, k3s arrêté et images déjà construites : 7 098 Mo disponibles avant démarrage, **4 821 Mo juste après**, de 4 150 à 4 314 Mo après les tests. **Arrêter k3s avant la pile**, puis le redémarrer après.

```bash
sudo /usr/local/bin/k3s-killall.sh      # arrête k3s et ses conteneurs (les données restent)
# ... pile Compose (COMPOSE_PARALLEL_LIMIT=1 pour construire sans saturer la mémoire), puis down
sudo systemctl start k3s                # reprise de la recette
```

L'adresse de WSL peut changer au redémarrage : vérifier la ligne `hosts` (« Accès depuis Windows »).

## Paiement en ligne (itération 17)

Service **Payment** (base `HealthyPayment`, port 5174 en local), simulateur seul (refusé en `Production`). Décisions : [note de l'itération 17](realisation/implementation-notes/iteration-17.md).

### Réglages et secrets

| Réglage | Développement (compose full) | Recette (k3s, `Staging`) | Production |
| --- | --- | --- | --- |
| `Booking__OnlinePaymentEnabled` (Appointment **et** Directory, même valeur) | `true` (`HEALTHY_ONLINE_PAYMENT_ENABLED`) | `true` | `false` (défaut), tant qu'aucun agrégateur réel n'est branché |
| `SimulatorCheckout__Enabled` (Gateway) | `true` | `true` | désactivé (défaut) |
| `Payment__Simulator__NotificationUrl` | `http://gateway:8080/api/v1/payments/webhooks/simulator` | même adresse interne | sans objet |
| `Payment__Simulator__CheckoutBaseUrl` | `http://localhost:5160/simulator/checkout` | `https://api.recette.seneya.local/simulator/checkout` | sans objet |
| `Payment__AllowedRedirectHosts__0` | `localhost` | `api.recette.seneya.local` | hôte de la page de l'agrégateur |

Secrets : `HEALTHY_PAYMENT_WEBHOOK_SECRET` (signature des notifications, `Payment__Webhook__Secret`, 32 caractères au moins) et `HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD` (rôle `healthy_payment_system`) : `.env` en développement (valeurs de `.env.example`), `deploy/secrets.recette.env` puis Secret `healthy-secrets` en recette.

`Booking__PaymentHoldMinutes` (15) et `Booking__PaymentExpiry__Enabled` (`true`) gardent leur défaut. La page de paiement par carte du simulateur utilise l'adresse `localhost` en développement : elle ne s'ouvre ni depuis un émulateur (`10.0.2.2`) ni depuis un autre poste.

### Base et rôle sur un volume ou un cluster déjà initialisé

`docker/postgres/init.sh` ne s'exécute qu'à la **création** du volume. Sur un PostgreSQL existant, créer à la main le rôle puis la base, **avant** la migration `InitialCreate` de Payment : sans le rôle, les droits des vues de supervision sont omis (`WARNING` `healthy_payment_system is missing: supervision grants skipped` dans le journal des migrations). Sans la base, le Job `migrations` échoue.

1. **Secrets** (recette) : ajouter les deux lignes à la main (ne pas relancer `--init`), puis rejouer le script. `create-secrets-recette.sh` refuse un fichier sans ces clés.

```bash
rand() { openssl rand -base64 33 | tr -d '/+=\n' | cut -c1-32; }
echo "HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD=$(rand)" >> deploy/secrets.recette.env
echo "HEALTHY_PAYMENT_WEBHOOK_SECRET=$(rand)" >> deploy/secrets.recette.env
bash deploy/scripts/create-secrets-recette.sh
```

2. **Rôle, base et droits**, depuis la racine du dépôt :

```bash
# Pile Compose : exporter d'abord HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD (même valeur que .env)
PSQL="docker exec -i healthy-postgres psql -v ON_ERROR_STOP=1 -U postgres"
PW="$HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD"
# Cluster k3s de recette : à la place des deux lignes ci-dessus
# PSQL="kubectl -n healthy exec -i sts/postgres -- psql -v ON_ERROR_STOP=1 -U postgres"
# PW=$(kubectl -n healthy get secret healthy-secrets -o jsonpath='{.data.HEALTHY_DB_PAYMENT_SYSTEM_PASSWORD}' | base64 -d)

$PSQL -d postgres -v pw="$PW" <<'SQL'
CREATE ROLE healthy_payment_system LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE PASSWORD :'pw';
SQL
$PSQL -d postgres -v database=HealthyPayment < docker/postgres/init-database.sql   # base, propriétaire, droits de healthy_app
$PSQL -d HealthyPayment < docker/postgres/init-payment.sql                         # CONNECT et USAGE du rôle système
```

3. **Déployer et migrer** : pile Compose, `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` ; k3s, supprimer le Job (`kubectl -n healthy delete job migrations`) puis appliquer (Flux, ou `deploy/scripts/deploy-local-images.sh --build --restart`).
4. **Contrôle** : `bash deploy/scripts/smoke-recette.sh` vérifie la base, le rôle et ses droits sur les trois vues (`/health` seul ne voit pas le rôle système).
5. **Si la migration a été appliquée sans le rôle** : créer le rôle et jouer `init-payment.sql` (étape 2), puis, en superutilisateur dans `HealthyPayment` :

```sql
GRANT SELECT ON platform_payments, platform_refunds, platform_payment_events TO healthy_payment_system;
GRANT SELECT ("Id", "AppointmentId", "AppointmentCode", "EstablishmentId", "PatientId", "AmountXof", "Channel", "Status", "FailureReason",
  "PayerPhoneMasked", "Provider", "ProviderReference", "ProviderFeeXof", "PlatformCommissionXof", "RefundedAmountXof",
  "CreatedAt", "CompletedAt", "UnappliedAt", "AppliedAt") ON "PaymentTransactions" TO healthy_payment_system;
GRANT SELECT ("Id", "PaymentId", "EstablishmentId", "PatientId", "AmountXof", "Status", "Cause", "CreatedAt", "CompletedAt") ON "Refunds" TO healthy_payment_system;
GRANT SELECT ("PaymentId", "EstablishmentId", "PatientId", "Kind", "FromStatus", "ToStatus", "Source", "OccurredAt") ON "PaymentEvents" TO healthy_payment_system;
GRANT SELECT (dependent_patient_id, guardian_patient_id, removed_at) ON guardianships TO healthy_payment_system;
CREATE POLICY supervision_read ON "PaymentTransactions" FOR SELECT TO healthy_payment_system USING (true);
CREATE POLICY supervision_read ON "Refunds" FOR SELECT TO healthy_payment_system USING (true);
CREATE POLICY supervision_read ON "PaymentEvents" FOR SELECT TO healthy_payment_system USING (true);
```

### Rattrapages au déploiement (dans cet ordre)

Les événements publiés avant la création d'une file sont perdus : jouer les commandes **après** le démarrage des nouvelles versions.

1. Attendre que `payment-api` et `appointment-api` soient prêts (leurs files existent alors).
2. **Proches déjà déclarés** (Payment ignore sinon les liens de responsabilité : une responsable ne peut ni payer ni voir le paiement d'un proche antérieur) : `kubectl -n healthy exec deploy/patient-api -- dotnet Healthy.Patient.Api.dll republish-profiles`
3. **Pourcentage d'acompte** des établissements existants (sinon Appointment l'ignore et demande le tarif entier pour un acte sans acompte) : `kubectl -n healthy exec deploy/directory-api -- dotnet Healthy.Directory.Api.dll publish-settings`

En Compose : `docker compose -f docker-compose.yml -f docker-compose.full.yml exec patient-api dotnet Healthy.Patient.Api.dll republish-profiles`, puis la même forme avec `directory-api` et `publish-settings`. Les deux commandes écrivent dans l'outbox (le service doit tourner pour publier) et sont rejouables. Un montant déjà figé sur un rendez-vous ne change pas.

### Changer le secret de signature des notifications

Seul `payment-api` le lit (le simulateur signe et vérifie dans le même service).

- Compose : modifier `HEALTHY_PAYMENT_WEBHOOK_SECRET` dans `.env`, puis `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d payment-api`.
- Recette : modifier `deploy/secrets.recette.env`, `bash deploy/scripts/create-secrets-recette.sh`, `kubectl -n healthy rollout restart deploy/payment-api`.

Une notification signée avec l'ancien secret est refusée (`401`) ; le rattrapage règle la transaction. La clé des empreintes d'idempotence de Payment en est dérivée : pendant 24 heures, le rejeu d'une requête émise avant le changement, avec la même `Idempotency-Key`, est refusé `422` `idempotency.key_reused`. Avec un agrégateur réel, le changement devra être coordonné avec lui.

### Paiement bloqué (en attente)

Symptôme : alerte `pending_too_long` (plus de 30 minutes) dans `GET /api/v1/admin/payments?alert=pending_too_long` (POL-192), jauge `healthy.payment.pending_stale`.

1. Le rattrapage interroge l'agrégateur toutes les 2 minutes pendant 30 minutes, puis toutes les heures pendant 24 heures ; au-delà, la transaction reste ouverte et signalée, **jamais échouée d'office**.
2. Lire les transitions : `GET /api/v1/admin/payments/{paymentId}` (la consultation est journalisée).
3. Chercher la cause dans les journaux de `payment-api` (agrégateur injoignable, réponse discordante : `healthy.payment.verification_mismatch`, notification refusée : `healthy.payment.webhook_rejected`) et dans les DLQ `payment.*` et `appointment.payment.*` (« Rejouer un message de la DLQ »).
4. Il n'existe **pas** de commande pour forcer l'état : ne pas modifier la base à la main. Au-delà de 24 heures, vérifier chez l'agrégateur avec la référence du détail et escalader.

Le rendez-vous, lui, expire après 15 minutes ; un succès tardif le confirme si le créneau est libre, sinon il est remboursé.

### Remboursement en échec ou en attente

- **En échec** (`refund_failed`, après trois essais à 5 minutes d'intervalle) : relever la cause dans les journaux de `payment-api` et vérifier chez l'agrégateur qu'aucun remboursement n'a eu lieu. L'établissement peut alors demander un remboursement manuel (portail pro, ou `POST /api/v1/payments/{paymentId}/refunds`, motif obligatoire, `Idempotency-Key`). Un paiement encaissé mais non appliqué, y compris un succès tardif resté `failed`, reste remboursable de la même façon. `payment.not_refundable` signifie qu'aucun encaissement n'est enregistré ou que tout est déjà remboursé : vérifier alors chez l'agrégateur et escalader.
- **En attente depuis plus de 24 heures** (alerte `refund_pending_too_long`) : l'agrégateur a accepté la demande sans l'avoir fait aboutir. Ne **pas** redemander de remboursement (risque de double versement) : vérifier chez l'agrégateur avec la référence, puis escalader.

### Succès non appliqué

Alerte `success_not_applied` (jauge `healthy.payment.success_not_applied`), à traiter en priorité. Elle est levée tant que le paiement n'est pas remboursé en totalité, si :

- le rendez-vous a déclaré le paiement inapplicable, ou le succès est arrivé sur une transaction échouée ou après l'annulation (un remboursement automatique est alors demandé) ; **ou**
- le paiement est `succeeded` depuis **plus de 15 minutes** sans que Payment ait reçu la confirmation du rendez-vous (`appointment.booked`).

Que faire :

1. Lire le détail (`GET /api/v1/admin/payments/{paymentId}`). Un remboursement en échec ou en attente : « Remboursement en échec ou en attente » ci-dessus.
2. Sinon, chercher un message dans ces files mortes, dans cet ordre :

| File | Ce qui n'a pas été traité |
| --- | --- |
| `appointment.payment.succeeded.dlq` | Appointment n'a pas appliqué le succès |
| `payment.appointment.booked.dlq` | le rendez-vous est confirmé, Payment ne l'a pas noté (fausse alerte) |
| `payment.appointment.payment-unapplied.dlq` | le rendez-vous a refusé le paiement, le remboursement n'est pas créé |

3. Corriger la cause puis rejouer selon [Rejouer un message de la DLQ](#rejouer-un-message-de-la-dlq), avec une différence : publier **dans la file visée** (page de la file sans `.dlq`, « Publish message »), et non dans `healthy.exchange`, pour ne pas redonner le message aux autres consommateurs (au-delà de 7 jours, un `appointment.booked` republié à tous renverrait le SMS de confirmation).
4. Vérifier l'effet : rendez-vous confirmé ou remboursement créé, puis alerte disparue.

**Effet d'un rejeu tardif de `payment.succeeded`** (Appointment) :

- message déjà traité pour ce paiement : sans effet ;
- rendez-vous encore `pending_payment` et non commencé : confirmé ; commencé : expiré, et le paiement est remboursé ;
- rendez-vous `expired` : le créneau est **repris et confirmé** (SMS de confirmation au patient, parfois longtemps après) s'il est encore libre, futur, et si la reprise reste permise ; sinon `appointment.payment-unapplied` et remboursement intégral. La reprise est refusée pour un créneau pris, un rendez-vous commencé, un compte supprimé, un praticien ou un établissement suspendu, un praticien qui n'exerce plus là, la limite de 3 rendez-vous avec le praticien atteinte ou un autre rendez-vous du patient au même moment ;
- rendez-vous annulé : remboursement intégral.

Prévenir le patient avant de rejouer un message ancien. Si aucune de ces files ne contient de message, il n'existe pas de commande pour corriger l'état : ne pas modifier la base, vérifier le rendez-vous et escalader.

**Files mortes à surveiller** (liées au paiement) : `appointment.payment.succeeded.dlq`, `appointment.payment.failed.dlq`, `payment.appointment.payment-requested.dlq`, `payment.appointment.booked.dlq`, `payment.appointment.payment-unapplied.dlq` et `payment.appointment.cancelled.v2.dlq`. **L'alerte ne détecte pas** un message resté dans `payment.appointment.cancelled.v2.dlq` : le remboursement d'une annulation n'est alors jamais créé ; seul le contrôle de cette file le montre.


Le patient n'est prévenu par SMS qu'à l'aboutissement du remboursement.

## Jeu de données de recette (itération 14, D13)

Le jeu d'annuaire est créé **par l'API** de la Gateway (parcours réels : comptes Keycloak, profils, justificatifs, vérifications, établissements, invitations, actes, catalogue CMU), donc avec de vraies projections. Il est porté par les tests de la catégorie **`Seed`** de `Healthy.E2E` (`Healthy.E2E/tests/Healthy.E2E.Tests/Seed/`), qui sont **ignorés par défaut** : ni `dotnet test` ordinaire ni le job `e2e` de la CI ne créent de données.

Contenu (tout est fictif) : **6 établissements** sur 4 communes (Yopougon, Cocody, Marcory, Plateau), chacun avec un site (quartier du référentiel, position, point de repère, horaires) ; **12 praticiens** (`seed.pro01@recette.seneya.local` à `seed.pro12@recette.seneya.local`, numéros d'ordre `CI-SEED-P01` à `P12`, mot de passe `seed-pro-password-1`), dont le praticien 3 sur deux établissements et le **praticien 12 suspendu** ; un acte avec **acompte** (pédiatrie, cabinet de Niangon : 15 000 XOF dont 3 000 d'acompte) ; deux établissements **conventionnés** (1 et 4) par l'import du catalogue CMU de recette. Numéros de téléphone des établissements : `+2250700000201` à `+2250700000206` (plan de recette, série `+22507000002xx`).

Lancer contre une Gateway (pile Compose ou cluster de recette), Keycloak et Mailpit joignables depuis le poste :

```bash
E2E__SeedEnabled=true E2E__AuthMode=Keycloak E2E__GatewayBaseUrl=http://localhost:5160 \
E2E__KeycloakBaseUrl=http://localhost:8080 E2E__KeycloakTokenUrl=http://localhost:8080/realms/professionals/protocol/openid-connect/token \
E2E__MailpitBaseUrl=http://localhost:8025 \
  dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "Category=Seed"
```

Réglages facultatifs : `E2E__StaffAdminSecret` (secret du client `healthy-staff-admin`), `E2E__SeedProPassword`, `E2E__SeedVerifierUsername` et `E2E__SeedVerifierPassword` (compte `verifier`), `E2E__SeedAdminUsername` et `E2E__SeedAdminPassword` (compte `platform_admin`), `E2E__SeedCatalogPath` (catalogue CMU ; par défaut `docs/realisation/recette/donnees/catalogue-cmu-recette.json`, dont les identifiants d'établissements sont **remplacés** par ceux du jeu). Sur le cluster de recette, les hôtes sont ceux de `*.recette.seneya.local` (`E2E__GatewayBaseUrl=https://api.recette.seneya.local`, etc.) et les comptes de vérification et d'administration sont ceux du realm de recette.

**Sur le cluster de recette**, le realm ne contient pas `healthy-e2e`, client du flux par mot de passe dont le jeu a besoin : sans lui, le jeu s'arrête avant toute écriture. Procédure :

1. ajouter `healthy-e2e` au realm `professionals` par l'API d'administration de Keycloak (définition de `docker/keycloak/realm-professionals.json`) ;
2. lancer le jeu avec `E2E__KeycloakUsername`, `E2E__SeedAdminUsername` = `recette-admin`, `E2E__SeedVerifierUsername` = `recette-verifier`, leurs mots de passe (`E2E__KeycloakPassword`, `E2E__SeedAdminPassword`, `E2E__SeedVerifierPassword` = `HEALTHY_RECETTE_PASSWORD`), `E2E__StaffAdminSecret` et `E2E__PatientRedirectUri=https://patient.recette.seneya.local/callback` ; secrets lus dans le Secret `healthy-secrets`, jamais affichés ;
3. **supprimer le client, même en cas d'échec, puis vérifier son absence** : il permet de se connecter sans second facteur.

Préférer une seule classe à la fois, à cause de la limite de 5 codes SMS par heure et par numéro : `--filter "FullyQualifiedName~PaymentSeedTests"` charge tous les volets.

Limitation de débit : les routes anonymes de la Gateway répondent `429` au-delà de 100 requêtes par minute et par adresse ; les tests de lecture de l'annuaire attendent puis reprennent.

**Idempotence** : chaque étape lit l'état avant d'écrire (compte existant, profil, statut de vérification, établissement par son nom, site, appartenance, acte, catalogue en vigueur) ; relancer le jeu ne crée **aucun doublon**. Le premier test relit ensuite l'annuaire par la Gateway et vérifie les 11 praticiens publiés (une ligne chacun), les 6 établissements et les 2 conventionnés ; le second contrôle la recherche (« pediatre » à Yopougon, faute de frappe légère) et journalise les temps de CT-14-021 (`SEED-TIMING`). Durée : plusieurs minutes au premier passage (vérifications et projections asynchrones).

**Attentes** : la recherche et le catalogue sont des projections asynchrones ; les tests attendent l'**état final complet** (par exemple les deux pédiatres présents **et** le praticien suspendu absent), dans un délai borné de 90 s, et échouent avec un message qui nomme l'état attendu et le dernier état observé.

**État partiel et remise à zéro** : le jeu cherche d'abord chaque praticien **par l'API de Staff** (recherche d'administration par e-mail), puis seulement dans Keycloak ; il ne crée jamais de profil en double. Si Staff connaît le praticien mais que Keycloak a perdu son compte (conteneur ou volume recréé), ou si des doublons existent déjà, le jeu **s'arrête sans rien créer** : un compte Keycloak neuf ne serait pas rattaché au profil existant. Remise à zéro : arrêter la pile et supprimer **tous** les volumes ensemble (`docker compose down -v`, bases des services et Keycloak, jamais l'un sans l'autre), redémarrer la pile, puis relancer le jeu.

### Volet agenda du jeu de recette (itération 15, D11)

Le même jeu `Seed` reçoit, **par l'API**, un volet « agenda » (`RecetteSeeder.Agenda.cs`, données dans `RecetteDataSet`) ; il est idempotent (chaque plage, acte, compte et le blocage sont lus avant d'être écrits) et attend les projections d'Appointment (acte, appartenance, site : `400` ou `404` repris jusqu'à 90 s). Les plages sont créées par le **praticien** lui-même, avec l'en-tête `X-Establishment-Id`.

| Cas D11 | Donnée |
| --- | --- |
| Praticien sur **deux établissements**, plages **adjacentes** | praticien 3 (Fatou Traoré) : lundi 08:00-12:00 au cabinet de cardiologie Riviera (établissement 3), lundi 12:00-17:00 au cabinet de Niangon (établissement 1) |
| Actes de **30 et de 45 minutes** | praticien 1 (Aya Konaté, établissement 1) : « Consultation de pédiatrie » (30 min) et « Consultation de pédiatrie longue (45 min) » (45 min, 20 000 FCFA), tous deux sur la plage du mercredi 08:00-12:00 |
| Plage d'un autre praticien, réservable en ligne | praticien 7 (Awa Coulibaly, établissement 2) : jeudi 09:00-13:00 |
| Plage **non réservable en ligne** | praticien 2 (Yao Kouadio, établissement 2) : mardi 08:00-12:00, `onlineBooking = false` (visible dans l'agenda, aucun créneau public) |
| Praticien **sans plage** | praticien 6 (Serge Kacou) |
| **Blocage** | praticien 1 : premier mercredi au moins 14 jours après l'exécution, 10:00-11:00 (`Africa/Abidjan`, UTC+0), motif « Jeu de recette : blocage (fictif) » (retrouvé par ce motif dans les 42 jours à venir) |

Les heures sont en `Africa/Abidjan` (UTC+0, sans changement d'heure). Les jours sont **hebdomadaires sans date de validité** : le jeu reste valable d'une exécution à l'autre ; seul le blocage est daté (un nouveau blocage n'est créé que si celui du jeu est passé).

**Comptes non praticiens** (cabinet de pédiatrie Niangon, établissement 1 ; mot de passe `seed-pro-password-1`, réglable par `E2E__SeedProPassword`) : compte Keycloak du realm `professionals` créé par le client `healthy-staff-admin`, appartenance par invitation (lue dans Mailpit puis acceptée par le compte), sans profil de praticien.

| Rôle | Compte | Droits sur l'agenda (D7, POL-153, POL-154) |
| --- | --- | --- |
| `secretary` | `seed.secretary@recette.seneya.local` | lit et gère les plages et blocages de tous les praticiens de l'établissement |
| `reception` | `seed.reception@recette.seneya.local` | lit tous les agendas, **ne gère pas** (`403` sur les écritures) |
| `establishment_admin` | `seed.estadmin@recette.seneya.local` | lit et gère tous les praticiens de l'établissement |
| `replacement` | `seed.replacement@recette.seneya.local` | son propre agenda seulement (pas de période de remplacement avant la phase 2) |

Les praticiens 1 à 12 (`seed.pro01@…` à `seed.pro12@…`) se connectent avec le même mot de passe ; le praticien 1 est aussi administrateur de l'établissement 1.

**Lancer** : même commande que ci-dessus (`--filter "Category=Seed"`). Les classes `RecetteSeedTests` (annuaire) et `AgendaSeedTests` (créneaux publics de chaque cas, durées de 30 et 45 minutes, blocage, prochaines disponibilités et tri dans l'annuaire, filtre « disponible avant », droits des comptes) exécutent chacune le jeu complet avant de le contrôler. Pour le seul volet agenda : `--filter "FullyQualifiedName~AgendaSeedTests"`. Les cas de cohérence du jeu (`AgendaDataSetTests`) n'exigent aucune pile.

**Parcours E2E CT-15-017** : `AgendaJourneyE2ETests` n'est **pas** de catégorie `Seed` : il s'exécute dans le job `e2e` de la CI (`--filter "Category!=Seed"`) et sur la pile locale (`dotnet test Healthy.E2E/Healthy.E2E.slnx --filter "FullyQualifiedName~AgendaJourneyE2ETests"`, mode Keycloak). Il publie son propre praticien (aucune dépendance du jeu `Seed`) ; la propagation de `appointment.slots-changed` vers Directory est attendue par sondage borné (90 s, `SeedWait`), jamais par une pause fixe.

**Rattrapage et recalcul** : si un jeu rejoué n'apparaît pas dans l'annuaire, vérifier les consommateurs d'Appointment (`appointment.directory.site-changed`, `appointment.staff.*`) puis rejouer `dotnet Healthy.Directory.Api.dll publish-sites`.

### Volet réservation du jeu de recette (itération 16, D18)

Le même jeu `Seed` reçoit, **par l'API**, un volet « réservation » (`RecetteSeeder.Booking.cs`, données dans `BookingDataSet`), contrôlé par `BookingSeedTests`. Il est idempotent : chaque donnée est lue avant d'être écrite, et le nombre de rendez-vous futurs est complété à trois quand l'un d'eux est passé ou a été annulé.

| Cas D18 | Donnée |
| --- | --- |
| Patiente **P1**, avec une **personne à charge** | `+2250700000001` (Aya Kouassi) ; enfant : Emma Kouassi |
| Patient **P2**, non responsable de l'enfant | `+2250700000002` (Moussa Ouedraogo) |
| **Trois rendez-vous futurs** de P1 | praticien 1 (`seed.pro01`, établissement 1), « Consultation de pédiatrie », un par mercredi |
| **Un rendez-vous passé** de P1 | praticien 9 (`seed.pro09`, établissement 5), « Contrôle rapide (jeu de recette) » (5 min) |
| **Liste d'attente** | P2 inscrit sur le praticien 1 |
| Établissement **sans paiement sur place** | établissement 4 (Deux Plateaux), `onSitePaymentAllowed = false` ; praticien 4, plage du vendredi 08:00-12:00 |
| Fiche **non publiée** | `seed.pro13` (Akissi Nguessan, vérifiée), établissement « Cabinet non publié (jeu de recette) » resté en **brouillon**, plage du mardi 14:00-17:00 |

Les patients se connectent par **code SMS** (`GET /realms/patients/sms-simulator/messages?phone=…`) ; une exécution envoie un code à chacun, et un numéro est limité à **50 codes par heure** sur la pile Compose, et à **5** sur le cluster de recette (connexions manuelles comprises).

**Rendez-vous passé** : sans écriture en base ni horloge simulée, le jeu met à zéro le délai minimal de l'établissement 5, crée une plage temporaire du jour, réserve le premier créneau, supprime la plage, rétablit le délai, puis attend l'heure de début (quelques minutes au premier passage). Si l'exécution est interrompue brutalement entre ces étapes, rétablir le délai minimal (2 heures) de l'établissement 5 et supprimer les plages du praticien 9.

**Lancer** : même commande que ci-dessus (`--filter "Category=Seed"`) ; pour ce seul volet : `--filter "FullyQualifiedName~BookingSeedTests"`.

**Parcours E2E CT-16-027** : `BookingJourneyE2ETests` n'est pas de catégorie `Seed` (job `e2e` de la CI) ; il publie son propre praticien et ses propres patients.

### Volet paiement du jeu de recette (itération 17, D19)

Même commande `Category=Seed`, pile avec le paiement en ligne activé (`RecetteSeeder.Payment.cs`, données dans `PaymentDataSet`), contrôlé par `PaymentSeedTests` ; idempotent, par l'API seule. Il ajoute l'acte « Consultation avec acompte (jeu de recette) » (`seed.pro05`, 15 000 FCFA, acompte 5 000), 30 % d'acompte sur l'établissement 2, le compte `seed.billing@recette.seneya.local` et trois paiements de P1 : réussi (personne à charge), remboursé, en attente (« ancien » 30 minutes après le premier chargement). **Numéros payeurs fictifs** : `+22507000010NN`, `NN` = `00` succès, `01` refus, `02` sans réponse, `03` succès tardif, `04` remboursement refusé, `05` notification perdue. **Second facteur** : si un compte auquel le jeu se connecte à chaque passage a un TOTP, le jeu s'arrête avant toute écriture en nommant le compte et la manière de retirer l'identifiant.

## Comptes patients : SMS simulés et files de rejeu (itération 13)

### Lire les SMS simulés dans Mailpit

Notification est le seul émetteur de SMS (`ISmsSender`). Tant qu'aucun agrégateur n'est branché (**pas d'adaptateur HTTP à l'itération 13**, point ouvert 3), `Sms:Provider` vaut `Mailpit` (défaut ; variable de pile `HEALTHY_SMS_PROVIDER`) : chaque SMS est déposé dans **Mailpit** par SMTP (`Email:Smtp`), **aucun SMS réel** n'est envoyé. Le message est adressé à `<numéro E.164 sans « + »>@sms.seneya.local` (le `+ 225 07 00 00 00 01` devient `2250700000001@sms.seneya.local`), objet `SMS`, texte brut de 160 caractères ASCII au plus. **Production : `Mailpit` comme `Simulator` (mémoire, tests) sont refusés au démarrage** (`InvalidOperationException`, comme le simulateur de stockage ou d'administration Keycloak) ; tant qu'aucun adaptateur d'agrégateur n'existe, Notification ne démarre donc pas en Production avec les SMS (la recette k3s et le développement ne sont pas concernés).

```bash
# SMS d'un numéro (recherche Mailpit par destinataire)
curl -s "http://localhost:8025/api/v1/search?query=to:2250700000001@sms.seneya.local"
# texte d'un message : GET /api/v1/message/<ID> (champ Text)
```

Ne pas confondre avec le **code de connexion** (OTP), lu par le simulateur de Keycloak (`GET /realms/patients/sms-simulator/messages?phone=…`, voir « Lire un code SMS avec le simulateur ») : seuls les SMS de Notification (changement de numéro, suppression demandée, suppression effective) arrivent dans Mailpit. Aucun SMS de bienvenue. Le journal `sms_log` (table `SmsLogs` de `HealthyNotification`) ne garde ni le texte ni le numéro en clair (numéro masqué `+***89`, gabarit, statut `sent`, date) ; les journaux applicatifs masquent le numéro de la même façon.

```bash
docker exec -e PGPASSWORD=healthy_migrator_dev healthy-postgres \
  psql -h 127.0.0.1 -U healthy_migrator -d HealthyNotification \
  -c 'SELECT "SentAt", "Template", "Recipient", "MaskedPhone", "Status" FROM "SmsLogs" ORDER BY "SentAt" DESC LIMIT 20;'
```

### Files de rejeu (DLQ) des événements `patient.*`

Un message en échec est repris (3 paliers), puis copié dans `<file>.dlq` ; le rejeu suit [Rejouer un message de la DLQ](#rejouer-un-message-de-la-dlq) (corps, routing key et `MessageId` d'origine). Tous les rejeux ci-dessous sont **sans effet de bord** en double (effet idempotent).

| Service | Files (suffixe `.dlq` pour la file morte) | Effet d'un rejeu |
| --- | --- | --- |
| Patient (synchronisation Keycloak, D6, D10) | `patient.identity-sync.registered`, `patient.identity-sync.phone-changed`, `patient.identity-sync.deletion-requested`, `patient.identity-sync.account-deleted` | attribut `patient_id`, nom d'utilisateur et téléphone, fermeture des sessions, suppression du compte Keycloak ; cause fréquente : Keycloak indisponible ou `HEALTHY_KC_PATIENT_ADMIN_SECRET` erroné |
| Compliance | `compliance.patient.admin-action-recorded` (journal d'audit) ; `compliance.patient.dependent-added`, `compliance.patient.dependent-guardian-added`, `compliance.patient.dependent-updated`, `compliance.patient.dependent-removed` (projection `guardianships`, insensible à l'ordre) | ligne de `admin_audit_log` ; projection des délégations |
| Notification (SMS, D8) | `notification.patient.registered` (projection `PatientContacts`), `notification.patient.phone-changed` (SMS à l'ancien et au nouveau numéro), `notification.patient.deletion-requested`, `notification.patient.account-deleted` (SMS puis purge du contact : pierre tombale, numéro effacé) | un SMS par événement et destinataire (`SmsLogs` empêche le doublon) ; un `deletion-requested` ou `account-deleted` arrivé avant `registered` échoue (contact absent) puis se rejoue une fois la projection faite |

Un SMS de changement de numéro en échec sur le nouveau numéro, par exemple, se rejoue sans renvoyer le SMS déjà parti vers l'ancien numéro.

## Cluster de recette k3s et déploiement continu (itération 13, D13 à D15)

Environnement de recette : **cluster k3s à un nœud, local** (sous WSL du poste de recette), manifestes Kustomize dans `deploy/k8s/` (`base/` un dossier par composant, `overlays/recette/`), déploiement continu par **Flux CD** (modèle par tirage, aucun accès entrant). Il tourne en `ASPNETCORE_ENVIRONMENT=Staging` et **jamais en `Production`** : Mailpit, le simulateur de stockage et le simulateur d'administration Keycloak y seraient refusés (le job `k8s` de la CI le vérifie). Hôtes (HTTPS, Ingress Traefik de k3s, secret TLS `recette-tls`) : `api`, `auth`, `backoffice`, `patient`, `pro`, `mail`, `s3`, tous sous `recette.seneya.local`. Espace de noms : `healthy`.

### Installer le cluster (sudo requis, une fois)

Le poste de recette n'a pas `sudo` sans mot de passe pour l'agent : ces commandes sont à lancer **par l'utilisateur** dans une session WSL (Ubuntu). **Réalisé le 14/12/2026** : k3s v1.37.3+k3s1 (service systemd, `--write-kubeconfig-mode 644`, binaire `/usr/local/bin/k3s` de sha256 `08ff1663d3e1aa392785c3d8928a33b296ccb6753037e00b490ce35a9810ec3c`) ; une seule règle sudoers a été ajoutée, pour l'import des images : `sudo -n /usr/local/bin/k3s ctr images import -`.

```bash
# 0. Libérer les ressources : arrêter la pile Compose (les volumes sont conservés), puis vérifier la mémoire (>= 6 Go pour WSL, voir %UserProfile%\.wslconfig)
docker compose -p hs-it -f ~/hs-it/docker-compose.yml -f ~/hs-it/docker-compose.full.yml stop
# 1. Outils (binaires à somme vérifiée, dans ~/.local/bin, sans sudo)
bash deploy/scripts/install-tools.sh            # kubectl, kustomize, kubeconform, flux ; ajouter ~/.local/bin au PATH
# 2. k3s, version épinglée (Traefik et local-path fournis ; installation systemd ou, sans systemd, `k3s server &`)
curl -sfL https://get.k3s.io | sudo INSTALL_K3S_VERSION='v1.37.3+k3s1' INSTALL_K3S_EXEC='server --write-kubeconfig-mode 644' sh -
mkdir -p ~/.kube && cp /etc/rancher/k3s/k3s.yaml ~/.kube/config
kubectl get nodes      # Ready
```

Si WSL n'a pas systemd (`ps -p 1 -o comm=` différent de `systemd`) : ajouter `[boot]` / `systemd=true` dans `/etc/wsl.conf` puis `wsl --shutdown` depuis Windows, ou lancer `sudo k3s server &`. Le script officiel doit être relu avant exécution ; pour un binaire à somme vérifiée, télécharger `k3s` et `sha256sum-amd64.txt` de la version voulue (`github.com/k3s-io/k3s/releases`), vérifier la somme, installer dans `/usr/local/bin`.

### Premier déploiement (images locales, non versionné)

Les images de la branche ne sont pas encore sur GHCR avant la première fusion sur `develop`. Construire depuis une copie du dépôt **hors de `/mnt/c`** (`rsync -a --exclude bin --exclude obj --exclude node_modules --exclude .git --exclude /Healthy.Web/dist --exclude /Healthy.Web/coverage /mnt/c/<dépôt>/ ~/hs-k3s/` ; `Healthy.DesignSystem/dist` doit être copié) ; `K3S_IMPORT="sudo -n /usr/local/bin/k3s ctr images import -"` avant `deploy-local-images.sh`. Le procédé suivant construit les images, les importe dans containerd (`sudo k3s ctr images import`) et applique **une copie temporaire** de l'overlay où les digests sont remplacés (`kustomize edit set image`) : les digests versionnés (substituts `sha256:000…`) ne sont jamais modifiés.

```bash
bash deploy/scripts/create-secrets-recette.sh --init     # génère deploy/secrets.recette.env (non versionné, .gitignore) ; modèle : deploy/secrets.recette.env.example
bash deploy/scripts/create-secrets-recette.sh            # Secrets Kubernetes (espace healthy)
bash deploy/scripts/create-tls-recette.sh                # autorité de recette auto-signée et certificat à 7 hôtes -> deploy/tls/ (non versionné)
bash deploy/scripts/deploy-local-images.sh --build --restart  # construit, importe, applique, puis relance les Deployments (voir ci-dessous)
kubectl -n healthy get pods -w
kubectl -n healthy logs job/migrations -c migrate        # Job de migrations : terminé avant les services (initContainers d'attente)
SMOKE_RESOLVE_IP=127.0.0.1 SMOKE_CACERT=deploy/tls/ca.crt bash deploy/scripts/smoke-recette.sh recette.seneya.local
```

Relever la **durée** du déploiement (du `apply` au smoke test vert) dans la note de l'itération. Restauration (CT-13-026, partie 2) : `kubectl -n healthy delete pod -l app.kubernetes.io/name=patient-api`, puis `kubectl -n healthy get pods -w` et le smoke test.

### Dépannage constaté au premier déploiement (14/12/2026)

- **Job de migrations en `Init:Error`, `Couldn't set port`** : les variables de liaison de services de Kubernetes (`POSTGRES_PORT=tcp://…`) écrasent la configuration des images ; `enableServiceLinks: false` est posé sur tous les pods par l'overlay de recette.
- **RabbitMQ en `CrashLoopBackOff`, `.erlang.cookie must be accessible by owner only`** : pas de `fsGroup` sur ce StatefulSet ; si le volume contient déjà un cookie fautif : `kubectl -n healthy delete sts rabbitmq && kubectl -n healthy delete pvc data-rabbitmq-0`, puis réappliquer.
- Un Job est immuable : avant de réappliquer après un changement d'image ou de manifeste, `kubectl -n healthy delete job migrations`.
- **Redéploiement : les pods ne sont pas recréés.** `deploy-local-images.sh` garde le tag `local` : `kubectl apply` ne voit aucun changement de manifeste et les pods continuent d'exécuter l'ancienne image, même réimportée dans containerd. Après chaque reconstruction, relancer les Deployments applicatifs et Keycloak, puis attendre les déploiements : l'option `--restart` du script le fait (`kubectl -n healthy rollout restart deployment/<composant>` puis `kubectl -n healthy rollout status deployment/<composant> --timeout=300s`, pour chaque Deployment importé : les services `*-api`, `gateway`, les trois applications web, `keycloak`, `minio`). À la main : `kubectl -n healthy rollout restart deployment` (tous les Deployments de l'espace, y compris Mailpit et Redis, sans effet fâcheux), puis `kubectl -n healthy rollout status deployment/<nom>`. Le Job `migrations` n'est pas un Deployment : le supprimer avant de réappliquer (`kubectl -n healthy delete job migrations`).
- **Job de migrations : `Error: libgssapi_krb5.so.2: cannot open shared object file`, une fois par service, sans effet.** la pile réseau de .NET (utilisée par Npgsql pour l'authentification GSSAPI/Kerberos, optionnelle) cherche la bibliothèque `libgssapi_krb5.so.2` ; l'image `docker/migrations/Dockerfile` (base `mcr.microsoft.com/dotnet/aspnet:10.0` épinglée par digest) ne la contient pas. PostgreSQL de la pile s'authentifie par mot de passe (SCRAM) : le message est inoffensif, les migrations s'appliquent (le Job se termine en succès). Décision : **ne pas installer le paquet** (`libgssapi-krb5-2`), qui ajouterait à une image minimale épinglée par digest une bibliothèque Kerberos jamais utilisée (surface d'attaque, scan Trivy) et une version de paquet impossible à épingler de façon stable.
- **Nœud `Ready`, mais aucun pod ne démarre après un arrêt par `k3s-killall.sh`** (constaté le 30/12/2026) : les états affichés datent de l'arrêt, `kubectl exec` répond `pod does not exist` et le journal répète `Failed to create existing container … task … not found` et `Skipping pod synchronization`. Des groupes de processus (cgroups) vides sont restés, et le nœud les réexamine en boucle. Correction, sans effet sur les données :

  ```bash
  sudo systemctl stop k3s
  sudo systemctl stop kubepods.slice
  sudo find /sys/fs/cgroup/kubepods.slice -depth -type d -exec rmdir {} \; 2>/dev/null   # dossiers vides seulement
  find /sys/fs/cgroup/kubepods.slice -name 'cri-containerd-*' -type d 2>/dev/null | wc -l   # attendu : 0
  sudo systemctl start k3s
  ```
- **Remise à neuf des données du cluster** (jouée le 30/12/2026, **destructive** : sauvegarder d'abord). Ramener à zéro les Deployments et le StatefulSet `postgres`, supprimer le Job `migrations`, puis `data-postgres-0`, `keycloak-data` et `minio-data` **ensemble**, et réappliquer (`deploy-local-images.sh`) : `init.sh` recrée les bases et les rôles, Keycloak réimporte ses realms. Un volume qui reste `Terminating` est retenu par d'anciens pods en échec (`kubectl describe pvc`, « Used By ») : supprimer ces pods `Failed`, jamais les finaliseurs.
- **Redéploiement : `relation … does not exist` pendant quelques secondes** au démarrage d'un service : le témoin `healthy_migrations_done` de la passe précédente est encore là quand les nouveaux pods démarrent, avant que le Job `migrations` ne le retire. Les tâches de fond reprennent d'elles-mêmes une fois les migrations terminées.
- Durées constatées : environ 3 min de l'`apply` à tous les pods prêts (images déjà importées), migrations 29 s, pod `patient-api` recréé en 15 s.

### Accès depuis Windows

1. Fichier `C:\Windows\System32\drivers\etc\hosts` (administrateur) : `<adresse> api.recette.seneya.local auth.recette.seneya.local backoffice.recette.seneya.local patient.recette.seneya.local pro.recette.seneya.local mail.recette.seneya.local s3.recette.seneya.local`, où `<adresse>` est l'adresse de l'Ingress relevée dans WSL par `kubectl -n kube-system get svc traefik -o jsonpath='{.status.loadBalancer.ingress[0].ip}'` (adresse de WSL, qui change à chaque redémarrage de WSL : mettre la ligne à jour) ; **`127.0.0.1` ne convient pas depuis Windows**, WSL ne relayant pas les ports 80 et 443 de l'Ingress (il convient en revanche dans WSL, par exemple pour `SMOKE_RESOLVE_IP`) ; sur une machine distante, l'adresse du nœud. Puis `ipconfig /flushdns`.
2. Importer `deploy/tls/ca.crt` comme **autorité racine de confiance** (PowerShell sans droits d'administrateur : `Import-Certificate -FilePath deploy\tls\ca.crt -CertStoreLocation Cert:\CurrentUser\Root`, ou `certmgr.msc`, Autorités de certification racines de confiance), puis rouvrir le navigateur ; par le double-clic sur le fichier, choisir le magasin à la main : le choix automatique la range dans les autorités intermédiaires et l'alerte demeure.
3. Adresses : `https://patient.recette.seneya.local`, `https://pro.recette.seneya.local`, `https://backoffice.recette.seneya.local`, `https://mail.recette.seneya.local` (Mailpit : e-mails et SMS simulés), `https://api.recette.seneya.local/health`.

**Émetteur Keycloak** : `KC_HOSTNAME=https://auth.recette.seneya.local` (navigateur) ; les pods lisent les métadonnées OIDC sur `http://keycloak:8080/realms/<realm>` et acceptent l'émetteur publié par ces métadonnées, comme la pile Compose (D24) : aucune réécriture CoreDNS ni `hostAliases`. `trusted-proxies` de l'authenticator OTP : `SMS_TRUSTED_PROXIES=10.42.0.0/16` (réseau des pods k3s, où tourne Traefik) ; plafond par adresse relevé à 200 par heure en recette (un seul poste).

### Flux CD (actions vers GitHub : à faire par l'utilisateur)

Aucun jeton n'est créé par le dépôt. Pas à pas, après la fusion de la PR de l'itération sur `develop` (les images `ghcr.io/shaykh/healthy-*` sont alors publiées par `images.yml`) :

0. **Constater la publication de toutes les images (CT-14-023)** : sur GitHub, onglet Actions, run `images` de `develop` : les 17 jobs `scan` et `publish` sont verts, **Keycloak 26.8.4 compris** (le scan Trivy ne signale plus aucune vulnérabilité `CRITICAL` ou `HIGH` corrigeable) ; sans cela, Flux ne trouverait pas l'image `healthy-keycloak` et le déploiement resterait bloqué. Un run rouge : ne pas amorcer Flux, relever le job en échec.
1. Créer la branche `deploy/recette` depuis `develop` et la pousser : `git switch -c deploy/recette develop && git push -u origin deploy/recette` ; protéger `develop` et `main` (règles de branche) : seule `deploy/recette` reçoit les mises à jour automatiques de digests.
2. Créer deux jetons : **lecture seule** du dépôt (contenu) et **écriture limitée** (contenu, dépôt de l'organisation) pour `ImageUpdateAutomation` ; un jeton GHCR `read:packages` pour tirer les images si le paquet est privé.
3. Installer Flux (pas de `flux bootstrap`, qui écrirait dans le dépôt) : `flux install` (ou `flux install --components=source-controller,kustomize-controller,image-reflector-controller,image-automation-controller`), puis :
   ```bash
   kubectl -n flux-system create secret generic healthy-git-read  --from-literal=username=git --from-literal=password=<jeton lecture>
   kubectl -n flux-system create secret generic healthy-git-write --from-literal=username=git --from-literal=password=<jeton écriture>
   GHCR_USER=<compte> GHCR_TOKEN=<jeton> bash deploy/scripts/create-secrets-recette.sh      # crée aussi ghcr-pull (healthy et flux-system)
   kubectl apply -k deploy/k8s/flux
   ```
4. Vérifier : `flux get sources git`, `flux get kustomizations`, `flux get images all` ; `kubectl -n healthy get pods` ; premier déploiement : le Job `migrations` passe à `Complete` (`kubectl -n healthy get job migrations`, `kubectl -n healthy logs job/migrations -c migrate`) avant le démarrage des services.
5. **Preuve du déploiement continu (CT-13-026, partie 1 ; CT-14-024 du cahier de l'itération 14)** : fusionner une PR de test sur `develop` ; `images.yml` publie ; `flux get images all` montre les nouveaux digests, un commit de Flux apparaît sur `deploy/recette` (`git log origin/deploy/recette`, jamais sur `develop`), Flux applique (`flux get kustomizations`), le Job de migrations est `Complete`, `SMOKE_RESOLVE_IP=127.0.0.1 SMOKE_CACERT=deploy/tls/ca.crt bash deploy/scripts/smoke-recette.sh recette.seneya.local` est vert ; consigner la durée totale (du merge au smoke test vert). Reporter le constat dans la note et le cahier de l'itération 13 (CT-13-026 partie 1), puis déclarer l'itération 13 close dans `planning/README.md`.
6. Les **manifestes** (pas seulement les digests) sont lus sur `deploy/recette` : après une évolution de `deploy/` sur `develop`, fusionner `develop` dans `deploy/recette` (`git switch deploy/recette && git merge develop && git push`).

Exploitation : `flux suspend kustomization healthy-recette` (gel), `flux reconcile kustomization healthy-recette --with-source` (forcer), `flux resume …`. Rotation d'un secret : modifier `deploy/secrets.recette.env`, relancer `create-secrets-recette.sh`, `kubectl -n healthy rollout restart deployment/<composant>`.

### Installer le déploiement continu (reporté à l'itération 17) : étapes de l'utilisateur

Constat du 28/12/2026 : CRD Flux absentes du k3s local et branche `deploy/recette` absente d'`origin`. Aucune de ces étapes n'a été jouée par l'agent. Depuis la racine du dépôt, sous WSL, après la fusion de la PR sur `develop`.

1. Run `images` de `develop` : les **17** composants verts en `scan` et `publish`, dont `payment-api`.
2. Cluster déjà déployé à la main : suivre d'abord « Paiement en ligne : base et rôle sur un volume ou un cluster déjà initialisé » (étapes 1 et 2). Sans cluster ou sur un volume neuf, rien à faire.
3. `kubectl get nodes` (`Ready`) ; `bash deploy/scripts/install-tools.sh` (dont `flux`) ; `flux check --pre`.
4. Créer et pousser la branche : `git fetch origin && git switch -c deploy/recette origin/develop && git push -u origin deploy/recette`. Protéger `develop` et `main` par des règles de branche.
5. Créer sur GitHub les jetons : lecture seule (contenu), écriture limitée au contenu de ce dépôt, et `read:packages` si les paquets GHCR sont privés.
6. `flux install --components=source-controller,kustomize-controller,image-reflector-controller,image-automation-controller`
7. Secrets du cluster (les jetons ne sont écrits dans aucun fichier versionné) :
   ```bash
   kubectl -n flux-system create secret generic healthy-git-read  --from-literal=username=git --from-literal=password=<jeton lecture>
   kubectl -n flux-system create secret generic healthy-git-write --from-literal=username=git --from-literal=password=<jeton écriture>
   GHCR_USER=<compte> GHCR_TOKEN=<jeton> bash deploy/scripts/create-secrets-recette.sh
   ```
   Si l'autorité et le certificat de recette n'existent pas encore : `bash deploy/scripts/create-tls-recette.sh`.
8. `kubectl apply -k deploy/k8s/flux`
9. Vérifier : `flux get sources git`, `flux get images all` (17 politiques), `flux get kustomizations`, `kubectl -n healthy get job migrations`, `kubectl -n healthy get pods`.
10. Jouer les rattrapages de paiement (voir « Paiement en ligne »), puis `SMOKE_RESOLVE_IP=127.0.0.1 SMOKE_CACERT=deploy/tls/ca.crt bash deploy/scripts/smoke-recette.sh recette.seneya.local`.

Si le Job `migrations` ou les pods manquent de mémoire avec un service de plus, relever la consommation (`kubectl top pods -n healthy`) avant toute modification des limites.

### Arrêter et redémarrer

```bash
sudo systemctl stop k3s            # ou /usr/local/bin/k3s-killall.sh pour tuer aussi les conteneurs ; k3s-uninstall.sh désinstalle
docker compose -p hs-it -f ~/hs-it/docker-compose.yml -f ~/hs-it/docker-compose.full.yml start    # redémarrer la pile Compose
```

Les ports 80 et 443 de WSL sont pris par Traefik tant que k3s tourne : ne pas lancer la pile Compose en même temps (ressources et ports).

### Suppression de compte patient : tâche de fond et plafonds d'OTP

- **Tâche de suppression** (D10) : `AccountDeletionHostedService` (Patient), exécution horaire, `FOR UPDATE SKIP LOCKED` : une seule instance traite un patient. Journal : `Account deletion run failed; it will be retried at the next period.` en cas d'échec (reprise à la période suivante, aucune action). Une demande se lit dans `DeletionRequests` (base `HealthyPatient`) ; un compte échu non traité après plus d'une heure : vérifier les journaux de `patient-api`, la disponibilité de Keycloak (suppression du compte) et la file `patient.identity-sync.account-deleted`, puis rejouer depuis la DLQ (section ci-dessus).
- **Plafonds d'OTP** : voir « Plafonds d'envoi de SMS et client `healthy-patient-admin` » (5 par heure et par numéro, 20 par adresse IP, 1000 au total) ; en recette, 200 par adresse.

## Santé et délais d'attente de la Gateway

- **Santé :** l'endpoint `/health` de la Gateway agrège la santé des backends ; si l'un d'eux est indisponible, la Gateway répond **503**. `/health/live` ne dépend d'aucun backend. Voir la [topologie du README](../README.md#découverte-de-services-et-topologie).
- **Délais d'attente :** pour qu'un backend lent ou bloqué ne retienne pas les connexions, chaque cluster a un délai d'activité et un délai de connexion. Voir le [README de la Gateway](../Healthy.Gateway/README.md#timeouts-gateway--backends), `ReverseProxy:Clusters:<id>:HttpRequest:ActivityTimeout` et `CircuitBreaker:ConnectTimeoutSeconds`.

---

## Idempotence des écritures et couverture du contrat (itération 09)

### Idempotence : clés `Idempotency-Key`

- **Réglages** (section `Idempotency`) : `ReservationTtlSeconds` (60 par défaut : durée pendant laquelle une requête en cours détient la clé ; si le processus s'arrête avant la fin, la clé redevient libre à l'expiration) et `ResponseRetentionHours` (24 : durée de conservation de la réponse rejouable).
- **Magasin** : avec `Redis:ConnectionString`, les clés sont dans Redis sous `idem:<sub>:<établissement ou none>:<méthode>:<SHA-256 du chemin et de la requête>:<clé>` (le chemin et la requête ne sont pas en clair : ils peuvent porter un jeton d'invitation ou une adresse e-mail, REV-12-001) (l'établissement est celui de `X-Establishment-Id`, `none` sans établissement actif ; réservation atomique `SET NX PX`), partagées entre les instances du service. Sans Redis, magasin en mémoire : il ne protège qu'une instance unique, ce qui suffit en développement mais pas avec plusieurs réplicas.
- **Lire une clé** : `docker exec healthy-redis redis-cli --scan --pattern 'idem:*'` puis `GET <clé>` (JSON : `s` état `r` réservée ou `c` terminée, `f` empreinte du corps, `r` réponse). Supprimer une clé (`DEL`) autorise le client à rejouer l'opération ; ne le faire que si l'effet de la première requête est connu.
- **Symptômes** : `409 idempotency.in_progress` répété au-delà de `ReservationTtlSeconds` : le service qui détenait la clé a probablement planté, la clé expire seule. `422 idempotency.key_reused` : le client a réutilisé une clé pour un autre corps (bogue client). Redis indisponible : l'écriture échoue en 5xx et la clé n'est pas conservée.
- **Actions annotées `[Idempotent]`** (itération 12) : `createEstablishment`, `addSite` (Directory), `inviteMember`, `acceptInvitation`, `createAct` (Staff), `uploadVerificationDocument` (Compliance).
- **Changer le format de clé** : un changement du format (comme le hachage du chemin, REV-12-001) rend inopérantes les clés existantes pendant `ResponseRetentionHours` (24 h) : un client qui rejoue une requête avec sa clé verrait l'opération exécutée une seconde fois. Le déployer hors des heures d'activité, ou vider les clés `idem:*` seulement après s'être assuré qu'aucune requête n'est en cours de rejeu.

### Couverture du contrat : `ContractCoverageTests` rouge

- **Message `Exposed route '<MÉTHODE> <gabarit>' is neither in docs/api-reference/openapi.yaml … nor in legacy-endpoints.txt`** : une route a été ajoutée sans être au contrat. Décrire d'abord l'opération dans `docs/api-reference/openapi.yaml` (`operationId`, `x-service`, `x-policy`, `x-abac`), jamais ajouter la route à `legacy-endpoints.txt`.
- **Message `legacy-endpoints.txt lists '…' which is no longer exposed`** : la route a été supprimée ou renommée ; retirer la ligne (la liste ne fait que décroître). La liste doit rester triée en ordre ordinal, sans doublon.
- **Message `legacy-endpoints.txt has N lines, above its ceiling of M`** : une ligne a été ajoutée à la liste figée. C'est interdit : la liste ne fait que décroître. Décrire la route au contrat (`openapi.yaml`) puis retirer la ligne. Le plafond (`LegacyEndpointCeiling`, constante de `ContractCoverageTests` du service) ne se relève **jamais** ; on le baisse quand une ligne est retirée.
- **Route `/api/v2/…`** : une version littérale autre que `v1` n'est pas confondue avec le contrat `v1` ; l'opération doit figurer au contrat avec son chemin `/api/v2/…`.
- **Hôte du test** : `ContractCoverageTests` démarre l'hôte réel (`WebApplicationFactory<Program>`, sans service d'arrière-plan) ; une route ajoutée dans `Program.cs` (API minimale, `MapGroup`) est donc vue comme les contrôleurs.
- Fichiers : `Healthy.<Service>/tests/Healthy.<Service>.Api.Tests/Contract/legacy-endpoints.txt` (`Healthy.Gateway.Tests` pour la Gateway). Un fichier est recopié dans le dossier de sortie du projet de tests ; relancer `dotnet test` après modification.
