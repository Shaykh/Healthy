# Iteration 02 - Idempotence des consommateurs

**Goal:** Un événement livré plusieurs fois ne produit qu'un seul effet métier, dans tous les services consommateurs, et un échec métier n'est jamais acquitté silencieusement.
**Architecture:** Idempotence à deux niveaux : (1) claim par `MessageId` dans un store **durable** partout ; (2) clé d'unicité métier en base, dernier rempart. Les échecs définitifs vont directement en DLQ.
**Tech Stack:** .NET 10, EF Core 10 / Npgsql, Testcontainers, `WebApplicationFactory`.
**Reference executable:** `Healthy.Billing/`, `Healthy.MedicalRecords/`, `Healthy.Notification/`, `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/` ; contrats : `docs/events/catalogue-evenements.md`, `docs/PLAN_DE_TRAVAIL.md` § chantiers 2 et 7.

## Analyse de l'itération 01

L'itération 01 livre :

- un `MessageId` stable (Id d'outbox) ;
- les publisher confirms ;
- le retry différé avec `x-retry-count` ;
- la libération du claim avant DLQ ;
- le bail sur l'outbox.

Point de départ : le claim reste en mémoire pour MedicalRecords et Notification, et les handlers ne sont pas idempotents au niveau métier.

**État constaté** (source : `docs/realisation/implementation-notes/iteration-01.md`, clôturée le 20/11/2026, PR #3 et #4 fusionnées) :

- Seul Billing utilise le store durable (`WithProcessedMessageStore<ProcessedMessageStoreEfCore>`) ; MedicalRecords et Notification retombent sur le store en mémoire.
- `ProcessedMessageStoreEfCore` est synchrone (`SaveChanges()`), détecte le doublon par recherche de texte (`IsDuplicateKey`) et fixe un TTL unique de 24 h.
- Les handlers attrapent les échecs d'écriture et laissent acquitter : le retry différé et la DLQ ne jouent que pour une exception ou un message illisible (limite « Échecs de gestionnaire silencieux »).
- Ordre non garanti entre files et entre instances : les consommateurs ne doivent pas en dépendre.
- Le job CI `integration` n'exécute que `Healthy.Shared.Infrastructure.IntegrationTests`.
- Baseline de tests à reprendre en début d'itération : 816 tests unitaires verts (iteration 01).

## Objectif

Corriger 2.1 à 2.5, ainsi que la dette 7.2 à 7.4 du store EF (même code), et couvrir les flux consommateurs par des tests d'intégration (5.B.7, 5.B.8).

## Périmètre

**Inclus :**

- Billing, MedicalRecords, Notification ;
- `IProcessedMessageStore` asynchrone ;
- exception d'échec définitif ;
- index uniques et migrations ;
- projets de tests d'intégration des 3 services consommateurs.

**Exclus :**

- tests d'API (CRUD, droits) des autres services (itération 03) ;
- nouveaux consommateurs.

### Choix de cadrage

| ID | Décision | Justification |
| --- | --- | --- |
| D1 | Clé d'idempotence métier = **`EventId`** de l'`IntegrationEvent` (stable : il est sérialisé dans le payload de l'outbox), ou une clé naturelle quand elle existe (`AppointmentId` pour Billing, `PatientId` + type `Registration` pour MedicalRecords) | Résiste même à un claim perdu (purge, TTL) |
| D2 | `IProcessedMessageStore` devient asynchrone (`TryClaimAsync`, `MarkProcessedAsync`, `RemoveClaimAsync`) | Supprime les appels BDD synchrones dans le consommateur (7.2) |
| D3 | Détection de doublon par `PostgresException { SqlState: "23505" }` | Remplace la recherche de texte fragile (7.3) |
| D4 | `TryClaimAsync` fait un `INSERT … ON CONFLICT ("MessageId") DO UPDATE SET … WHERE "ExpiresAtUtc" < now()` ; une purge horaire supprime les lignes expirées (`ProcessedMessagePurgeHostedService`). **Deux durées** : claim « en cours » = 5 min (`ProcessedMessages:ClaimTtlMinutes`), message « traité » = 7 jours (`ProcessedMessages:ProcessedTtlDays`) ; `MarkProcessedAsync` prolonge l'expiration à la valeur « traité ». Le TTL unique actuel de 24 h disparaît. | Un claim abandonné redevient vite réclamable ; l'historique reste borné (7.4) ; la clé métier (D1) couvre au-delà de 7 jours. **Validé par l'utilisateur** |
| D5 | Nouvelle `PermanentIntegrationEventException` : le consommateur l'envoie directement en DLQ, sans retry. Les handlers la lèvent **uniquement pour un `Result` en échec dont `Error.Code == "Validation"`** (payload jamais guérissable ; il n'existe pas d'enum de type d'erreur, le classement se fait sur `Error.Code`). Un `Result` NotFound **reste une exception ordinaire** (retry différé puis DLQ à l'épuisement) : il peut être transitoire, l'ordre des événements entre files n'étant pas garanti. Seul le code `Duplicate` (D9) est traité comme un succès ; tout autre code (`NotFound`, `Conflict`, `Internal`, …) lève une exception ordinaire. | 2.4 : distinguer définitif et transitoire. **Validé par l'utilisateur** (écart au texte initial : NotFound n'est plus définitif) |
| D6 | Billing : index unique filtré sur `AppointmentId IS NOT NULL` (tous statuts), à la place de `IX_Invoices_AppointmentId_Draft_Unique` | 2.3 : aujourd'hui l'unicité ne porte que sur les brouillons (`Status = 0`), donc un brouillon émis puis un événement rejoué donnent un second brouillon. **Validé par l'utilisateur** : une seule facture par rendez-vous, y compris pour les créations via l'API (conséquence consignée dans la note et le catalogue) |
| D7 | Le store durable est enregistré **par défaut** par `AddIntegrationEventConsumer` dès que `IProcessedMessageStoreDbContext` est **enregistré dans le conteneur** avant l'appel (détection sur la `IServiceCollection`, le type du DbContext n'étant pas connu de Shared). S'il est absent, `AddIntegrationEventConsumer` lève une `InvalidOperationException` au démarrage ; le store en mémoire n'est utilisé que sur demande explicite (`WithProcessedMessageStore<ProcessedMessageStoreInMemory>()`, réservé aux tests) | Évite qu'un nouveau consommateur oublie le store durable, sans retour silencieux au store en mémoire |
| D8 | Une violation d'unicité (`SqlState == "23505"`) n'est jamais propagée en `DbUpdateException` au handler d'intégration. Emplacement de la conversion : (a) **Notification** : `NotificationRepository.AddAsync` enregistre lui-même et renvoie l'`Error` ; (b) **Billing et MedicalRecords** : l'enregistrement passe par `IUnitOfWork.SaveChangesAsync` (signature `Task`, partagée par les 7 services, **inchangée**) ; l'implémentation `BillingUnitOfWork` / `MedicalRecordUnitOfWork` traduit `23505` en `UniqueConstraintViolationException` (nouvelle, `Healthy.Shared.Application/Common`, porte `ConstraintName`), que `CreateInvoiceCommandHandler` et `CreateMedicalRecordCommandHandler` interceptent pour renvoyer l'`Error`. Les autres `DbUpdateException` ne sont **pas** converties en Conflict (elles remontent ou deviennent une erreur `Internal`) | Le handler traite le doublon concurrent (check-then-insert) sans dépendre d'une exception d'infrastructure ; la couche Application ne référence pas Npgsql ; `IUnitOfWork` reste stable |
| D9 | Nouveau code d'erreur **`Duplicate`** (`Error.Duplicate(message)`, Shared.Domain, mappé en HTTP 409 dans `ErrorResultExtensions`), réservé à l'effet d'idempotence déjà présent : pré-contrôle par clé métier positif, ou `23505` sur **l'index d'idempotence** (`IX_Invoices_AppointmentId_Unique`, `IX_MedicalRecords_PatientId_Registration_Unique`, `IX_Notifications_SourceEventId_TargetId_Type_Unique`, reconnus par `ConstraintName`). Seul `Duplicate` est traité comme un succès par les handlers d'intégration ; un `Conflict` (ex. collision de numéro de facture, `CreateInvoiceCommandHandler` ligne 37) est un **échec transitoire** (exception ordinaire → retry) | Un `Conflict` n'est pas toujours un doublon : le traiter comme un succès ferait perdre une facture en cas de collision de numéro |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Store durable asynchrone | `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/ProcessedMessageStoreEfCore.cs`, `IProcessedMessageStore.cs`, `ProcessedMessagePurgeHostedService.cs` | D2 à D4 |
| Échec définitif | `Healthy.Shared/src/Healthy.Shared.Application/Common/PermanentIntegrationEventException.cs`, consommateur | D5 |
| Doublon et violation d'unicité | `Error.Duplicate` (`Healthy.Shared.Domain/Common/Error.cs`), mappage 409 (`Healthy.Shared.Web/ErrorResultExtensions.cs`), `Healthy.Shared.Application/Common/UniqueConstraintViolationException.cs` | D8, D9 |
| Billing idempotent | handler `AppointmentCompleted`, `CreateInvoiceCommandHandler`, `BillingUnitOfWork`, `IInvoiceRepository`, `InvoiceConfiguration`, migration `InvoiceAppointmentIdUnique` | D6, D8, D9 |
| MedicalRecords idempotent | handler `PatientCreated`, repository, configuration, migrations `RegistrationRecordUnique` et `AddProcessedIntegrationMessages` | 2.1, 2.2 |
| Notification idempotent | 8 handlers, entité `Notification` (+ `SourceEventId`), migrations | 2.2, 2.5 |
| Tests d'intégration | `Healthy.{Billing,MedicalRecords,Notification}/tests/Healthy.<S>.IntegrationTests/` | Double livraison, échec définitif, flux de bout en bout côté consommateur |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 02

- [x] **Step 1:** `docs/realisation/implementation-notes/iteration-02.md` (base, D1-D9, état constaté de l'itération 01, baseline de tests) et section dans `docs/realisation/README.md`. Statut « en cours » dans `planning/README.md`.

### Task 2: Rédiger le cahier de recette

**Files:** Create `docs/realisation/recette/iteration-02.md` ; Modify `matrice-tracabilite.md`

- [x] **Step 1:** Cas de test :

  | CT | Cas | Type |
  | --- | --- | --- |
  | CT-02-001 | `appointment.completed` livré 2 fois avec deux MessageId différents → 1 facture | Auto |
  | CT-02-002 | Facture émise puis événement rejoué → pas de nouveau brouillon | Auto |
  | CT-02-003 | `patient.created` livré 2 fois → 1 dossier « Registration » | Auto |
  | CT-02-004 | Notification : chaque événement livré 2 fois → 1 notification | Auto |
  | CT-02-005 | Échec de validation du handler → DLQ directe, sans retry | Auto |
  | CT-02-006 | Redémarrage du service entre deux livraisons → pas de doublon (store durable) | Auto |
  | CT-02-007 | Parcours réel : terminer un rendez-vous dans Swagger Appointment → brouillon visible dans Billing et notification créée | Manuel |

### Task 3: Mettre à jour le contrat

**Files:** Modify `docs/events/catalogue-evenements.md`

- [x] **Step 1:** Pour chaque abonnement :
  - clé d'idempotence métier (D1) ;
  - comportement en cas d'échec définitif ou transitoire ;
  - type de store (durable).
- [x] **Step 2:** Documenter aussi D5 (Validation seul définitif, NotFound réessayé), D9 (seul `Duplicate` vaut succès, `Conflict` réessayé) et la contrainte D6 (une facture par rendez-vous) dans le catalogue.
- [x] **Step 3:** Validation par l'utilisateur (**point d'arrêt**).

### Task 4: Créer les projets de tests d'intégration des 3 services et écrire les tests rouges

**Files:**

- Create: `Healthy.<S>/tests/Healthy.<S>.IntegrationTests/` pour Billing, MedicalRecords, Notification. Chaque projet référence `Healthy.Shared.Testing` et `Microsoft.AspNetCore.Mvc.Testing`.
- Create: `.../<S>ApiFactory.cs` : `WebApplicationFactory<Program>` qui remplace `ConnectionStrings:DefaultConnection` et `ConnectionStrings:RabbitMQ` par ceux des fixtures, **et `RabbitMQ:ExchangeName` par un exchange unique issu de `MessagingTestNames`** (lu par le consommateur, `RabbitMQIntegrationEventConsumerHost` ligne 61), applique les migrations EF au démarrage du test et désactive le rate limiting.
- Modify: `Healthy.<S>/src/Healthy.<S>.Api/Program.cs` : ajouter `public partial class Program;` si nécessaire.
- Modify: `Healthy.<S>/Healthy.<S>.slnx`

- [x] **Step 1:** Factories et collection de fixtures.
- [x] **Step 2:** Tests rouges CT-02-001 à CT-02-006.
  - Publication brute sur **l'exchange de test** configuré par la factory (jamais `healthy.exchange`, CLAUDE.md) avec `RabbitMqTestClient.PublishRawAsync` (deux MessageId différents, même payload, donc même `EventId`).
  - Attente active (timeout 15 s), puis assertion en base via le DbContext du service.
- [x] **Step 3:** Ajouter les 3 projets de tests d'intégration au job `integration` de `.github/workflows/ci.yml` (même étape que celle de Shared : `dotnet test <projet> --filter "Category=Integration"` avec un `--logger trx` distinct par projet). Obligatoire dans cette itération (CLAUDE.md).
- [x] **Step 4: Vérifier** (Docker n'existe que sous WSL : copier le dépôt hors de `/mnt/c` sans `bin`/`obj`, puis lancer sous WSL)
  Run (dans `~/hs-it`, après `rsync -a --exclude bin --exclude obj`) :

  ```powershell
  wsl bash -lc 'cd ~/hs-it && dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category=Integration"'
  wsl bash -lc 'cd ~/hs-it && dotnet test Healthy.MedicalRecords/Healthy.MedicalRecords.slnx --filter "Category=Integration"'
  wsl bash -lc 'cd ~/hs-it && dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category=Integration"'
  ```

  Expected: les tests de doublon et d'échec définitif sont rouges ; consigner les sorties dans la note.

### Task 5: Store durable asynchrone et purge (D2 à D4, 7.2 à 7.4)

**Files:** Modify `IProcessedMessageStore.cs`, `ProcessedMessageStoreEfCore.cs`, `ProcessedMessageStoreInMemory.cs`, `RabbitMQIntegrationEventConsumerHost.cs`, `IntegrationEventConsumerServiceCollectionExtensions.cs` ; Create `ProcessedMessagePurgeHostedService.cs` ; tests Shared associés

- [x] **Step 1:** Interface asynchrone ; adapter les deux implémentations et le consommateur.
- [x] **Step 2:** `TryClaimAsync` en SQL `ON CONFLICT` (D4) ; `IsDuplicateKey` remplacé par `SqlState == "23505"`.
- [x] **Step 3:** Purge horaire des lignes `ExpiresAtUtc < now()`. Ajouter les options `ProcessedMessages:PurgeIntervalMinutes`, `ClaimTtlMinutes` (5) et `ProcessedTtlDays` (7) (D4) ; enregistrer le service de purge dans `AddIntegrationEventConsumer`.
- [x] **Step 4:** Test 5.B.7 dans `Healthy.Shared.Infrastructure.IntegrationTests` : claim concurrent depuis 10 tâches → un seul `true` ; claim expiré → réclamable ; `MarkProcessedAsync` prolonge l'expiration à la durée « traité ». Exécution sous WSL (voir « Particularités » de CLAUDE.md).
- [x] **Step 5:** Enregistrement par défaut du store durable (D7) : détection de `IProcessedMessageStoreDbContext` dans la `IServiceCollection`, `InvalidOperationException` au démarrage s'il est absent et qu'aucun store n'est demandé explicitement. Tests unitaires : enregistré → `ProcessedMessageStoreEfCore` ; absent → exception ; `WithProcessedMessageStore<ProcessedMessageStoreInMemory>()` explicite → store en mémoire.
- [x] **Step 6: Vérifier** : `dotnet test Healthy.Shared/Healthy.Shared.slnx` → vert.

### Task 6: Échec définitif (D5, 2.4)

**Files:** Create `PermanentIntegrationEventException.cs`, `UniqueConstraintViolationException.cs` ; Modify `Error.cs` (+ `Duplicate`), `ErrorResultExtensions.cs` (`Duplicate` → 409), le consommateur, `BillingUnitOfWork.cs`, `MedicalRecordUnitOfWork.cs`, `CreateInvoiceCommandHandler.cs`, `CreateMedicalRecordCommandHandler.cs`, `NotificationRepository.cs` ; Modify les handlers Billing (×2), MedicalRecords (×1), Notification (×8)

- [x] **Step 1:** Dans le consommateur, intercepter `PermanentIntegrationEventException` : libérer le claim, envoyer directement en `<file>.dlq` avec `x-last-error`, puis acquitter.
- [x] **Step 2:** Dans chaque handler, classement sur `Error.Code` : `Validation` → lever `PermanentIntegrationEventException` ; `Duplicate` (D9) → journaliser en Information et sortir ; tout autre code (`NotFound`, `Conflict`, `Internal`, …) → lever une exception ordinaire (retry différé puis DLQ). Passer les handlers Billing en une seule passe avec la Task 7 (même fichier `AppointmentCompleted`).
- [x] **Step 3:** Conversion `23505` (D8, D9), avec d'abord un test rouge de course concurrente par service (deux insertions simultanées → une seule ligne, aucune exception, le perdant reçoit `Duplicate`) :
  - `Error.Duplicate` et son mappage 409 ; `UniqueConstraintViolationException(ConstraintName)` ;
  - `BillingUnitOfWork` / `MedicalRecordUnitOfWork` : `DbUpdateException` dont l'inner est `PostgresException { SqlState: "23505" }` → `UniqueConstraintViolationException` ; les autres exceptions remontent telles quelles ;
  - `CreateInvoiceCommandHandler` / `CreateMedicalRecordCommandHandler` : interceptent `UniqueConstraintViolationException` ; index d'idempotence → `Error.Duplicate`, autre contrainte (ex. numéro de facture) → `Error.Conflict` ;
  - `NotificationRepository.AddAsync` : `23505` sur l'index d'idempotence → `Error.Duplicate` ; **toute autre `DbUpdateException` n'est plus convertie en Conflict** (→ erreur `Internal`, donc réessayée). Test rouge : une `DbUpdateException` non `23505` ne donne pas `Conflict`. *(Test de course Notification reporté à la tâche 9 : sans `SourceEventId` ni index d'idempotence, aucune course ne peut produire `Duplicate` ; la conversion est couverte par les tests unitaires du repository. Voir la note.)*
- [x] **Step 4:** Tests unitaires des handlers mis à jour (le comportement attendu change). **Lister dans la note chaque test modifié avec sa justification** (règle 5 de CLAUDE.md : aucun test affaibli sans justification écrite).

### Task 7: Billing idempotent (2.3, D6)

**Files:**

- Modify: `Healthy.Billing/src/Healthy.Billing.Domain/Repositories/IInvoiceRepository.cs` (+ `GetByAppointmentIdAsync`)
- Modify: `.../Persistence/Repositories/InvoiceRepository.cs`
- Modify: `.../Persistence/Configurations/InvoiceConfiguration.cs` (remplace `IX_Invoices_AppointmentId_Draft_Unique` par `IX_Invoices_AppointmentId_Unique`, filtre `"AppointmentId" IS NOT NULL`)
- Modify: `.../Application/IntegrationEvents/AppointmentCompletedIntegrationEventHandler.cs`
- Modify: `.../Application/Commands/CreateInvoice/CreateInvoiceCommandHandler.cs` (pré-contrôle ligne 25, aujourd'hui limité aux brouillons)
- Create: migration `InvoiceAppointmentIdUnique`

- [x] **Step 1:** Le handler **et `CreateInvoiceCommandHandler`** (création via l'API, D6) cherchent une facture liée à l'`AppointmentId`, **quel que soit son statut** (`GetByAppointmentIdAsync`). Si elle existe, la commande renvoie `Error.Duplicate` (409 côté API, succès côté handler d'intégration).
- [x] **Step 2:** **Avant d'écrire la migration**, exécuter sur la base locale le contrôle de doublons (`SELECT "AppointmentId", count(*) … HAVING count(*) > 1`) et consigner le résultat. En présence de doublons, **s'arrêter** et faire arbitrer l'utilisateur (une migration ne peut pas demander d'arbitrage). Sinon, créer la migration avec l'index. Documenter dans le runbook le même contrôle pour les autres environnements.
- [x] **Step 3:** Le handler `AppointmentCancelled` reste limité aux brouillons (comportement inchangé, test existant conservé).

### Task 8: MedicalRecords idempotent et store durable (2.1, 2.2)

**Files:** handler `PatientCreatedIntegrationEventHandler.cs`, `IMedicalRecordRepository.cs`, `MedicalRecordRepository.cs`, `MedicalRecordConfiguration.cs`, `MedicalRecordDbContext.cs` (implémente `IProcessedMessageStoreDbContext`), `Infrastructure/DependencyInjection.cs` ; migrations `RegistrationRecordUnique` et `AddProcessedIntegrationMessages`

- [x] **Step 1:** `ExistsRegistrationForPatientAsync(patientId)` ; le handler sort si le dossier existe.
- [x] **Step 2:** Index unique filtré `IX_MedicalRecords_PatientId_Registration_Unique` sur `("PatientId") WHERE "RecordType" = 'Registration'`, avec contrôle préalable des doublons exécuté avant la migration, comme en Task 7 (Step 2).
- [x] **Step 3:** Table `ProcessedIntegrationMessages` et store durable.

### Task 9: Notification idempotent et store durable (2.2, 2.5)

**Files:** entité `Notification` (Domain), configuration EF, 8 handlers d'intégration, `NotificationDbContext`, `Infrastructure/DependencyInjection.cs` ; migrations `AddNotificationSourceEventId` et `AddProcessedIntegrationMessages`

- [x] **Step 1:** Ajouter `SourceEventId` (Guid, nullable pour l'historique) ; index unique `IX_Notifications_SourceEventId_TargetId_Type_Unique` sur `(SourceEventId, TargetId, Type)` filtré sur `SourceEventId IS NOT NULL`.
- [x] **Step 2:** Chaque handler renseigne `SourceEventId = integrationEvent.EventId` et traite `Duplicate` comme un succès (D9) ; tout autre échec lève une exception.
- [x] **Step 3:** Store durable.

### Task 10: Valider, jouer la recette et clôturer

- [x] **Step 1:** Exécuter toutes les solutions. Unitaires (PowerShell, sans Docker) :

  ```powershell
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
  ```

  Intégration : sous WSL, solution par solution (Shared, Billing, MedicalRecords, Notification), comme en Task 4 Step 4. Expected: 0 échec ; le nombre de tests unitaires ne baisse pas sous la baseline de la note, sauf justification écrite.
- [x] **Step 1b:** Mettre à jour `docs/RUNBOOKS.md` : rejeu depuis la DLQ des échecs définitifs, contrôle de doublons avant les migrations d'index, options `ProcessedMessages:*`. Validation par l'utilisateur. *(Validé le 20/11/2026.)*
- [ ] **Step 2:** Appliquer les migrations en local et jouer CT-02-007. *(Migrations appliquées ; CT-02-007 non joué, réserve acceptée le 20/11/2026.)*
- [x] **Step 3:** Campagne, matrice, note (état constaté, limites, décision), statuts dans `planning/README.md` et `docs/PLAN_DE_TRAVAIL.md` (2.x, 5.B.7, 5.B.8, 7.2 à 7.4).

## Dépendances

Itération 01 close (`MessageId` stable, claim libéré avant DLQ).

## Critères d'acceptation

- [x] Deux livraisons du même événement → un seul effet métier, quel que soit le `MessageId` (CT-02-001 à 004).
- [x] Un échec de validation va en DLQ sans retry ; un échec transitoire (dont NotFound et Conflict) est réessayé (CT-02-005) ; seul `Duplicate` est acquitté comme un succès.
- [x] Les trois consommateurs utilisent le store durable (`git grep ProcessedMessageStoreInMemory -- "*/src/*"` limité à Shared).
- [x] Aucun appel synchrone à `SaveChanges` ni à `TryClaim(` / `MarkProcessed(` / `RemoveClaim(` dans `Messaging/`.
- [x] Les 3 projets d'intégration sont dans `ci.yml` (job `integration`) et dans leur `.slnx`.

## Tests et validations

```powershell
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s }
git grep -nE "SaveChanges\(\)|\.(TryClaim|MarkProcessed|RemoveClaim)\(" -- "Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/*"   # attendu : vide
```

(Les tests d'intégration s'exécutent sous WSL : voir Task 4 Step 4.)

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Doublons déjà présents en base | Échec de création des index uniques | Contrôle SQL **exécuté avant d'écrire la migration** (Task 7 Step 2, Task 8 Step 2), arrêt et arbitrage utilisateur en cas de doublon ; même contrôle documenté dans le runbook pour les autres environnements |
| Code `Duplicate` ajouté à `Error` (D9) | Un appelant qui teste `Code == "Conflict"` ne reconnaît plus le doublon de facture | Mappé en 409 comme `Conflict` ; `git grep '"Conflict"'` vérifié lors de la Task 6 |
| Changement de comportement des handlers (exception au lieu d'un simple log) | Messages en DLQ jusque-là ignorés | Visible et voulu ; runbook à jour |
| Interface du store modifiée (asynchrone) | Implémentations externes cassées | Aucune hors du dépôt |
| Unicité Billing sur tous statuts (D6) | Impossible de créer une seconde facture (avoir, refacturation) pour un même rendez-vous | Décision validée ; consignée dans la note et le catalogue ; à rouvrir si le besoin métier apparaît |
| NotFound réessayé (D5) | Un NotFound réellement définitif consomme les retries avant la DLQ | Délai borné par `MaxRetryCount` et `RetryDelays` ; acceptable face au désordre des événements |
| Claim de 5 min inférieur à la durée d'un traitement | Un second consommateur reprend un claim expiré | La clé métier (D1) et l'index unique empêchent le double effet ; traitements actuels de l'ordre de la seconde |

## Décision de sortie

Clôture quand :

- les CT sont OK ;
- les migrations sont appliquées ;
- le catalogue est à jour.

L'itération 05 (décorateurs) pourra réécrire ces handlers sans changer leur comportement, qui sera alors couvert par les tests d'intégration.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 4** (contrat validé, tests rouges, CI mise à jour). D4, D5 et D6 sont déjà tranchés (voir « Choix de cadrage ») ; le contrat doit les refléter. **D7 (révisé), D8 (emplacement de la conversion) et D9 (code `Duplicate`) sont à valider à ce point d'arrêt.**
- **Point d'arrêt 2 : tâches 5 et 6** (Shared).
- **Point d'arrêt 3 : tâches 7 à 10** (services, recette).
