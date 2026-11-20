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
| D4 | `TryClaimAsync` en `INSERT … ON CONFLICT ("MessageId") DO UPDATE … WHERE "ExpiresAtUtc" < now()` ; purge horaire ; deux durées : claim « en cours » 5 min (`ProcessedMessages:ClaimTtlMinutes`), message « traité » 7 jours (`ProcessedMessages:ProcessedTtlDays`) | Un claim abandonné redevient vite réclamable ; l'historique reste borné (7.4). **Validée par l'utilisateur** |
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

## Points à valider par l'utilisateur au point d'arrêt 1

- **D7 (révisée)**, **D8** et **D9** (voir tableau ci-dessus).
- Le **contrat** `docs/events/catalogue-evenements.md` (§2.3, §3.2, §3.3, §5, y compris la contrainte « une facture par rendez-vous », D6).
- Validé le 20/11/2026 : contrat, D7 (révisée), D8, D9, correctif des migrations Billing, écarts sur les tests verts d'emblée (CT-02-001, CT-02-006 Billing) et sur CT-02-005 sans cas Notification.
