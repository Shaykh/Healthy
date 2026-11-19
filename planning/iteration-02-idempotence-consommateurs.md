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

*(À compléter avec l'état constaté réel de l'itération 01.)*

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
| D4 | `TryClaimAsync` fait un `INSERT … ON CONFLICT ("MessageId") DO UPDATE SET … WHERE "ExpiresAtUtc" < now()` ; une purge horaire supprime les lignes expirées (`ProcessedMessagePurgeHostedService`) | Un claim expiré redevient réclamable ; table bornée (7.4) |
| D5 | Nouvelle `PermanentIntegrationEventException` : le consommateur l'envoie directement en DLQ, sans retry. Les handlers la lèvent pour un `Result` en échec de type Validation ou NotFound. Un conflit d'unicité (doublon) est traité comme un succès. | 2.4 : distinguer définitif et transitoire |
| D6 | Billing : index unique filtré sur `AppointmentId IS NOT NULL` (tous statuts), à la place de `IX_Invoices_AppointmentId_Draft_Unique` | 2.3 : aujourd'hui l'unicité ne porte que sur les brouillons (`Status = 0`), donc un brouillon émis puis un événement rejoué donnent un second brouillon |
| D7 | Le store durable est enregistré **par défaut** par `AddIntegrationEventConsumer` dès que le DbContext implémente `IProcessedMessageStoreDbContext` ; le store en mémoire reste disponible pour les tests uniquement | Évite qu'un nouveau consommateur oublie le store durable |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Store durable asynchrone | `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/ProcessedMessageStoreEfCore.cs`, `IProcessedMessageStore.cs`, `ProcessedMessagePurgeHostedService.cs` | D2 à D4 |
| Échec définitif | `Healthy.Shared/src/Healthy.Shared.Application/Common/PermanentIntegrationEventException.cs`, consommateur | D5 |
| Billing idempotent | handler `AppointmentCompleted`, `IInvoiceRepository`, `InvoiceConfiguration`, migration `InvoiceAppointmentIdUnique` | D6 |
| MedicalRecords idempotent | handler `PatientCreated`, repository, configuration, migrations `RegistrationRecordUnique` et `AddProcessedIntegrationMessages` | 2.1, 2.2 |
| Notification idempotent | 8 handlers, entité `Notification` (+ `SourceEventId`), migrations | 2.2, 2.5 |
| Tests d'intégration | `Healthy.{Billing,MedicalRecords,Notification}/tests/Healthy.<S>.IntegrationTests/` | Double livraison, échec définitif, flux de bout en bout côté consommateur |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 02

- [ ] **Step 1:** `docs/realisation/implementation-notes/iteration-02.md` (base, D1-D7) et section dans `docs/realisation/README.md`.

### Task 2: Rédiger le cahier de recette

**Files:** Create `docs/realisation/recette/iteration-02.md` ; Modify `matrice-tracabilite.md`

- [ ] **Step 1:** Cas de test :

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

- [ ] **Step 1:** Pour chaque abonnement :
  - clé d'idempotence métier (D1) ;
  - comportement en cas d'échec définitif ou transitoire ;
  - type de store (durable).
- [ ] **Step 2:** Validation par l'utilisateur (**point d'arrêt**).

### Task 4: Créer les projets de tests d'intégration des 3 services et écrire les tests rouges

**Files:**
- Create: `Healthy.<S>/tests/Healthy.<S>.IntegrationTests/` pour Billing, MedicalRecords, Notification. Chaque projet référence `Healthy.Shared.Testing` et `Microsoft.AspNetCore.Mvc.Testing`.
- Create: `.../<S>ApiFactory.cs` : `WebApplicationFactory<Program>` qui remplace `ConnectionStrings:DefaultConnection` et `ConnectionStrings:RabbitMQ` par ceux des fixtures, applique les migrations EF au démarrage du test et désactive le rate limiting.
- Modify: `Healthy.<S>/src/Healthy.<S>.Api/Program.cs` : ajouter `public partial class Program;` si nécessaire.
- Modify: `Healthy.<S>/Healthy.<S>.slnx`

