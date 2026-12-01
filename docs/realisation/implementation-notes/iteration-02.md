# Iteration 02 - Notes de realisation

Idempotence des consommateurs : un événement livré plusieurs fois ne produit qu'un seul effet métier dans Billing, MedicalRecords et Notification, et un échec métier n'est jamais acquitté silencieusement. Plan : [planning/iteration-02-idempotence-consommateurs.md](../../../planning/iteration-02-idempotence-consommateurs.md).

## Decisions initiales

**Référence de base** : `3847e10` (`docs(iteration-02): finalize consumer idempotence plan`, sur la branche `iteration/02_idempotence_consumers`, créée depuis `develop` après la clôture de l'itération 01, PR #3 et #4 fusionnées). Elle délimite le diff à relire.

Décisions du plan (voir « Choix de cadrage » du plan ; D4, D5 et D6 validées avant démarrage, **D7 révisée, D8 et D9 à valider au point d'arrêt 1**) :

| ID | Décision | Justification |
| --- | --- | --- |
| D1 | Clé d'idempotence métier = `EventId` de l'`IntegrationEvent` (stable : sérialisé dans le payload de l'outbox), ou clé naturelle quand elle existe (`AppointmentId` pour Billing, `PatientId` + type `Registration` pour MedicalRecords) | Résiste même à un claim perdu (purge, TTL) |
| D2 | `IProcessedMessageStore` devient asynchrone (`TryClaimAsync`, `MarkProcessedAsync`, `RemoveClaimAsync`) | Supprime les appels BDD synchrones dans le consommateur (7.2) |
| D3 | Détection de doublon par `PostgresException { SqlState: "23505" }` | Remplace la recherche de texte fragile (7.3) |
| D4 | `TryClaimAsync` en `INSERT … ON CONFLICT ("MessageId") DO UPDATE … WHERE "ExpiresAtUtc" < now()` ; purge horaire ; deux durées : claim « en cours » 5 min (`ProcessedMessages:ClaimTtlMinutes`), message « traité » 7 jours (`ProcessedMessages:ProcessedTtlDays`) | Un claim abandonné redevient vite réclamable ; l'historique reste borné (7.4). **Précisée par REV-02-001** : `TryClaimAsync` renvoie `Claimed` / `InProgress` / `AlreadyProcessed` (`ProcessedAtUtc` nulle = « en cours ») ; un claim « en cours » non expiré n'est jamais acquitté sans traitement, il repasse par la file de retry du premier palier sans consommer de tentative et est traité après expiration (sans cela, « redevient réclamable » restait faux tant que la seule copie du message était acquittée). **Validée par l'utilisateur** (D4 initiale) |
| D5 | `PermanentIntegrationEventException` : DLQ directe, sans retry, **uniquement** pour un `Result` en échec de code `Validation` ; `NotFound` reste une exception ordinaire (retry puis DLQ) ; seul `Duplicate` vaut succès | 2.4 : distinguer définitif et transitoire ; l'ordre des événements entre files n'est pas garanti. **Validée par l'utilisateur** |
| D6 | Billing : index unique filtré sur `AppointmentId IS NOT NULL` (tous statuts) à la place de `IX_Invoices_AppointmentId_Draft_Unique` | 2.3 : une seule facture par rendez-vous, y compris via l'API. **Validée par l'utilisateur** |
| D7 (révisée) | Le store durable est enregistré par défaut par `AddIntegrationEventConsumer` dès que `IProcessedMessageStoreDbContext` est enregistré dans le conteneur ; sinon `InvalidOperationException` au démarrage ; le store en mémoire seulement sur demande explicite (tests) | Évite qu'un nouveau consommateur oublie le store durable, sans retour silencieux au store en mémoire. **À valider** |
| D8 | Une violation d'unicité (`23505`) n'est jamais propagée en `DbUpdateException` au handler d'intégration : Notification (`NotificationRepository.AddAsync` renvoie l'`Error`) ; Billing et MedicalRecords (`IUnitOfWork` inchangé, l'implémentation traduit `23505` en `UniqueConstraintViolationException`, que les handlers de commande interceptent) | Le handler traite le doublon concurrent sans dépendre d'une exception d'infrastructure. **À valider** |
| D9 | Nouveau code d'erreur `Duplicate` (`Error.Duplicate`, HTTP 409), réservé à l'effet d'idempotence déjà présent (pré-contrôle positif ou `23505` sur l'index d'idempotence) ; seul `Duplicate` est traité comme un succès, `Conflict` est un échec transitoire | Un `Conflict` n'est pas toujours un doublon (collision de numéro de facture). **À valider** |

## Etat constaté de l'itération 01 (point de départ)

Source : `docs/realisation/implementation-notes/iteration-01.md` (clôturée le 20/11/2026, PR #3 et #4 fusionnées).

- Seul Billing utilise le store durable (`WithProcessedMessageStore<ProcessedMessageStoreEfCore>`) ; MedicalRecords et Notification retombent sur le store en mémoire.
- `ProcessedMessageStoreEfCore` est synchrone (`SaveChanges()`), détecte le doublon par recherche de texte et fixe un TTL unique de 24 h.
- Les handlers attrapent les échecs d'écriture et laissent acquitter : le retry différé et la DLQ ne jouent que pour une exception ou un message illisible.
- Ordre non garanti entre files et entre instances : les consommateurs ne doivent pas en dépendre.
- Le job CI `integration` n'exécutait que `Healthy.Shared.Infrastructure.IntegrationTests`.

## Baseline de tests (20/11/2026, base `3847e10`)

`foreach … dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions (hors `healthy.slnx` et E2E), **avant** toute modification de code : **832 tests, 0 échec, 0 ignoré**.

| Solution | Total |
| --- | --- |
| Shared | 147 (50 Domain / 16 Application / **70** Infrastructure / 11 Web) |
| Appointment | 208 |
| Billing | 83 |
| Inventory | 87 |
| MedicalRecords | 68 |
| Notification | 23 |
| Patient | 114 |
| Staff | 91 |
| Gateway | 11 |
| **Total** | **832** |

**Écart avec la baseline du plan (816)** : +16, tous dans `Healthy.Shared.Infrastructure.Tests` (70 au lieu de 54 consignés dans la note de l'itération 01). Ces tests ont été ajoutés par les revues 3 et 4 de l'itération 01 après la rédaction du tableau de la note (qui donne « Shared 131 »). Les autres solutions sont identiques à la note 01. **La baseline de référence pour cette itération est donc 832** ; le nombre de tests unitaires ne doit pas baisser sous 832, sauf justification écrite.

## Avancement Task 1

Livré : cette note, la section « Iteration 02 » de `docs/realisation/README.md` et le statut « en cours » dans `planning/README.md`.

## Avancement Task 2

Livré : `docs/realisation/recette/iteration-02.md` (CT-02-001 à CT-02-007, état « à exécuter ») et `docs/realisation/recette/matrice-tracabilite.md` (défauts 2.1 à 2.5, 5.B.7, 5.B.8, 7.2 à 7.4 vers CT et tests automatisés, statuts « à faire » / « test rouge »).

## Avancement Task 3

Livré (steps 1 et 2) : `docs/events/catalogue-evenements.md` mis à jour **avant le code** :

- nouvelle §2.3 : par abonnement, clé d'idempotence métier (D1), store durable, comportement en cas d'échec définitif ou transitoire ; règles `Duplicate` / `Validation` / `NotFound` / `Conflict` (D5, D9), conversion de `23505` (D8), contrainte « une facture par rendez-vous » (D6) ;
- §3.2 (`EventId` stable, clé métier), §3.3 (store asynchrone, `ON CONFLICT`, deux durées, purge, store durable par défaut, D2, D3, D4, D7) ;
- §5 : échec définitif (D5), effet métier ; tableau des défauts 2.1 à 2.5 et 7.2 à 7.4 (statut « Cible (itération 02) ») ; limite « store en mémoire » renvoyée à l'itération 02.

**Step 3 non cochée** : la validation par l'utilisateur est le **point d'arrêt 1**. Restent à valider **D7 (révisée), D8 et D9** et ce contrat. Les mentions « cible » seront retirées par la tâche de clôture une fois le code livré (convention de l'itération 01).

## Avancement Task 4

Livré : trois projets `Healthy.<S>.IntegrationTests` (Billing, MedicalRecords, Notification), référencés dans leur `.slnx` et dans le job `integration` de `.github/workflows/ci.yml` (une étape par projet, `--logger "trx;LogFileName=<S>.IntegrationTests.trx"` distinct, même répertoire de résultats, même artefact `trx-integration`).

Structure de chaque projet (références : `Healthy.<S>.Api` et `Healthy.Shared.Testing`, paquet `Microsoft.AspNetCore.Mvc.Testing` 10.0.6 comme les projets d'API existants) :

- `Infrastructure/<S>ApiFactory.cs` : `WebApplicationFactory<Program>` qui fixe, par `UseSetting`, `ConnectionStrings:DefaultConnection`, `ConnectionStrings:RabbitMQ`, `RabbitMQ:ExchangeName` (exchange unique de `MessagingTestNames`, jamais `healthy.exchange`) et `RateLimiting:Disabled` ;
- `Infrastructure/<S>Scenario.cs` : crée une base neuve (`PostgreSqlFixture.CreateDatabaseAsync`), applique les migrations EF réelles (`PostgreSqlFixture.MigrateAsync`) **avant** le démarrage de l'hôte, supprime les files fixes du service (leurs noms sont figés dans `AddSubscription` : files principales, `.dlq` et `.retry.<ms>ms`) avant et après le test, démarre l'API, offre `PublishAsync`, `WaitForAcknowledgementAsync` (API de management, cumul d'acquittements), `WithDbAsync` et `RestartServiceAsync` (arrêt puis nouvelle factory sur la même base et le même exchange) ;
- `Infrastructure/IntegrationCollection.cs` : collection « Integration » (conteneurs PostgreSQL et RabbitMQ partagés) ;
- `Consumers/*Tests.cs` : `[Trait("Category", "Integration")]`, `[Collection("Integration")]`, publication brute par `RabbitMqTestClient.PublishRawAsync` sur l'exchange de test, attente de l'acquittement (15 s), puis assertion en base.

`Program.cs` des trois API : ajout de `public partial class Program;` (nécessaire à `WebApplicationFactory<Program>`).

Tests (tous `Given_When_Then`) :

| CT | Billing | MedicalRecords | Notification |
| --- | --- | --- | --- |
| CT-02-001 | `Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleInvoice` | – | – |
| CT-02-002 | `Given_InvoiceAlreadyIssued_When_EventReplayed_Then_NoNewDraft` | – | – |
| CT-02-003 | – | `Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleRegistrationRecord` | – |
| CT-02-004 | – | – | `Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleNotification` (`Theory`, 8 abonnements) |
| CT-02-005 | `Given_ValidationFailure_When_Consumed_Then_MessageGoesStraightToDlqWithoutRetry` | idem | **sans objet** (voir écarts) |
| CT-02-006 | `Given_ServiceRestartedBetweenTwoDeliveries_When_SameMessageRedelivered_Then_SingleInvoice` | `…_Then_SingleRegistrationRecord` | `…_Then_SingleNotification` |

### Sorties rouges (20/11/2026)

Commandes (WSL, copie `rsync -a --delete --exclude bin --exclude obj /mnt/c/Cheick/healthy/ ~/hs-it/`) : `cd ~/hs-it && dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category=Integration"`.

**MedicalRecords : 3 tests, 3 échecs.**

| Test | Échec constaté (raison) |
| --- | --- |
| CT-02-003 | `records should be 1 but was 2` : deux dossiers « Registration » pour le même événement (défauts 2.1, 2.2) |
| CT-02-005 | `deadLetterDepth should be 1u but was 0u` : l'échec de validation est journalisé puis acquitté, aucun message en DLQ (défaut 2.4) |
| CT-02-006 | `records should be 1 but was 2` : le store en mémoire perd le claim au redémarrage (défaut 2.2) |

**Notification : 9 tests, 9 échecs.** Les 8 cas de CT-02-004 (`patient.created`, `billing.invoice.created`, `appointment.cancelled`, `.completed`, `.created`, `.confirmed`, `.rescheduled`, `.noshow`) échouent avec `notifications should be 1 but was 2` (défaut 2.5) ; CT-02-006 échoue avec `notifications should be 1 but was 2` (store en mémoire, défaut 2.2).

**Billing : 4 tests, résultat dépendant du correctif de migration décrit ci-dessous.**

- **Avant le correctif de migration : 4 échecs, tous pour une mauvaise raison** (`42P01: relation "Invoices" does not exist`, voir « Blocage Billing »).
- **Après le correctif (attributs `[DbContext]` / `[Migration]` ajoutés aux deux migrations, arbre de travail, WSL) : 2 échecs, 2 réussites.** Échecs : CT-02-002 (`invoices` : un second brouillon après émission, défaut 2.3) et CT-02-005 (`deadLetterDepth` : DLQ vide, défaut 2.4). Réussites : **CT-02-001** et **CT-02-006**, voir écarts.

## Ecarts et decisions (Tasks 1 à 4)

1. **Baseline 832 et non 816** : voir « Baseline de tests ». Écart de la note 01 (tests ajoutés par les revues 3 et 4), pas de la présente itération.
2. **CT-02-001 et CT-02-006 (Billing) sont verts dès l'écriture** : le pré-contrôle actuel (`GetDraftByAppointmentIdAsync`) suffit tant que la facture est en brouillon, et Billing utilise déjà le store durable. Le plan attendait « les tests de doublon rouges » ; ces deux tests sont donc des **tests de caractérisation** (garanties à ne pas régresser), tout comme CT-02-006 l'était d'avance. Le vrai rouge Billing est CT-02-002 (facture émise) et CT-02-005. Aucun test n'a été affaibli pour obtenir ce résultat.
3. **CT-02-005 sans cas Notification** : aucun des 8 gestionnaires de Notification n'a de chemin d'échec `Validation` (la création d'une notification ne valide rien ; seul `AddAsync` peut échouer, en `Conflict`/`Internal`, soit des échecs transitoires). Le cas est couvert pour Billing et MedicalRecords ; le comportement `Duplicate` côté Notification sera prouvé par CT-02-004 et le test de course de la Task 6.
4. **Billing : `Program.cs` partiel** : `public partial class Program;` ajouté aux trois API (autorisé par la Task 4 ; documenté par un commentaire XML en français).
5. **Isolation des files fixes** : les files des abonnements ont des noms figés dans le code de production, donc partagées entre tests (un même courtier, un exchange unique par test). Chaque scénario supprime ses files (principales, `.dlq`, `.retry.5000/30000/120000ms`) avant et après le test pour ne pas consommer le reliquat d'un autre test ; les tests restent sérialisés par la collection « Integration ». Aucune modification de `Healthy.Shared.Testing`.
6. **Attente par acquittement** : `RabbitMqManagementClient.WaitForAcknowledgementAsync` (cumul d'acquittements de la file, file vide) plutôt qu'une attente sur la base : MedicalRecords et Notification n'ont pas de table de messages traités avant la Task 8/9. Les assertions d'état se font ensuite sur la base, avec un message explicite (le test échoue donc sur le comportement attendu, pas sur un délai).
7. **Étape CI** : une étape par projet dans le job `integration` (même modèle que Shared) ; le commentaire « Future integration projects (iterations 02 and 03) » devient « (iteration 03) ». Un projet rouge arrête le job aux étapes suivantes tant que les corrections des tâches 5 à 9 ne sont pas livrées (la CI sera rouge sur ce lot de tests si poussé seul : à commiter avec la suite, ou accepter).

## Blocage Billing : la chaîne de migrations ne créait pas la table `Invoices`

Constat : `20260217200000_InitialCreate.cs` et `20260302120000_AddAppointmentIdToInvoices.cs` n'avaient ni `.Designer.cs` ni attributs `[DbContext]` / `[Migration]` (depuis `11fd577` et `5ca01b8`). EF Core ne les découvrait pas : `MigrateAsync()` sur une base neuve ne créait jamais `Invoices`.

**Décision (utilisateur, 20/11/2026)** : ajout des attributs `[DbContext(typeof(BillingDbContext))]` et `[Migration("<id>")]` (et des `using` nécessaires) aux deux fichiers, sans Designer. Build vert, tests Billing exécutables sous WSL.

**Risque résiduel** : sur une base où `Invoices` existe déjà sans ligne dans `__EFMigrationsHistory`, `CREATE TABLE "Invoices"` échouerait. À documenter dans `docs/RUNBOOKS.md` (Task 10 Step 1b) : vérifier l'historique, ou y insérer les deux identifiants avant `dotnet ef database update`.

## Traitement des warnings de build (20/11/2026)

Relevé : `dotnet build --no-incremental` sur les 9 solutions de services (hors `healthy.slnx` et `Healthy.E2E`), puis vérification sur une copie propre sous WSL (`~/hs-it`, sans `bin`/`obj`).

| Warning | Origine | Traitement |
| --- | --- | --- |
| `NU1903` (×5) `Microsoft.OpenApi` 2.4.1, GHSA-v5pm-xwqc-g5wc (gravité élevée : références circulaires interrompant l'analyse OpenAPI) | Dépendance transitive de `Swashbuckle.AspNetCore` 10.1.7 (`Healthy.Shared.Web`, `Healthy.Gateway`) | **Corrigé** : référence directe `Microsoft.OpenApi` 2.7.5 (première version corrigée de la branche 2.x, compatible avec Swashbuckle 10) dans `Healthy.Shared.Web.csproj` et `Healthy.Gateway.csproj`, avec commentaire. À retirer quand Swashbuckle embarquera une version corrigée. |
| `CS8604` (×1) `ConsumerRetryAndDlqTests.cs` ligne 324 : argument possiblement nul (`HeaderText` renvoie `string?`) | Test d'intégration Shared, masqué par les compilations incrémentales | **Corrigé** : `.ShouldNotBeNull()` avant `.ShouldContain(...)`. L'assertion est renforcée, pas affaiblie. |
| `MSB3026` / `MSB3061` / `MSB3021` / `MSB3027` (verrouillage de DLL) | Processus `dotnet run` d'API en cours d'exécution pendant la compilation | **Sans objet** (pas de défaut de code) : disparaissent une fois les API arrêtées. Non reproduits sur la copie WSL. |

Résultat : **0 avertissement, 0 erreur** sur les 9 solutions (copie propre WSL). Aucun `NoWarn` ni suppression ajoutés.

## Points à valider par l'utilisateur au point d'arrêt 1

- **D7 (révisée)**, **D8** et **D9** (voir tableau ci-dessus).
- Le **contrat** `docs/events/catalogue-evenements.md` (§2.3, §3.2, §3.3, §5, y compris la contrainte « une facture par rendez-vous », D6).
- Validé le 20/11/2026 : contrat, D7 (révisée), D8, D9, correctif des migrations Billing, écarts sur les tests verts d'emblée (CT-02-001, CT-02-006 Billing) et sur CT-02-005 sans cas Notification.

## Avancement Task 5 (store durable asynchrone, purge, enregistrement par défaut)

Livré (`Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/`) :

- `IProcessedMessageStore` asynchrone : `HasBeenProcessedAsync`, `TryClaimAsync`, `RemoveClaimAsync`, `MarkProcessedAsync` (tous avec `CancellationToken`). `ProcessedMessageStoreInMemory` adapté (claim expiré réclamable par `TryUpdate`, durées 5 min / 7 jours) ; `RabbitMQIntegrationEventConsumerHost` appelle la version asynchrone (store appelé sans jeton d'annulation, comme l'invocation du gestionnaire).
- `ProcessedMessageStoreEfCore` : `TryClaimAsync` = `INSERT … ON CONFLICT ("MessageId") DO UPDATE … WHERE "ProcessedIntegrationMessages"."ExpiresAtUtc" < now()` (une instruction atomique, nombre de lignes affectées = claim obtenu), `MarkProcessedAsync` = upsert qui prolonge l'expiration à la durée « traité » (et recrée la ligne si le claim a été purgé), `RemoveClaimAsync` = `ExecuteDeleteAsync`. Expiration calculée avec l'horloge de la base (`now() + make_interval(secs => …)`). L'ancien `IsDuplicateKey` (recherche de texte) est supprimé ; `TryClaimAsync` n'attrape plus qu'une `PostgresException` de `SqlState` `23505` (D3, `PostgresErrorCodes.UniqueViolation`) qui ne peut venir que d'une autre contrainte d'unicité de la table que la clé primaire.
- `ProcessedMessageOptions` (section `ProcessedMessages` : `ClaimTtlMinutes` 5, `ProcessedTtlDays` 7, `PurgeIntervalMinutes` 60, validées strictement positives) ; `ProcessedMessagePurgeHostedService` (purge horaire `ExpiresAtUtc < now`, méthode publique `PurgeExpiredAsync`).
- `AddIntegrationEventConsumer` (D7) : magasin demandé explicitement → utilisé tel quel ; sinon `ProcessedMessageStoreEfCore` si `IProcessedMessageStoreDbContext` est enregistré dans la `IServiceCollection` ; sinon `InvalidOperationException`. Avec `ProcessedMessageStoreEfCore`, enregistrement des options (`BindConfiguration("ProcessedMessages")`) et du service de purge.
- README (contrat) : paragraphe « Consumer – Idempotency » mis à jour (magasin durable par défaut, durées, échec définitif).

Tests : unitaires Shared (`ProcessedMessageStoreInMemoryTests` async, `IntegrationEventConsumerRegistrationTests` : D7 enregistré / absent / explicite en mémoire / explicite durable / idempotence désactivée, options) ; intégration 5.B.7 (`ProcessedMessageStoreEfCoreTests`, 8 tests : 10 claims concurrents → un seul `true`, claim actif refusé, claim expiré repris une seule fois, `MarkProcessedAsync` prolonge à 7 jours, upsert sans claim, `RemoveClaimAsync`, durées configurées, purge qui ne supprime que les lignes expirées).

## Avancement Task 6 (échec définitif, Duplicate, conversion 23505)

Livré :

- `Error.Duplicate` (code `Duplicate`) et mappage HTTP 409 (`ErrorResultExtensions`).
- Shared.Application : `PermanentIntegrationEventException`, `UniqueConstraintViolationException(ConstraintName)`, `IntegrationEventFailure` (classement sur `Error.Code`, voir décision 3).
- Consommateur : `catch (PermanentIntegrationEventException)` → journal d'erreur, `DeadLetterAsync` (claim libéré, copie confirmée dans `<file>.dlq` avec `x-retry-count` courant et `x-last-error`, acquittement de l'original), sans retry.
- Shared.Infrastructure : `UniqueViolationTranslation.TryTranslate` / `SaveChangesTranslatingUniqueViolationsAsync` (voir décision 4) ; `BillingUnitOfWork` et `MedicalRecordUnitOfWork` l'utilisent (`IUnitOfWork` inchangé).
- Handlers d'intégration : Billing (`AppointmentCompleted`, `AppointmentCancelled`), MedicalRecords (`PatientCreated`), Notification (8) : succès → log ; `Duplicate` → log Information et sortie ; `Validation` → `PermanentIntegrationEventException` ; tout autre code → exception ordinaire (`InvalidOperationException`). `AppointmentCancelled` : un `NotFound` de lecture reste « aucun brouillon à annuler » (inchangé), tout autre échec de lecture lève.
- `CreateInvoiceCommandHandler` et `CreateMedicalRecordCommandHandler` interceptent `UniqueConstraintViolationException` : index d'idempotence → `Duplicate`, autre contrainte → `Conflict`. `NotificationRepository.AddAsync` : `23505` sur `IX_Notifications_SourceEventId_TargetId_Type_Unique` → `Duplicate` ; toute autre erreur (y compris `DbUpdateException`) → `Internal` (plus de `Conflict`).
- Greps d'acceptation : voir « Vérifications ».

### Décisions de la tâche 6

1. **Notification : pas de test de course en tâche 6.** Sans colonne `SourceEventId` ni index d'idempotence (tâche 9), deux insertions simultanées créent deux lignes et aucune `23505` ne peut se produire : le test ne pourrait ni être rouge pour la bonne raison, ni vert. La conversion est prouvée par 3 tests unitaires de `NotificationRepository` (intercepteur de sauvegarde qui lève une `DbUpdateException` portant une `PostgresException`) : `23505` sur l'index d'idempotence → `Duplicate` ; `23505` sur une autre contrainte → `Internal` ; autre `DbUpdateException` → `Internal` (jamais `Conflict`). Le test de course Notification est à écrire en tâche 9.
2. **Courses Billing et MedicalRecords** (`CreateInvoiceConcurrencyTests`, `CreateMedicalRecordConcurrencyTests`, 8 créations simultanées par la `IMediator` du service réel, chacune dans sa portée) : une ligne, aucune exception, un succès, les perdants `Duplicate`. Billing est vert (l'index actuel `IX_Invoices_AppointmentId_Draft_Unique` suffit tant que le brouillon existe) ; MedicalRecords est **rouge** (`records should be 1` : pas d'index tant que la tâche 8 n'est pas faite).
3. **Helper `IntegrationEventFailure`** (Shared.Application, `IsDuplicate`, `ToException`) : non listé dans le plan ; il évite de répéter le `switch` sur `Error.Code` dans 11 handlers. Aucun comportement au-delà de D5 et D9.
4. **Helper `UniqueViolationTranslation`** (Shared.Infrastructure) : non listé dans le plan ; évite de dupliquer la traduction `DbUpdateException` / `23505` dans `BillingUnitOfWork` et `MedicalRecordUnitOfWork`, et sert aussi à `NotificationRepository`.
5. **Collision de numéro de facture pendant une course (écart de fond à valider).** `CreateInvoiceCommandHandler` génère le numéro par « dernier numéro + 1 » : deux créations simultanées calculent le même numéro et PostgreSQL signale la collision de `IX_Invoices_InvoiceNumber` **avant** l'index du rendez-vous. Appliquer la règle D9 telle quelle renverrait `Conflict` au perdant, donc le test de course (« le perdant reçoit `Duplicate` ») ne pouvait pas passer. Le handler rejoue donc le **pré-contrôle par clé métier** après une `UniqueConstraintViolationException` sur une autre contrainte : positif → `Duplicate` (c'est exactement « pré-contrôle par clé métier positif » de D9, le gagnant a déjà commité), négatif → `Conflict` (transitoire). Sans cela le comportement restait correct (le `Conflict` était réessayé et le pré-contrôle trouvait alors le brouillon), mais avec un aller-retour de retry inutile.
6. **`CreateInvoiceCommandHandler` : pré-contrôle positif → `Duplicate`** dès la tâche 6 (le plan le prévoit en tâche 7 Step 1, avec l'extension à tous les statuts). Raison : D9 réserve `Duplicate` au pré-contrôle positif et le handler d'intégration traite `Conflict` comme transitoire. La tâche 7 n'a plus qu'à élargir le pré-contrôle (`GetByAppointmentIdAsync`, tous statuts).
7. **Index d'idempotence Billing reconnu sous deux noms** (`IX_Invoices_AppointmentId_Unique` cible de D6, et l'actuel `IX_Invoices_AppointmentId_Draft_Unique`) jusqu'à la tâche 7. Les index MedicalRecords et Notification sont reconnus par leur nom cible (créés en tâches 8 et 9).
8. **D7 et services sans store durable (écart nécessaire, tâches 8 et 9).** `AddIntegrationEventConsumer` lève maintenant une exception sans `IProcessedMessageStoreDbContext` : MedicalRecords et Notification (DbContext sans table de messages traités avant les tâches 8 et 9) demandent donc **explicitement** `WithProcessedMessageStore<ProcessedMessageStoreInMemory>()`, avec un commentaire « Provisoire » ; ces lignes sont à supprimer en tâches 8 et 9 (le critère d'acceptation « `git grep ProcessedMessageStoreInMemory -- "*/src/*"` limité à Shared » est donc **non atteint** à ce stade). Billing garde sa demande explicite du magasin EF.
9. **`WithIdempotency(false)` sans magasin** : `AddIntegrationEventConsumer` enregistre alors le magasin en mémoire (jamais appelé) au lieu de lever l'exception de D7, le magasin n'étant pas utilisé.
10. **Tests écrits avec ou après le code (règle 5).** Les tests du store durable (5.B.7), de la traduction, du consommateur (`PermanentIntegrationEventException`) et des courses ont été écrits avec le code, sans exécution rouge préalable consignée ; les tests de handlers (Notification ×8) ont été adaptés après la modification des handlers. Les courses Billing/MedicalRecords et les tests Notification d'intégration ont ensuite été exécutés (voir sorties).

### Tests modifiés (tâche 6 Step 4 et tâche 5) et justification

| Test | Modification | Justification |
| --- | --- | --- |
| `ProcessedMessageStoreInMemoryTests` (8 tests : `HasBeenProcessed_WhenNeverMarked_ReturnsFalse`, `…_WhenMarked_ReturnsTrue`, `…_WhenNullOrEmpty_ReturnsFalse`, `MarkProcessed_WhenNullOrEmpty_DoesNotThrow`, `HasBeenProcessed_WhenDifferentMessageId_ReturnsFalse`, `TryClaim_WhenFirstTime_ReturnsTrue`, `TryClaim_WhenAlreadyClaimed_ReturnsFalse`, `RemoveClaim_AllowsClaimAgain`) | Passés en `async` (API asynchrone D2) et renommés `Given_…_When_…_Then_…` ; mêmes scénarios et mêmes assertions | D2 ; convention de nommage. 2 tests ajoutés (claim expiré repris, 10 claims concurrents) |
| `ConsumerRetryAndDlqTests.FailingMarkProcessedStore` (classe d'aide des tests d'intégration Shared) | Signatures asynchrones | D2 ; le scénario (premier `MarkProcessed` en échec, gestionnaire non rappelé) est inchangé |
| `AppointmentCompletedIntegrationEventHandlerTests.GivenAppointmentCompletedEvent_WhenCreateInvoiceFails_ThenHandlerDoesNotThrow` (Billing) | Renommé `…WhenCreateInvoiceFailsWithValidation_ThenThrowsPermanentFailure` ; l'assertion « ne lève pas » devient « lève `PermanentIntegrationEventException` » | D5 : un échec `Validation` est définitif ; l'acquittement silencieux est le défaut 2.4 |
| `CreateInvoiceCommandHandlerTests.GivenDraftWithAppointmentId_WhenDraftAlreadyExistsForAppointment_ThenReturnsConflict` (Billing) | Renommé `…ThenReturnsDuplicate` ; code attendu `Conflict` → `Duplicate` | D9 : un pré-contrôle par clé métier positif est un doublon (décision 6) |
| `PatientCreatedIntegrationEventHandlerTests.GivenPatientCreatedEvent_WhenCreateMedicalRecordFails_ThenHandlerDoesNotThrow` (MedicalRecords) | Renommé `…FailsWithValidation_ThenThrowsPermanentFailure` ; « ne lève pas » → « lève `PermanentIntegrationEventException` » | D5 |
| `HandleAsync_WhenRepositoryFails_DoesNotThrow` ×8 (Notification) | Renommé `Given_RepositoryReturnsNotFound_When_Handling_Then_ThrowsSoTheMessageIsRetried` ; « ne lève pas » → « lève `InvalidOperationException` » | D5 : un `NotFound` est transitoire et réessayé (plus acquitté en silence). Un test `Given_RepositoryReturnsDuplicate_When_Handling_Then_TreatedAsSuccess` est ajouté dans chaque fichier |

Tests ajoutés (aucun supprimé) : `ErrorTests` (+1), `ErrorResultExtensionsTests` (+1 cas), `IntegrationEventFailureTests` (+12 cas), `UniqueViolationTranslationTests` (+4 cas), `IntegrationEventConsumerRegistrationTests` (+9 cas), tests de handlers Billing (Completed +4 cas, Cancelled +5 cas), `CreateInvoiceCommandHandlerTests` (+5 cas), MedicalRecords (handler +4 cas, commande +3), Notification (+8 handlers, +3 repository), intégration Shared (+8 store, +1 `Given_PermanentFailure_When_Consumed_Then_StraightToDlqWithoutRetryAndClaimReleased`), intégration Billing (+1 course), intégration MedicalRecords (+1 course).

### Vérifications (20/11/2026 sur le poste, WSL pour l'intégration)

**Unitaires (`--filter "Category!=Integration"`, 9 solutions) : 893 tests, 0 échec** (baseline 832, +61 : aucune baisse).

| Solution | Avant | Après |
| --- | --- | --- |
| Shared | 147 | **176** (51 Domain / 28 Application / 12 Web / 85 Infrastructure) |
| Appointment | 208 | 208 |
| Billing | 83 | **97** |
| Inventory | 87 | 87 |
| MedicalRecords | 68 | **75** |
| Notification | 23 | **34** |
| Patient | 114 | 114 |
| Staff | 91 | 91 |
| Gateway | 11 | 11 |

**Intégration Shared (WSL) : 33 réussis, 0 échec** (24 existants + 8 tests 5.B.7 + 1 échec définitif).

**Intégration des services (WSL, état attendu avant les tâches 7 à 9) :**

| Service | Résultat | Détail |
| --- | --- | --- |
| Billing | 4 réussis, 1 échec / 5 | Réussis : CT-02-001, CT-02-005 (DLQ directe, était rouge), CT-02-006, course `CreateInvoiceConcurrencyTests`. Échec : CT-02-002 (`invoices` : second brouillon après émission, tâche 7 : index tous statuts) |
| MedicalRecords | 1 réussi, 3 échecs / 4 | Réussi : **CT-02-005** (DLQ directe, était rouge). Échecs : CT-02-003, CT-02-006 (`records should be 1`) et la course (pas d'index unique, tâche 8 ; store durable, tâche 8) |
| Notification | 0 réussi, 9 échecs / 9 | CT-02-004 (×8) et CT-02-006 : `notifications should be 1` (pas de `SourceEventId` ni d'index, tâche 9 ; store en mémoire provisoire) |

**Greps d'acceptation :**

- `git grep -nE "SaveChanges\(\)|\.(TryClaim|MarkProcessed|RemoveClaim)\(" -- "Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/*"` : **vide**.
- `git grep '"Conflict"' -- '*/src/*'` : seules occurrences, la fabrique `Error.Conflict` et le mappage 409 de `ErrorResultExtensions` (aucun appelant de production ne teste `Code == "Conflict"`). Les tests qui testent `Conflict` (Appointment, Inventory, Patient, Staff, Billing numéro de facture) restent valides.
- `git grep ProcessedMessageStoreInMemory -- "*/src/*"` : Shared (définition, doc, D7) **et** les deux demandes explicites provisoires de MedicalRecords et Notification (décision 8).

## Points à valider (point d'arrêt 2)

- Décision 5 (rejeu du pré-contrôle après collision de numéro) et décision 6 (pré-contrôle positif → `Duplicate` dès la tâche 6).
- Décision 8 (magasin en mémoire explicite et provisoire pour MedicalRecords et Notification jusqu'aux tâches 8 et 9) et décision 9.
- Décisions 3 et 4 (deux helpers non listés dans le plan).
- Décision 1 (test de course Notification reporté à la tâche 9).
- Durées du store lues dans `ProcessedMessages:*` : à documenter dans `docs/RUNBOOKS.md` (tâche 10 Step 1b) ; aucune clé n'est ajoutée aux `appsettings.json` (valeurs par défaut du code).

## Avancement Task 7 (Billing idempotent, D6)

Livré :

- `IInvoiceRepository.GetByAppointmentIdAsync` (toute facture liée au rendez-vous, quel que soit son statut) ; `GetDraftByAppointmentIdAsync` est conservée pour `AppointmentCancelled` (Step 3, comportement inchangé).
- `AppointmentCompletedIntegrationEventHandler` et `CreateInvoiceCommandHandler` utilisent le pré-contrôle tous statuts : facture existante → la commande renvoie `Duplicate` (409 côté API), le handler d'intégration sort sans effet. Le pré-contrôle de la commande ne dépend plus du statut demandé (`Status == Draft` n'est plus exigé : l'index couvre tous les statuts).
- `InvoiceConfiguration` : `IX_Invoices_AppointmentId_Draft_Unique` remplacé par `IX_Invoices_AppointmentId_Unique` (filtre `"AppointmentId" IS NOT NULL`). Migration `20261120100226_InvoiceAppointmentIdUnique` (avec Designer et snapshot, générée par `dotnet ef migrations add`).
- **Reconnaissance de l'ancien nom d'index retirée** de `CreateInvoiceCommandHandler.IsAppointmentIndex` (seul `IX_Invoices_AppointmentId_Unique` reste) : l'ancien index n'existe plus après la migration (suite de la décision 7 de la tâche 6).
- Message de l'erreur `Duplicate` : « An invoice already exists for this appointment. » (n'est plus limité au brouillon).

Tests modifiés (règle 5) :

| Test | Modification | Justification |
| --- | --- | --- |
| Tests de `CreateInvoiceCommandHandlerTests` et `AppointmentCompletedIntegrationEventHandlerTests` qui simulaient `GetDraftByAppointmentIdAsync` | Simulent désormais `GetByAppointmentIdAsync` (mêmes scénarios, mêmes assertions) | Le pré-contrôle change de méthode (tous statuts, D6) |
| `CreateInvoiceCommandHandlerTests.GivenDraftWithAppointmentId_WhenDraftAlreadyExistsForAppointment_ThenReturnsDuplicate` | Assertion de message : `draft invoice already exists` devient `invoice already exists` | Le message n'est plus limité au brouillon |
| `CreateInvoiceCommandHandlerTests.GivenUniqueViolationOnAppointmentIndex_WhenHandling_ThenReturnsDuplicate` | Un `InlineData` retiré : `IX_Invoices_AppointmentId_Draft_Unique` | L'ancien index est supprimé par la migration ; le cas `IX_Invoices_AppointmentId_Unique` est conservé |

Tests ajoutés : `GivenInvoiceOfAnyStatusLinkedToAppointment_WhenCreating_ThenReturnsDuplicate` (2 cas : Draft, Issued) et `GivenAppointmentCompletedEvent_WhenInvoiceAlreadyIssuedForAppointment_ThenDoesNotSendCreateInvoiceCommand`. Test d'intégration CT-02-002 (rouge au point d'arrêt 2) : **vert**.

### Contrôle de doublons avant la migration Billing (Task 7 Step 2)

Base locale (conteneur `healthy-postgres`, redémarré sous WSL, volume `hs-it_healthy_postgres_data`, base `HealthyBilling`), exécuté **avant** d'écrire la migration (20/11/2026) : **la table `Invoices` n'existe pas** dans cette base (historique EF limité aux migrations d'outbox : conséquence directe du défaut des migrations non attribuées). La requête `SELECT "AppointmentId", count(*) … HAVING count(*) > 1` échoue donc avec `relation "Invoices" does not exist` : **aucun doublon possible, rien à arbitrer** ; ce n'est pas un résultat « 0 ligne » sur des données. Aucune base d'un autre environnement n'a été contrôlée : le contrôle est documenté dans le runbook.

## Avancement Task 8 (MedicalRecords idempotent et store durable)

Livré :

- `IMedicalRecordRepository.ExistsRegistrationForPatientAsync(patientId)` ; l'implémentation utilise `IgnoreQueryFilters()` : l'index unique ne tient pas compte de la suppression logique (voir écart 2).
- `PatientCreatedIntegrationEventHandler` (nouveau paramètre `IMedicalRecordRepository`) : dossier existant → sortie en Information ; échec du pré-contrôle → exception ordinaire (réessayée), classée par `IntegrationEventFailure`.
- `MedicalRecordConfiguration` : index unique filtré `IX_MedicalRecords_PatientId_Registration_Unique` sur `("PatientId") WHERE "RecordType" = 'Registration'`. L'index est déclaré **nommé** (`HasIndex(r => r.PatientId, "<nom>")`) : sans nom, EF réutilise l'index `PatientId` existant et le renomme (migration erronée constatée puis supprimée, voir écart 1).
- `MedicalRecordDbContext` implémente `IProcessedMessageStoreDbContext` (table `ProcessedIntegrationMessages`) ; `DependencyInjection` enregistre `IProcessedMessageStoreDbContext` et **la ligne provisoire `WithProcessedMessageStore<ProcessedMessageStoreInMemory>()` est supprimée** (le store durable est choisi par défaut, D7).
- Migrations `20261120100454_RegistrationRecordUnique` et `20261120100509_AddProcessedIntegrationMessages` (Designer et snapshot générés).

Tests ajoutés : repository (3 : existe, absent / autre type / autre patient, supprimé logiquement), configuration (index unique filtré, non fusionné avec l'index simple), handler (dossier existant → pas de commande ; échec du pré-contrôle → exception ordinaire). Les tests existants du handler reçoivent seulement le nouveau paramètre `IMedicalRecordRepository` du constructeur. Intégration : CT-02-003, 005, 006 et la course : **verts** (4 tests).

### Contrôle de doublons avant la migration MedicalRecords (Task 8 Step 2)

Base locale `HealthyMedicalRecords` (20/11/2026, avant la migration) : `SELECT "PatientId", count(*) FROM "MedicalRecords" WHERE "RecordType" = 'Registration' GROUP BY 1 HAVING count(*) > 1` → **0 ligne** ; la table contient **0 enregistrement** (base de développement vide). Résultat réel, mais non représentatif d'un autre environnement : voir le runbook.

## Avancement Task 9 (Notification idempotent et store durable)

Livré :

- Entité `Notification` : `SourceEventId` (`Guid?`, nul pour l'historique), paramètre optionnel `sourceEventId` de `Create`. Configuration : colonne nullable et index unique `IX_Notifications_SourceEventId_TargetId_Type_Unique` filtré sur `"SourceEventId" IS NOT NULL`.
- Les 8 handlers renseignent `sourceEventId: integrationEvent.EventId` ; `Duplicate` vaut succès et tout autre échec lève (déjà livré en tâche 6).
- `NotificationDbContext` implémente `IProcessedMessageStoreDbContext` ; `DependencyInjection` enregistre le store durable et **supprime la ligne provisoire** `WithProcessedMessageStore<ProcessedMessageStoreInMemory>()`.
- Migrations `20261120100749_AddNotificationSourceEventId` et `20261120100758_AddProcessedIntegrationMessages`.
- Course concurrente Notification reportée de la tâche 6 (décision 1) : `NotificationConcurrencyTests` (8 insertions simultanées par le `INotificationRepository` réel, 3 tours : une ligne, aucune exception, perdants `Duplicate`). Ajout de `NotificationScenario.WithScopeAsync` (pendant de celui de Billing et MedicalRecords).

Tests ajoutés : domaine (2), `NotificationSourceEventIdTests` (8 cas, un par handler), `NotificationConfigurationTests` (3 : index, colonne nullable, table de store). Intégration : CT-02-004 (8 cas), CT-02-006 et la course : **verts** (10 tests).

**Contrôle de doublons Notification** : sans objet. La colonne `SourceEventId` est ajoutée nulle et l'index unique exclut les lignes sans `SourceEventId` : aucune donnée existante ne peut le violer.

**Rouge avant vert.** Les tests d'intégration Billing, MedicalRecords et Notification étaient rouges au point d'arrêt 2 (sorties ci-dessus) ; les tests unitaires ajoutés ne compilaient pas avant l'ajout de `GetByAppointmentIdAsync`, `ExistsRegistrationForPatientAsync` et `sourceEventId` (rouge de compilation, pas d'exécution rouge consignée). La course Notification n'a pas d'exécution rouge consignée : sans index d'unicité elle ne peut pas être rouge pour la bonne raison (voir décision 1 de la tâche 6) ; elle est écrite avec la colonne et l'index.

## Avancement Task 10 (validation, recette, clôture)

### Step 1 : exécution de toutes les solutions (20/11/2026)

**Unitaires (`--filter "Category!=Integration"`, 9 solutions) : 917 tests, 0 échec** (baseline de la note : 832 ; point d'arrêt 2 : 893 ; +24 : aucune baisse). **Correction REV-02-008** : la note annonçait 914 (Shared 176) ; la mesure du relecteur est 917 (Shared 179 = 51 Domain / 28 Application / 12 Web / 88 Infrastructure). Les 3 tests de plus sont ceux d'`AuthenticationServiceExtensionsTests` (correctif d'autorisation, écart 7), ajoutés après le relevé de la note ; le tableau ci-dessous est corrigé en conséquence.

| Solution | Baseline | Point d'arrêt 2 | Final |
| --- | --- | --- | --- |
| Shared | 147 | 176 | **179** |
| Appointment | 208 | 208 | 208 |
| Billing | 83 | 97 | **99** |
| Inventory | 87 | 87 | 87 |
| MedicalRecords | 68 | 75 | **81** |
| Notification | 23 | 34 | **47** |
| Patient | 114 | 114 | 114 |
| Staff | 91 | 91 | 91 |
| Gateway | 11 | 11 | 11 |
| **Total** | **832** | **893** | **917** |

**Intégration (WSL, `bash -lc`, solution par solution, copie `rsync -a --delete --exclude bin --exclude obj --exclude .git`)** : Shared **33** réussis ; Billing **5** réussis ; MedicalRecords **4** réussis ; Notification **10** réussis ; 0 échec (**52** tests).

**Greps d'acceptation** :

- `git grep -nE "SaveChanges\(\)|\.(TryClaim|MarkProcessed|RemoveClaim)\(" -- "Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/*"` : **vide**.
- `git grep ProcessedMessageStoreInMemory -- "*/src/*"` : **uniquement Shared** (définition, documentation, branche « explicite » de D7). Les deux lignes provisoires de MedicalRecords et Notification sont supprimées.
- `ci.yml` : les **3 projets d'intégration** des services (et celui de Shared) y figurent (job `integration`, une étape chacun) ; chaque projet est dans son `.slnx`.
- `git grep "Draft_Unique" -- '*.cs'` hors migrations : aucun.

### Step 1b : runbook

`docs/RUNBOOKS.md` mis à jour (**validé par l'utilisateur le 20/11/2026**, avec le catalogue d'événements) : rejeu des échecs définitifs depuis la DLQ (corps à corriger, claim libéré), options `ProcessedMessages:*` (tableau, diagnostic, purge d'un `MessageId`), nouvelle section « Itération 02 : contrôle de doublons avant les migrations d'index uniques » (requêtes Billing et MedicalRecords, arrêt et arbitrage en cas de doublon) et, pour Billing, l'historique EF des deux anciennes migrations désormais attribuées (base sans `Invoices` : rien à faire ; base avec `Invoices` mais sans lignes d'historique : `INSERT` des deux identifiants après vérification de la structure).

### Step 2 : migrations en local, CT-02-007

`dotnet ef database update` appliqué sur le conteneur local `healthy-postgres` (WSL, port 5432) pour Billing (`InitialCreate`, `AddAppointmentIdToInvoices`, `InvoiceAppointmentIdUnique`), MedicalRecords (2 migrations) et Notification (2 migrations) ; index vérifiés dans `pg_indexes` (`IX_Invoices_AppointmentId_Unique`, `IX_MedicalRecords_PatientId_Registration_Unique`, `IX_Notifications_SourceEventId_TargetId_Type_Unique`, tables `ProcessedIntegrationMessages`). Pour Billing, c'est la première création de la table `Invoices` sur cette base locale. **CT-02-007 (manuel) n'est pas joué** : réserve acceptée par l'utilisateur le 20/11/2026 (voir « Clôture »).

### Step 3 : campagne, matrice, statuts

Cahier de recette (`docs/realisation/recette/iteration-02.md`) : CT-02-001 à 006 « OK (local) », CT-02-007 « À jouer par l'utilisateur » ; matrice de traçabilité mise à jour ; `planning/README.md` (itération 02 toujours « en cours ») et `docs/PLAN_DE_TRAVAIL.md` (2.1 à 2.5, 5.B.7, 5.B.8, 7.2 à 7.4 : « 🟡 corrigé, tests verts en local, clôture en attente »). **Rien n'est marqué « clôturé »** : ni la CI, ni CT-02-007, ni la revue n'ont eu lieu.

## Ecarts et decisions (Tasks 7 à 10)

1. **Index MedicalRecords : migration erronée évitée.** Le premier essai (`HasIndex(r => r.PatientId)` + `HasDatabaseName`) a fusionné la nouvelle définition avec l'index existant `IX_MedicalRecords_PatientId` : la migration générée supprimait l'index simple et recréait tout dans une seule migration. Migrations supprimées (`dotnet ef migrations remove --force`), configuration corrigée par un index **nommé**, test de configuration ajouté (l'index simple subsiste, non unique et sans filtre), puis les deux migrations prévues régénérées **séparément** (pour obtenir les deux fichiers du plan, la table de messages a été exclue du modèle le temps de générer la première, puis rétablie ; aucun résidu dans le code). Le même découpage a été appliqué à Notification.
2. **`ExistsRegistrationForPatientAsync` avec `IgnoreQueryFilters()`** : cohérent avec l'index unique qui ignore la suppression logique ; sans cela, un dossier supprimé logiquement ferait échouer l'insertion par `23505` (donc `Duplicate`, acquitté de toute façon : le comportement reste correct, le pré-contrôle évite seulement l'aller-retour).
3. **Pré-contrôle de `CreateInvoiceCommandHandler` indépendant du statut demandé** (le plan décrit « quel que soit son statut » pour la facture existante ; la condition `Status == Draft` sur la commande est sans objet avec l'index tous statuts). Conséquence : toute création via l'API avec un `AppointmentId` déjà facturé renvoie 409 `Duplicate`, comme D6 le prévoit.
4. **Pas de contrôle sur une base représentative.** La seule base locale joignable est vide (Billing : sans table ; MedicalRecords : 0 enregistrement). Les contrôles sont donc réels mais sans portée sur les autres environnements ; documentés dans le runbook.
5. **Conteneur `healthy-postgres` redémarré** (arrêté depuis 19 h) pour les contrôles et les migrations ; laissé démarré.
6. **WSL** : la commande de la recette `wsl bash -lc 'cd ~/hs-it && dotnet test …'` exige un shell de connexion (`-lc`) pour trouver le SDK 10.0.403 ; avec `wsl bash` simple, le SDK 10.0.115 système est utilisé et `global.json` échoue.
7. **Hors périmètre : politiques d'autorisation absentes sans Keycloak.** Création d'un patient via Swagger en local : 500 `The AuthorizationPolicy named: 'RequireReceptionistOrAbove' was not found`. Cause : `AddKeycloakJwtAuthentication` (Shared) n'enregistrait aucune politique nommée quand `Authentication:Authority` est vide, alors que les contrôleurs les référencent. Correctif (test rouge d'abord, `AuthenticationServiceExtensionsTests`) : dans ce mode, les 5 politiques sont enregistrées en version permissive (`RequireAssertion(_ => true)`) ; comportement avec Keycloak inchangé. Sans lien avec l'idempotence des consommateurs, consigné pour traçabilité. **Mise à jour REV-02-003** : ce correctif a finalement été commité dans `6710171` (avec `feat(consumers)` et `fix(build)`), contrairement à ce qui était annoncé ; l'historique n'est pas réécrit (décision de l'utilisateur). La garde d'environnement qui le corrige est décrite dans « Traitement de la revue 1 » ci-dessous et devra faire l'objet d'un commit `fix(auth)` distinct.

## Points à valider (point d'arrêt 3)

- **Runbook** `docs/RUNBOOKS.md` (Step 1b) : rejeu des échecs définitifs, contrôle de doublons, historique EF Billing, options `ProcessedMessages:*`.
- **CT-02-007** (manuel) à jouer par l'utilisateur, puis clôture de la recette.
- **Clôture** : retrait des mentions « Cible (itération 02) » du catalogue des événements (§5, tableau des défauts), passage de l'itération 02 à « close » dans `planning/README.md` et `docs/PLAN_DE_TRAVAIL.md`, après revue, commit et CI verte. Non faits par l'agent.
- Écart 1 (migrations MedicalRecords et Notification régénérées séparément), écart 3 (pré-contrôle sans condition de statut) et écart 4 (pas de base représentative).

## Traitement de la revue 1 (20/11/2026)

Source : [iteration-02-revue-1](../revues/iteration-02-revue-1.md) (REV-02-001 à REV-02-008). Les correctifs sont dans l'arbre de travail, **non commités**. Poste Windows : build et tests unitaires exécutés ; **aucun test d'intégration n'a pu y être exécuté** (Docker absent côté Windows). Ils ont ensuite été exécutés sous WSL : 57 réussis, 0 échec, voir « Vérifications après revue sous WSL ».

**Méthode (règle 5, test rouge d'abord).** Rouge constaté avant correctif pour REV-02-004 (`Given_SoftDeletedInvoice_When_GettingByAppointmentId_Then_Found` : échec) et REV-02-005 (3 des 6 cas de `Given_RecordTypeWithAnyCasing_…` en échec). Pour REV-02-001, le changement de signature de `TryClaimAsync` (`bool` devient `ClaimResult`) rend les anciens tests non compilables : le rouge est un **rouge de compilation**, comme pour la tâche 9 ; les nouveaux tests ont été écrits avec la modification du code, sans exécution rouge séparée. REV-02-003 : les tests ont été écrits avant la garde, mais n'ont pas été exécutés rouges séparément (la nouvelle signature de `AddKeycloakJwtAuthentication` ne compilait pas sans la garde).

### REV-02-001 (bloquant) : claim « en cours » acquitté sans traitement

**Décision.** Résultat à trois états **et** marqueur de statut en base : `TryClaimAsync` renvoie `ClaimResult` (`Claimed`, `InProgress`, `AlreadyProcessed`) ; `ProcessedIntegrationMessage.ProcessedAtUtc` devient **nullable** (nulle = « en cours », renseignée uniquement par `MarkProcessedAsync`). C'est la première variante de la revue (pas de colonne `Status`).

Livré :

- `ClaimResult` (nouveau) ; `IProcessedMessageStore.TryClaimAsync` renvoie `Task<ClaimResult>`. Les **trois implémentations** sont mises à jour : `ProcessedMessageStoreEfCore`, `ProcessedMessageStoreInMemory` (entrée = expiration + indicateur « traité », reprise par `TryUpdate`) et le décorateur de test `FailingMarkProcessedStore` (tests d'intégration Shared). Il n'existe pas d'autre implémentation.
- `ProcessedMessageStoreEfCore.TryClaimAsync` : même instruction atomique `INSERT … ON CONFLICT … DO UPDATE … WHERE expiré`, qui insère `ProcessedAtUtc = NULL`. Aucune ligne affectée : lecture de `ProcessedAtUtc IS NOT NULL` pour choisir `AlreadyProcessed` ou `InProgress` ; ligne disparue entre-temps : `InProgress` (le message est retenté, jamais acquitté sans traitement). Un enregistrement « traité » expiré est repris et redevient « en cours ». Un `MessageId` vide renvoie `AlreadyProcessed` (comportement historique : acquitté sans traitement).
- `RabbitMQIntegrationEventConsumerHost.OnMessageReceivedAsync` (désormais `internal`, testable) :
  - `AlreadyProcessed` : acquittement ;
  - `InProgress` : `DeferInProgressAsync` copie le message dans la file de retry du **premier palier** (`RetryDelays[0]`) avec le **même** `x-retry-count` (budget non consommé, pas de boucle chaude : une redélivrance par palier), via `ForwardAsync` (copie confirmée avant l'ack, redéclaration de la file si besoin). Sans palier configuré (`RetryDelays` vide), rejet avec requeue après 1 s (`RequeueDelayOnCopyFailure`). `x-last-error` de la copie porte le message « claim in progress » (il écrase l'erreur précédente éventuelle ; l'erreur finale est de toute façon reposée à l'arrivée en DLQ) ;
  - exception de `TryClaimAsync` : journal `Error`, **ni ack ni traitement**, rejet avec requeue après 1 s, aucune exception propagée ;
  - exception de `RemoveClaimAsync` (chemins retry, DLQ, échec définitif) : `ReleaseClaimAsync` journalise et poursuit, la copie en retry ou en DLQ est publiée quand même (le claim expire seul) ;
  - le rejet avec requeue différé de `ForwardAsync` est extrait en `NackWithRequeueAfterDelayAsync` (même comportement et mêmes journaux, partagé).
- **Migrations** `ProcessedMessageStatus` dans Billing (`20261120110943`), MedicalRecords (`20261120110957`) et Notification (`20261120111009`), générées par `dotnet ef migrations add` (Designer et snapshot inclus) : `ProcessedAtUtc` nullable. Le `Down` ajoute un `UPDATE` (lignes « en cours » passées à `now()`) avant de rétablir `NOT NULL`. **Effet à l'application** : les lignes existantes (toutes renseignées) sont lues comme « traitées » jusqu'à leur expiration ; un ancien claim abandonné serait donc acquitté sans traitement au plus 24 h après la montée de version (le TTL d'avant l'itération 02) : fenêtre résiduelle d'avant correctif, bornée, à connaître au déploiement.
- Cohérence documentaire : D4 (tableau des décisions), `docs/RUNBOOKS.md` (tableau `ClaimTtlMinutes`, états « en cours » et « traité », requête de diagnostic), catalogue §3.3 (trois états, indisponibilité du store, limites) et §5 (nouvelle puce), README (contrat « Consumer – Idempotency »). Les noms `TryClaim` / `RemoveClaim` du catalogue deviennent `TryClaimAsync` / `RemoveClaimAsync` (REV-02-008).

**Limites consignées (catalogue §3.3).** Si `MarkProcessedAsync` échoue après un gestionnaire réussi, le claim reste « en cours » : une redélivrance éventuelle est retentée jusqu'à l'expiration (5 min) puis **retraitée**, la clé métier (D1) empêchant le double effet (avant correctif, elle était acquittée). Un traitement plus long que `ClaimTtlMinutes` laisse un second consommateur reprendre le claim ; la clé métier reste le rempart.

Tests :

- unitaires `RabbitMQIntegrationEventConsumerHostTests` (+6) : `InProgress` copié dans `q.retry.5000ms` avec le même `x-retry-count` ; `InProgress` sans palier : nack requeue après ≥ 0,9 s ; `AlreadyProcessed` : ack sans copie ; `TryClaimAsync` qui lève : nack requeue, aucune exception ; `RemoveClaimAsync` qui lève après un échec de traitement : copie en retry quand même ; idem sur le chemin DLQ (message illisible) ;
- unitaires `ProcessedMessageStoreInMemoryTests` (+3, 4 renommés au vocabulaire `Claimed` / `InProgress`) ;
- intégration Shared (**non exécutés**) : `Given_ActiveUnprocessedClaim_When_MessageRedelivered_Then_NotAcknowledgedAndProcessedAfterClaimExpiry` (test demandé par la revue : ligne « en cours » expirant dans 3 s, gestionnaire non appelé à 1 s, appelé une fois sous 15 s, DLQ vide), `Given_ProcessedMessage_When_MessageRedelivered_Then_AcknowledgedWithoutProcessing`, `ProcessedMessageStoreEfCoreTests` (+2 : statut `ProcessedAtUtc` nul puis renseigné, enregistrement « traité » expiré repris) ; assertions existantes migrées vers `ClaimResult` (`ShouldBeTrue()` devient `Claimed`, `ShouldBeFalse()` devient `InProgress` ou `AlreadyProcessed` selon l'état, sans en affaiblir aucune).

### REV-02-002 : CT-02-006 discriminant

Variante A de la revue, **combinée** à la variante B : dans les trois tests, après la première livraison, la ligne métier est supprimée (`ExecuteDeleteAsync` sur `Invoices`, `MedicalRecords`, `Notifications`), la ligne `ProcessedIntegrationMessages` est vérifiée (« traitée » et expirant dans plus de 6 jours), le service est redémarré, le même `MessageId` est relivré, puis le test exige **0** ligne métier. Les tests sont renommés `Given_ServiceRestartedBetweenTwoDeliveries_When_SameMessageRedelivered_Then_NotReprocessed` (nom d'origine `…_Then_Single…`, devenu faux). XML des tests au présent ; recette (CT-02-006) et matrice mises à jour.

**Vérification demandée par la revue** (remplacer temporairement le store par `ProcessedMessageStoreInMemory`) : d'abord non exécutée (Docker indisponible), elle a ensuite été **faite sous WSL : les 3 tests échouent sur l'assertion métier**, voir « Vérifications après revue sous WSL ». Raisonnement initial : avec le store en mémoire, la ligne `ProcessedIntegrationMessages` n'existe pas (assertion B en échec) et, au redémarrage, le claim est perdu, le message est retraité et la ligne métier supprimée est recréée (assertion A en échec).

### REV-02-003 : garde d'environnement pour l'authentification

`AddKeycloakJwtAuthentication` prend désormais un paramètre `IHostEnvironment` (obligatoire, 2 appelants : `AddSharedApiDefaults` et le Gateway) : sans `Authentication:Authority`, le mode permissif n'est enregistré **qu'en `Development`** ; ailleurs, `InvalidOperationException("Authentication:Authority is required outside Development …")` au démarrage. Tests : `Given_NoAuthorityOutsideDevelopment_When_Registering_Then_Throws` (5 cas), `Given_NoAuthorityInDevelopment_When_EvaluatingPolicies_Then_AnonymousUserIsAllowed`, `Given_Authority_When_EvaluatingPolicy_Then_RoleRequired` (utilisateur sans rôle refusé, rôle attendu accepté), et deux tests de `AddSharedApiDefaults` (Production sans Authority : échec ; Development : démarrage). README mis à jour (« Development only »).

Décisions et écarts :

- **Development seulement** (consigne de l'utilisateur), alors que la revue proposait aussi `Testing` ou un indicateur `Authentication:Disabled`. Aucun indicateur n'est ajouté (pas dans le périmètre).
- **Conséquence sur les tests existants** : les 3 fabriques d'intégration des services (`BillingApiFactory`, `MedicalRecordsApiFactory`, `NotificationApiFactory`) utilisaient l'environnement `Testing` sans Authority ; elles passent à `Development` (effet : Swagger enregistré et page d'erreur détaillée, sans incidence sur les scénarios). **Non exécuté sous Windows** : à relancer sous WSL. Les tests unitaires `ApiDefaultsExtensionsTests` fixent `Authentication:Authority` (environnement Production par défaut) au lieu de dépendre du mode permissif.
- **Conséquence au déploiement** : tout service lancé hors Development sans `Authentication:Authority` (par exemple `Staging`, `Docker`) échoue maintenant au démarrage : c'est voulu. Le Gateway est concerné de la même façon.
- **Commit** : l'historique n'est pas réécrit (consigne de l'utilisateur). Le correctif d'origine reste dans `6710171` ; la garde sera commitée séparément (`fix(auth): …`). Écart 7 mis à jour ci-dessus.
- Non vérifié : démarrage local en `Development` sans Keycloak (création d'un patient par Swagger : 201) et démarrage en `Production` sans `Authority` (échec attendu) ; seuls les tests unitaires l'établissent.

### REV-02-004 : Billing et suppression logique

Choix retenu (le premier de la revue) : `InvoiceRepository.GetByAppointmentIdAsync` utilise `IgnoreQueryFilters()`, avec un commentaire en français de même sens que celui de MedicalRecords. Test `Given_SoftDeletedInvoice_When_GettingByAppointmentId_Then_Found` (rouge puis vert) et `Given_NoInvoiceForAppointment_When_GettingByAppointmentId_Then_NotFound`. Un `POST` Billing pour un rendez-vous dont la facture est supprimée logiquement renvoie donc `409 Duplicate` dès le pré-contrôle (comme avant, mais sans aller-retour). Choix commun documenté au catalogue §2.3 (« suppression logique »).

### REV-02-005 : contrainte API MedicalRecords et casse de `RecordType`

- Catalogue §2.3 : nouvelle contrainte métier MedicalRecords (un seul dossier `Registration` par patient, y compris par l'API, `409 Duplicate`), alignée sur Billing (choix unique : les index ignorent la suppression logique, les pré-contrôles aussi).
- **Casse** : ni le validateur ni le domaine ne normalisaient `RecordType`. Décision : le gestionnaire `CreateMedicalRecordCommandHandler` **normalise** le type « Registration » (insensible à la casse, espaces retirés) avant l'insertion ; les autres types restent inchangés. Tests : `Given_RecordTypeWithAnyCasing_When_Handling_Then_RegistrationTypeIsNormalized` (6 cas, 3 rouges avant correctif). **Limite** : les dossiers déjà saisis avec une autre casse avant l'itération 02 ne sont pas convertis (pas de migration de données) ; le type d'un dossier n'est pas modifiable par `Update` (le domaine ne l'expose pas), donc aucun autre chemin ne peut produire un `Registration` hors normalisation.

### REV-02-006 : horloge et nom de table du store

`ProcessedMessageTable` (nouveau, interne) lit le nom de table, le schéma et les colonnes dans le modèle EF (`FindEntityType`, `GetTableName`, `GetSchema`, `GetColumnName`), identifiants cités. Le SQL du store (claim, marquage, lecture) et de la purge les utilise ; la requête de claim utilise l'alias `t` pour la clause `WHERE`, qui ne dépend plus du nom qualifié. `HasBeenProcessedAsync` et la purge comparent avec `now()` (horloge de la base) ; `grep DateTime.UtcNow Messaging/ProcessedMessage*.cs` est vide. Les valeurs restent des paramètres : les seuls éléments interpolés sont des identifiants issus du modèle, d'où un `#pragma warning disable EF1002` commenté dans `ProcessedMessageStoreEfCore` et `ProcessedMessagePurgeHostedService`. Test d'intégration (non exécuté) `Given_TableMappedToAnotherSchemaAndName_When_ClaimMarkAndPurge_Then_StoreStillWorks` (schéma `idempotence`, table `SeenMessages`) ; le test de purge existant est inchangé.

### REV-02-007 : commentaires XML en français

Les trois lignes sont traduites (`IInvoiceRepository`, `AppointmentCompletedIntegrationEventHandler`, `NotificationDbContext`). Les commentaires que cette revue a elle-même modifiés ou créés sont en français (`ProcessedIntegrationMessage` entièrement traduit, `AuthenticationServiceExtensions`). Les autres lignes `///` anglaises restantes sont antérieures à l'itération et non modifiées.

### REV-02-008 : statuts, compteurs, descriptions

- `docs/realisation/README.md` et `planning/README.md` : statuts alignés sur « tâches 1 à 10 commitées ; revue 1 traitée ; reste : relance de l'intégration sous WSL, CT-02-007, runbook, CI ».
- Note : tableau de la tâche 10 corrigé (Shared 179, total 917, avec l'explication de l'écart de 3 tests) ; mesure après revue ci-dessous.
- Plan, Task 10 Step 1b : **décochée** (validation du runbook par l'utilisateur en attente).
- Catalogue §3.3 : `TryClaimAsync` / `RemoveClaimAsync`.
- XML des tests d'intégration Billing et MedicalRecords réécrits au présent (« Vérifie que … ») ; `grep -n "Aujourd'hui" Healthy.*/tests/*IntegrationTests/Consumers/*.cs` est vide. (Les « Aujourd'hui » des tests de l'itération 01 dans Shared ne sont pas concernés.)
- Recette et matrice : noms des tests CT-02-006 mis à jour, CT-02-006 « à rejouer sous WSL ».

### Vérifications après revue (poste Windows, 20/11/2026)

`dotnet build` : 0 avertissement, 0 erreur sur les 9 solutions. `dotnet test <slnx> --filter "Category!=Integration"` : **0 échec** partout. Shared **200** (51 / 28 / 14 / 107 ; 179 avant la revue, +21), Billing **101** (8 / 61 / 17 / 15), MedicalRecords **87** (4 / 45 / 17 / 21), Notification **47**, Gateway **11**, Appointment 208, Inventory 87, Patient 114, Staff 91 : **946** au total (917 avant la revue, +29, aucune baisse).

### Vérifications après revue sous WSL (20/11/2026)

**Intégration** (WSL avec Docker, copie `rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude .git` vers `~/hs-it`, `bash -l`, `dotnet test <projet IntegrationTests> --filter "Category=Integration"`) : Shared **38** réussis, Billing **5**, MedicalRecords **4**, Notification **10**. **0 échec, 57 tests** (52 avant la revue, +5 : 2 dans `ConsumerRetryAndDlqTests`, 3 dans `ProcessedMessageStoreEfCoreTests`). Le SQL réécrit du store (`INSERT … AS t … ON CONFLICT … WHERE`, `SqlQueryRaw<bool>`) est donc validé contre PostgreSQL. Les migrations `ProcessedMessageStatus` sont appliquées par `MigrateAsync` et les fabriques démarrent en `Development`.

**Vérification de REV-02-002** (copie séparée `~/hs-mut`, dépôt non modifié) : store en mémoire forcé (`IntegrationEventConsumerServiceCollectionExtensions` choisit `ProcessedMessageStoreInMemory` ; `WithProcessedMessageStore<ProcessedMessageStoreInMemory>` dans Billing). L'assertion sur la ligne `ProcessedIntegrationMessages` a été neutralisée, pour vérifier que l'assertion métier suffit à elle seule. Résultat : **les 3 tests CT-02-006 échouent** sur l'assertion métier (`invoices`, `records`, `notifications` attendus à 0) : le message est retraité après redémarrage. Les tests distinguent donc bien le store durable du store en mémoire.

**Mise en forme Markdown (20/11/2026, demande de l'utilisateur)** : avertissements markdownlint corrigés dans **les 42 fichiers `.md` suivis par git**, y compris ceux d'autres itérations. Le contenu n'est pas modifié, seule la mise en forme change.

- Contrôle : `npx markdownlint-cli2@0.14.0` avec les règles par défaut, **sauf MD013** (longueur de ligne). Cette règle est aussi désactivée par défaut dans l'extension VS Code markdownlint ; elle produirait 2 698 avertissements sur des paragraphes volontairement longs. Avant : 255 avertissements hors MD013. Après : **0**. Aucun fichier de configuration markdownlint n'est ajouté au dépôt.
- Correction automatique (`--fix`) : lignes vides autour des titres (MD022), des listes (MD032) et des blocs de code (MD031).
- Langage des blocs de code (MD040, 31 blocs) : `powershell` pour les commandes, y compris celles lancées par `wsl bash -lc` (elles sont saisies dans PowerShell, le shell du poste) ; `text` pour l'arborescence de `Healthy.Tools/Anomysation/README.md` ; `markdown` pour le modèle de revue de `.claude/agents/relecteur.md`.
- Titres en double (MD024) dans `implementation-notes/iteration-01.md` : « Livré » et « Sorties de test » complétés par « (Tasks 5 et 6) » ou « (Tasks 7 et 8) », comme les titres « Écarts au plan » voisins. Aucun lien ne pointait vers ces ancres.
- Texte en italique pris pour un titre (MD036) dans `planning/iteration-04` et `planning/iteration-05` : la mention « (À compléter …) » n'est plus en italique.
- Premier titre absent (MD041) dans `.claude/agents/relecteur.md` et `implementeur.md` : ajout d'un titre `# Relecteur` / `# Implémenteur` après l'en-tête YAML. Le prompt de l'agent ne change pas sur le fond.
- `revues/iteration-01-revue-4.md` (MD037) : la correction automatique retirait des espaces dans des extraits cités (« observé.**Réserve… »). Elle a été annulée : les `**` cités sont échappés (`\*\*`), le texte des citations est conservé et ne s'affiche plus en gras par erreur.
- Fins de ligne CRLF et encodage UTF-8 préservés dans les 42 fichiers.

## Clôture (20/11/2026)

- **Commits** (sur accord de l'utilisateur, branche `iteration/02_idempotence_consumers` poussée) : `3847e10`, `d8ef7ee`, `134abcb`, `6710171` (tâches 1 à 10), `dda4260` (mise en forme Markdown), `9617d20` (traitement de la revue 1). Le titre du commit `dda4260` contient des guillemets et un `-m` parasites (arguments mal interprétés par le shell) ; l'historique poussé n'est pas réécrit.
- **Validation locale** : 946 tests unitaires (Windows) et 57 tests d'intégration (WSL), 0 échec ; CT-02-006 vérifié contre le store en mémoire (REV-02-002).
- **CI** : **non exécutée**, aucune PR vers `develop` n'est ouverte à la date de clôture. Les 3 projets d'intégration sont dans le job `integration` de `ci.yml` ; le résultat sera constaté sur la PR.
- **Task 10 Step 1b** : `docs/RUNBOOKS.md` et le catalogue d'événements sont **validés par l'utilisateur** (20/11/2026).
- **Réserve acceptée par l'utilisateur (20/11/2026)** : CT-02-007 (parcours manuel Swagger Appointment, Billing, Notification) **non joué**. Les migrations `ProcessedMessageStatus` ne sont pas appliquées sur la base locale ; les tests d'intégration les appliquent par `MigrateAsync`.
- **Revue 1** : REV-02-001 à REV-02-008 traités dans `9617d20`, aucun écarté ; pas de seconde revue.
- **Limites connues** (catalogue §3.3) : si `MarkProcessedAsync` échoue après un gestionnaire réussi, le message est retraité au bout de 5 min (la clé métier évite le double effet) ; pendant 24 h au plus après la migration, un ancien claim abandonné peut encore être acquitté sans traitement ; la garde d'authentification (REV-02-003) n'est vérifiée que par des tests unitaires.

### Décision de sortie (état final)

| # | Condition | État |
| --- | --- | --- |
| 1 | Tâches 1 à 10 réalisées, diff relu et commité sur accord | Fait (`134abcb`, `6710171`, `9617d20`) |
| 2 | Revue 1 soldée | Fait (REV-02-001 à 008 corrigés) |
| 3 | Tests unitaires et d'intégration verts | Fait en local (946 + 57) ; CI non exécutée |
| 4 | Runbook et catalogue validés | Fait (20/11/2026) |
| 5 | CT-02-007 joué ou réserve acceptée | Réserve acceptée (20/11/2026), non joué |
| 6 | PR vers `develop` et CI verte | **Non fait** : à ouvrir par l'utilisateur |

**L'itération 02 est close** sur décision de l'utilisateur (20/11/2026), avec réserves : CT-02-007 non joué, CI non exécutée, branche non fusionnée dans `develop`.

**Mise à jour du 01/12/2026 (bilan final, itération 08)** : conditions 3 et 6 levées. La branche a été fusionnée dans `develop` par la PR #5 (`302d7b1`, 20/11/2026) ; les tests de l'itération sont exécutés par les jobs `backend` et `integration` de chaque PR suivante, dont les CI sont vertes (PR #7 et PR de l'itération 08, constats de l'utilisateur du 01/12/2026). Seule la réserve CT-02-007 (non joué) demeure.