- [ ] **Step 1:** Factories et collection de fixtures.
- [ ] **Step 2:** Tests rouges CT-02-001 à CT-02-006.
  - Publication brute sur `healthy.exchange` avec `RabbitMqTestClient.PublishRawAsync` (deux MessageId différents, même payload).
  - Attente active (timeout 15 s), puis assertion en base via le DbContext du service.
- [ ] **Step 3: Vérifier**
  Run:
  ```
  dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category=Integration"
  dotnet test Healthy.MedicalRecords/Healthy.MedicalRecords.slnx --filter "Category=Integration"
  dotnet test Healthy.Notification/Healthy.Notification.slnx --filter "Category=Integration"
  ```
  Expected: les tests de doublon et d'échec définitif sont rouges ; consigner les sorties.

### Task 5: Store durable asynchrone et purge (D2 à D4, 7.2 à 7.4)

**Files:** Modify `IProcessedMessageStore.cs`, `ProcessedMessageStoreEfCore.cs`, `ProcessedMessageStoreInMemory.cs`, `RabbitMQIntegrationEventConsumerHost.cs`, `IntegrationEventConsumerServiceCollectionExtensions.cs` ; Create `ProcessedMessagePurgeHostedService.cs` ; tests Shared associés

- [ ] **Step 1:** Interface asynchrone ; adapter les deux implémentations et le consommateur.
- [ ] **Step 2:** `TryClaimAsync` en SQL `ON CONFLICT` (D4) ; `IsDuplicateKey` remplacé par `SqlState == "23505"`.
- [ ] **Step 3:** Purge horaire des lignes `ExpiresAtUtc < now()`. Ajouter l'option `ProcessedMessages:PurgeIntervalMinutes`.
- [ ] **Step 4:** Test 5.B.7 dans `Healthy.Shared.Infrastructure.IntegrationTests` : claim concurrent depuis 10 tâches → un seul `true` ; claim expiré → réclamable.
- [ ] **Step 5:** Enregistrement par défaut du store durable (D7).
- [ ] **Step 6: Vérifier** : `dotnet test Healthy.Shared/Healthy.Shared.slnx` → vert.

### Task 6: Échec définitif (D5, 2.4)

**Files:** Create `PermanentIntegrationEventException.cs` ; Modify le consommateur ; Modify les handlers Billing (×2), MedicalRecords (×1), Notification (×8)

- [ ] **Step 1:** Dans le consommateur, intercepter `PermanentIntegrationEventException` : libérer le claim, envoyer directement en `<file>.dlq` avec `x-last-error`, puis acquitter.
- [ ] **Step 2:** Dans chaque handler : `Result` en échec de type Validation ou NotFound → lever l'exception ; Conflict (doublon) → journaliser en Information et sortir.
- [ ] **Step 3:** Tests unitaires des handlers mis à jour (le comportement attendu change : documenter dans la note).

### Task 7: Billing idempotent (2.3, D6)

**Files:**
- Modify: `Healthy.Billing/src/Healthy.Billing.Domain/Repositories/IInvoiceRepository.cs` (+ `GetByAppointmentIdAsync`)
- Modify: `.../Persistence/Repositories/InvoiceRepository.cs`
- Modify: `.../Persistence/Configurations/InvoiceConfiguration.cs` (remplace `IX_Invoices_AppointmentId_Draft_Unique` par `IX_Invoices_AppointmentId_Unique`, filtre `"AppointmentId" IS NOT NULL`)
- Modify: `.../Application/IntegrationEvents/AppointmentCompletedIntegrationEventHandler.cs`
- Create: migration `InvoiceAppointmentIdUnique`

- [ ] **Step 1:** Le handler cherche une facture liée à l'`AppointmentId`, **quel que soit son statut**.
- [ ] **Step 2:** Migration : vérifier d'abord les doublons existants (`SELECT "AppointmentId", count(*) … HAVING count(*) > 1`). En présence de doublons, arrêter et faire arbitrer l'utilisateur. Sinon, créer l'index.
- [ ] **Step 3:** Le handler `AppointmentCancelled` reste limité aux brouillons (comportement inchangé, test existant conservé).

### Task 8: MedicalRecords idempotent et store durable (2.1, 2.2)

**Files:** handler `PatientCreatedIntegrationEventHandler.cs`, `IMedicalRecordRepository.cs`, `MedicalRecordRepository.cs`, `MedicalRecordConfiguration.cs`, `MedicalRecordDbContext.cs` (implémente `IProcessedMessageStoreDbContext`), `Infrastructure/DependencyInjection.cs` ; migrations `RegistrationRecordUnique` et `AddProcessedIntegrationMessages`

- [ ] **Step 1:** `ExistsRegistrationForPatientAsync(patientId)` ; le handler sort si le dossier existe.
- [ ] **Step 2:** Index unique filtré `("PatientId") WHERE "RecordType" = 'Registration'`, avec pré-contrôle des doublons comme en Task 7.
- [ ] **Step 3:** Table `ProcessedIntegrationMessages` et store durable.

### Task 9: Notification idempotent et store durable (2.2, 2.5)

**Files:** entité `Notification` (Domain), configuration EF, 8 handlers d'intégration, `NotificationDbContext`, `Infrastructure/DependencyInjection.cs` ; migrations `AddNotificationSourceEventId` et `AddProcessedIntegrationMessages`

- [ ] **Step 1:** Ajouter `SourceEventId` (Guid, nullable pour l'historique) ; index unique `(SourceEventId, TargetId, Type)` filtré sur `SourceEventId IS NOT NULL`.
- [ ] **Step 2:** Chaque handler renseigne `SourceEventId = integrationEvent.EventId` et ignore le conflit d'unicité.
- [ ] **Step 3:** Store durable.

### Task 10: Valider, jouer la recette et clôturer

- [ ] **Step 1:** Exécuter toutes les solutions (unitaires et intégration) :
  ```
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s }
  ```
  Expected: 0 échec.
- [ ] **Step 2:** Appliquer les migrations en local et jouer CT-02-007.
- [ ] **Step 3:** Campagne, matrice, note (état constaté, limites, décision), statuts dans `planning/README.md` et `docs/PLAN_DE_TRAVAIL.md` (2.x, 5.B.7, 5.B.8, 7.2 à 7.4).

## Dépendances

Itération 01 close (`MessageId` stable, claim libéré avant DLQ).

## Critères d'acceptation

- [ ] Deux livraisons du même événement → un seul effet métier, quel que soit le `MessageId` (CT-02-001 à 004).
- [ ] Un échec définitif va en DLQ sans retry ; un échec transitoire est réessayé (CT-02-005).
- [ ] Les trois consommateurs utilisent le store durable (`git grep ProcessedMessageStoreInMemory -- "*/src/*"` limité à Shared).
- [ ] Aucun appel synchrone à `SaveChanges` dans `Messaging/`.

## Tests et validations

```
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s }
git grep -n "SaveChanges()" -- "Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/*"   # attendu : vide
```

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Doublons déjà présents en base | Échec de création des index uniques | Pré-contrôle SQL dans la migration, arbitrage utilisateur |
| Changement de comportement des handlers (exception au lieu d'un simple log) | Messages en DLQ jusque-là ignorés | Visible et voulu ; runbook à jour |
| Interface du store modifiée (asynchrone) | Implémentations externes cassées | Aucune hors du dépôt |

## Décision de sortie

Clôture quand :

- les CT sont OK ;
- les migrations sont appliquées ;
- le catalogue est à jour.

L'itération 05 (décorateurs) pourra réécrire ces handlers sans changer leur comportement, qui sera alors couvert par les tests d'intégration.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 4** (contrat validé, tests rouges).
- **Point d'arrêt 2 : tâches 5 et 6** (Shared).
- **Point d'arrêt 3 : tâches 7 à 10** (services, recette).
