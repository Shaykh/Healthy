# Iteration 01 - Messagerie fiable

**Goal:** Garantir qu'un événement validé en base est publié au moins une fois, avec un identifiant stable, et qu'un message en échec est réessayé avec délai, puis mis en DLQ de façon rejouable.
**Architecture:** Modifications concentrées dans `Healthy.Shared.Infrastructure` (publisher, outbox, consommateur) et une migration EF par service producteur (colonnes de bail de l'outbox).
**Tech Stack:** .NET 10, RabbitMQ.Client 7.2.1 (publisher confirms), EF Core 10 / Npgsql, Polly, Testcontainers.
**Reference executable:** `Healthy.Shared/src/Healthy.Shared.Infrastructure/{Messaging,Outbox}/` ; contrats : `docs/events/catalogue-evenements.md`, `docs/RUNBOOKS.md`, `docs/PLAN_DE_TRAVAIL.md` § chantier 1.

## Analyse de l'itération 00

L'itération 00 fournit :

- `PostgreSqlFixture`, `RabbitMqFixture` et `RabbitMqTestClient` ;
- un `TestMessagingDbContext` implémentant `IHasOutbox` et `IProcessedMessageStoreDbContext` ;
- le catalogue d'événements, qui décrit l'existant et ses limites 1.1 à 1.9 ;
- `IntegrationEventPayload.Serialize` (format producteur, camelCase), `Eventually.AssertAsync` (attente active) et les helpers `DeleteQueueAsync` / `DeleteExchangeAsync` dans `Healthy.Shared.Testing` ;
- un test de fumée ignoré, `Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent`, qui reproduit le défaut 1.8 (revue 1 de l'itération 00, REV-00-001).

*(À compléter avec l'état constaté réel de l'itération 00 avant de démarrer.)*

## Objectif

Corriger les défauts 1.1 à 1.9 du plan de travail, chacun prouvé par un test rouge (d'intégration, ou unitaire pour 1.9), puis vert. Le défaut 1.9 (exchange codé en dur côté producteurs) est traité ici et non en itération 03 : l'itération 01 modifie déjà les 16 gestionnaires producteurs pour le défaut 1.8.

## Périmètre

**Inclus :**

- `MessageId` stable ;
- publisher confirms ;
- libération du claim avant DLQ ;
- retry différé avec compteur porté par le message ;
- bail sur l'outbox ;
- span de publication ;
- format JSON commun aux producteurs et au consommateur (défaut 1.8) ;
- exchange configurable côté producteurs (défaut 1.9, décision utilisateur du 19/11/2026 : rattaché à 01 car les 16 gestionnaires sont déjà modifiés pour 1.8) ;
- runbook DLQ ;
- catalogue.

**Exclus :**

- idempotence métier des handlers (itération 02) ;
- store durable pour MedicalRecords et Notification (02) ;
- ordre strict des messages par agrégat (limite documentée).

### Choix de cadrage

| ID | Décision | Alternatives écartées | Justification |
| --- | --- | --- | --- |
| D1 | `MessageId` AMQP = `Id` de la ligne d'outbox | `EventId` de l'`IntegrationEvent` (oblige à désérialiser le payload) | L'Id d'outbox est unique par événement et déjà disponible dans `OutboxMessageRecord` |
| D2 | Publisher confirms activés (`CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true)`) ; `BasicPublishAsync` lève une exception sur nack | Transactions AMQP (lentes, dépréciées dans l'usage) | Standard RabbitMQ pour la fiabilité côté producteur |
| D3 | `mandatory: false` conservé | `mandatory: true` | 8 événements n'ont pas de consommateur (catalogue §2.1) : par conception (README), ils seraient tous rejetés |
| D4 | Retry différé par **file de retry à TTL** : en cas d'échec, le consommateur republie une copie dans `<file>.retry` avec `Expiration` = backoff (5 s, 30 s, 2 min) et l'en-tête `x-retry-count` incrémenté, puis acquitte l'original. `<file>.retry` dead-letter vers l'exchange par défaut avec routing key `<file>`. Au-delà de `MaxRetryCount`, copie dans `<file>.dlq` puis ack. | Plugin `rabbitmq_delayed_message_exchange` (plugin à installer, non présent dans l'image) ; quorum queues + `x-delivery-limit` (changer le type de file impose de recréer les files existantes, PRECONDITION_FAILED) | Aucun plugin ; les arguments des files existantes ne changent pas ; le compteur voyage avec le message (fin du store en mémoire, défaut 1.5) |
| D5 | Bail sur l'outbox : colonnes `LockedUntilUtc` et `LockedBy` ; réservation atomique `UPDATE … WHERE "Id" IN (SELECT … FOR UPDATE SKIP LOCKED LIMIT n) RETURNING …` | Transaction ouverte pendant toute la publication (verrous longs) ; verrou applicatif distribué (Redis optionnel) | Sûr en multi-instance, pas de transaction longue, PostgreSQL uniquement (seul SGBD du projet) |
| D6 | `MessageRetryStoreInMemory` et `IMessageRetryStore` supprimés | Les conserver | Remplacés par l'en-tête `x-retry-count` (D4) |
| D7 | Rejeu DLQ : republier **sans** l'en-tête `x-retry-count` (procédure du runbook) ; le claim a été libéré (1.3) | Outil de rejeu dédié | Suffisant à ce stade ; un outil pourra venir plus tard |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Publisher fiable | `Messaging/RabbitMQMessagePublisher.cs`, `Application/Common/IMessagePublisher.cs` | Paramètre `messageId`, confirms, span correcte |
| Outbox avec bail | `Outbox/EfCoreOutboxStore.cs`, `OutboxMessage.cs`, `OutboxProcessorHostedService.cs`, `OutboxProcessorOptions.cs` | Réservation atomique, `MessageId` = Id d'outbox |
| Consommateur avec retry différé | `Messaging/RabbitMQIntegrationEventConsumerHost.cs`, `IntegrationEventConsumerOptions.cs`, `IntegrationEventConsumerBuilder.cs` | Files `.retry`, compteur dans l'en-tête, claim libéré avant DLQ |
| Migrations | `Healthy.{Appointment,Billing,Inventory,MedicalRecords,Patient,Staff}/src/*.Infrastructure/Migrations/*_AddOutboxLease.cs` | Colonnes `LockedUntilUtc`, `LockedBy` + index |
| Tests d'intégration | `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Messaging/`, `.../Outbox/` | Un test par défaut corrigé |
| Contrats et exploitation | `docs/events/catalogue-evenements.md`, `docs/RUNBOOKS.md` | Garanties et procédure de rejeu à jour |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 01

**Files:** Create `docs/realisation/implementation-notes/iteration-01.md` ; Modify `docs/realisation/README.md`

- [ ] **Step 1:** Note d'itération : référence de base, décisions D1-D7, validations attendues.
- [ ] **Step 2:** Section « Iteration 01 - Messagerie fiable » dans `docs/realisation/README.md` : contrats concernés (catalogue, runbook).

### Task 2: Rédiger le cahier de recette

**Files:** Create `docs/realisation/recette/iteration-01.md`, `docs/realisation/recette/matrice-tracabilite.md`

- [ ] **Step 1:** Un cas de test par critère d'acceptation du chantier 1 :

  | CT | Cas | Type |
  | --- | --- | --- |
  | CT-01-001 | MessageId stable lors d'une republication | Auto |
  | CT-01-002 | Broker arrêté → ligne non marquée traitée | Auto |
  | CT-01-003 | Rejeu DLQ retraité | Auto + Manuel (console RabbitMQ, procédure du runbook) |
  | CT-01-004 | Indisponibilité transitoire < 30 s → pas de DLQ | Auto |
  | CT-01-005 | Deux processeurs → une seule publication | Auto |
  | CT-01-006 | Trace continue HTTP → outbox → consommateur | Manuel (exporteur console ou Jaeger) |

- [ ] **Step 2:** Initialiser la matrice de traçabilité (identifiant du plan de travail → CT → test automatisé).

### Task 3: Mettre à jour le contrat avant le code

**Files:** Modify `docs/events/catalogue-evenements.md`

Le catalogue (§1 et §5) documente déjà les défauts 1.6 à 1.9 comme limites de l'existant ; cette tâche les fait évoluer.

- [ ] **Step 1:** Enveloppe : `MessageId` = Id d'outbox (stable) ; en-tête `x-retry-count`.
- [ ] **Step 2:** Topologie : files `<file>.retry` (TTL par message, DLX = exchange par défaut, routing key = `<file>`) et `<file>.dlq`.
- [ ] **Step 3:** Garanties : at-least-once avec confirms, retry 5 s / 30 s / 2 min, puis DLQ ; limites restantes (ordre non garanti entre instances).
- [ ] **Step 3b:** Défaut 1.9 : exchange configuré côté producteurs ; le défaut passe de « limite de l'existant » à « corrigé » dans le §1 et le §5.
- [ ] **Step 4:** Faire valider le contrat par l'utilisateur (**point d'arrêt**).

### Task 4: Écrire les tests rouges

**Files:** Create, dans `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/` :
- `Messaging/PublisherReliabilityTests.cs`
- `Messaging/ConsumerRetryAndDlqTests.cs`
- `Outbox/OutboxProcessorConcurrencyTests.cs`

- [ ] **Step 1: `Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical`** (1.1)
  - publier deux fois la même ligne via `OutboxProcessorHostedService` (forcer l'échec de `MarkProcessedAsync` au premier passage avec un store décoré) ;
  - lire les deux messages et comparer `BasicProperties.MessageId` à l'Id de la ligne.
- [ ] **Step 2: `Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending`** (1.2) : publier vers un exchange inexistant (canal fermé par le broker) ; vérifier que `ProcessedAtUtc` reste null et `AttemptCount` = 1.
- [ ] **Step 3: `Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked`** (1.3)
  - handler qui échoue toujours, puis bascule en succès ;
  - attendre l'arrivée en DLQ ;
  - republier le corps sans en-tête de retry ;
  - vérifier que le handler est appelé.
- [ ] **Step 4: `Given_TransientHandlerFailure_When_RecoveringWithin30s_Then_NoDlq`** (1.4)
  - le handler échoue pendant 3 tentatives rapides ;
  - vérifier : DLQ vide, message traité après le délai.
- [ ] **Step 5: `Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce`** (1.6)
  - 2 instances d'`OutboxProcessorHostedService` sur la même base, 200 lignes ;
  - compter les messages reçus : exactement 200, `MessageId` tous distincts.
- [ ] **Step 5b: Test rouge du défaut 1.8** (format JSON) : retirer le `Skip` du test `Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent` (publie un payload camelCase produit par `IntegrationEventPayload.Serialize`, comme l'outbox). Il doit échouer avec `received.PatientId` à `Guid.Empty`. **Ce défaut commence par ce test rouge**, avant tout correctif.
- [ ] **Step 5c: Test rouge du défaut 1.9** (exchange configurable, décision utilisateur du 19/11/2026) : dans les tests unitaires d'au moins un service producteur par type de gestionnaire (un gestionnaire réel, `IOutboxWriter` simulé), vérifier que l'exchange écrit dans l'outbox est l'exchange configuré (`RabbitMQ:ExchangeName`, par exemple `test.exchange`). Il doit échouer parce que le gestionnaire écrit le littéral `healthy.exchange`. **Ce défaut commence par ce test rouge**, avant tout correctif.
- [ ] **Step 6: Vérifier que les tests sont rouges pour la bonne raison**
  Run:
  ```
  dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
  ```
  Expected: les 6 nouveaux tests d'intégration (dont celui du défaut 1.8) et le test unitaire du défaut 1.9 échouent avec un message lié au défaut visé ; les tests de fumée actifs passent. Consigner les sorties dans la note.

### Task 5: `MessageId` stable, publisher confirms, span, format JSON commun et exchange configurable (1.1, 1.2, 1.7, 1.8, 1.9)

**Files:**
- Modify: `Healthy.Shared/src/Healthy.Shared.Application/Common/IMessagePublisher.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorHostedService.cs`
- Modify: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQMessagePublisherTests.cs`
- Create: `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs` (options JSON communes, 1.8)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs` (désérialisation avec `IntegrationEventJson.Options`, 1.8)
- Modify: `Healthy.*/src/*.Application/DomainEvents/Handlers/*.cs` (16 gestionnaires producteurs : sérialisation avec `IntegrationEventJson.Options` pour 1.8, exchange configurable pour 1.9)
- Modify: les tests unitaires des 6 services producteurs concernés par les gestionnaires (test rouge 1.9, adaptation des constructeurs)

- [ ] **Step 1:** Signature `PublishJsonAsync(string payloadJson, string exchange, string routingKey, string? messageId = null, CancellationToken ct = default)`. Si `messageId` est null, générer un GUID (compatibilité).
- [ ] **Step 2:** `OutboxProcessorHostedService` passe `message.Id.ToString()`.
- [ ] **Step 3:** Créer le canal avec `new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true)`. Laisser remonter `PublishException` pour que l'outbox appelle `MarkFailedAsync`. Ne pas retenter dans la pipeline Polly un nack définitif (exchange inexistant).
- [ ] **Step 4:** (1.7) Englober `BasicPublishAsync` dans le `using` de l'activité `rabbitmq.publish`. Injecter le contexte de `Activity.Current` quand l'activité est null.
- [ ] **Step 4b:** (1.8) Introduire `IntegrationEventJson.Options` (nommage unique) dans **`Healthy.Shared.IntegrationEvents`** (`Healthy.Shared/src/Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs`) et non dans `Healthy.Shared.Infrastructure` : les 16 gestionnaires producteurs vivent dans les projets `*.Application`, qui ne référencent que `Healthy.Shared.Application`, `Healthy.Shared.Domain` et `Healthy.Shared.IntegrationEvents` ; une référence Application → Infrastructure violerait la règle 5.A.2 (itération 04). `Healthy.Shared.Infrastructure` y accède transitoirement. L'utiliser dans le consumer host (`JsonSerializer.Deserialize`) et dans les 16 gestionnaires producteurs à la place des options locales `JsonNamingPolicy.CamelCase`. Option à arbitrer et à consigner : `PropertyNameCaseInsensitive = true` côté lecture pour la période de transition (messages PascalCase déjà en file). Le catalogue §1 et §5 est mis à jour en conséquence (Task 3). Le test du Step 5b passe au vert.
- [ ] **Step 4c:** (1.9, décision utilisateur du 19/11/2026 : traité en 01 et non en 03, car les 16 gestionnaires sont déjà modifiés au Step 4b) **Test rouge du Step 5c d'abord**, puis faire lire aux 16 gestionnaires producteurs le nom d'exchange configuré (défaut `healthy.exchange` si la clé est absente) au lieu du littéral. Mécanisme à arbitrer au démarrage de la tâche et à consigner dans la note : il doit être accessible depuis les projets `*.Application` sans dépendre de `*.Infrastructure` (règle 5.A.2), et rester compatible avec l'enregistrement existant des gestionnaires. Mettre à jour le catalogue §1 et §5 (Task 3). Les tests de services de l'itération 03 en bénéficient : `ApiFactoryBase` pourra injecter l'exchange unique de `MessagingTestNames`.- [ ] **Step 5: Vérifier**
  Run:
  ```
  dotnet test Healthy.Shared/Healthy.Shared.slnx
  ```
  Expected: les tests 1.1, 1.2, 1.8 et 1.9 sont verts ; tous les tests unitaires restent verts.
  Les Steps 4b et 4c modifient les gestionnaires de 6 services : relancer aussi, pour chaque service producteur (Appointment, Billing, Inventory, MedicalRecords, Patient, Staff) :
  ```
  dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"
  ```
  Expected: 0 échec sur les 6 services ; `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` ne renvoie plus rien.

### Task 6: Bail sur l'outbox (1.6)

**Files:**
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxMessage.cs` (+ `LockedUntilUtc`, `LockedBy`)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxStore.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorOptions.cs` (+ `LeaseSeconds`, défaut 60)
- Modify: la configuration EF de `OutboxMessage` dans chacun des 6 DbContext producteurs (index `(ProcessedAtUtc, LockedUntilUtc, CreatedAtUtc)`)
- Create: migration `AddOutboxLease` dans les 6 services

- [ ] **Step 1:** Renommer `GetPendingAsync` en `ClaimPendingAsync(batchSize, maxAttempts, instanceId, leaseDuration, ct)`.
  - Requête : `FromSql` avec `UPDATE … SET "LockedUntilUtc" = now() + @lease, "LockedBy" = @instance WHERE "Id" IN (SELECT "Id" … WHERE "ProcessedAtUtc" IS NULL AND ("LockedUntilUtc" IS NULL OR "LockedUntilUtc" < now()) [AND "AttemptCount" < @max] ORDER BY "CreatedAtUtc" LIMIT @n FOR UPDATE SKIP LOCKED) RETURNING …`.
  - Nom de table et de schéma lus depuis le modèle EF (`context.Model.FindEntityType(typeof(OutboxMessage))`), jamais codés en dur.
- [ ] **Step 2:** `MarkProcessedAsync` / `MarkFailedAsync` remettent `LockedUntilUtc` à null.
- [ ] **Step 3:** Générer les 6 migrations :
  ```
  cd Healthy.<Service>/src/Healthy.<Service>.Api
  dotnet ef migrations add AddOutboxLease --project ../Healthy.<Service>.Infrastructure/Healthy.<Service>.Infrastructure.csproj
  ```
  Relire chaque migration : uniquement l'ajout de 2 colonnes nullables et d'un index.
- [ ] **Step 4: Vérifier**
  Run:
  ```
  dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
  ```
  Expected: test 1.6 vert (200 messages, 200 MessageId distincts).

### Task 7: Retry différé, compteur porté par le message, claim libéré (1.3, 1.4, 1.5)

**Files:**
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/IntegrationEventConsumerOptions.cs` (+ `RetryDelays`, défaut `[5s, 30s, 2min]`)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/IntegrationEventConsumerBuilder.cs` (+ `WithRetryDelays(params TimeSpan[])`)
- Delete: `Messaging/IMessageRetryStore.cs`, `Messaging/MessageRetryStoreInMemory.cs`, `tests/.../MessageRetryStoreInMemoryTests.cs`
- Modify: `Messaging/IntegrationEventConsumerServiceCollectionExtensions.cs` (retrait de l'enregistrement du store)

- [ ] **Step 1:** À la déclaration de chaque abonnement, déclarer `<file>.retry` (durable, `x-dead-letter-exchange = ""`, `x-dead-letter-routing-key = <file>`). **Ne pas modifier** les arguments de `<file>` (compatibilité avec les files existantes).
- [ ] **Step 2:** Lire `x-retry-count` (0 si absent).
  - Si le handler échoue et `count < MaxRetryCount` : republier dans `<file>.retry` (canal avec confirms) avec `Expiration = RetryDelays[min(count, last)]`, les en-têtes d'origine et `x-retry-count = count + 1`, puis acquitter l'original.
  - Sinon : `RemoveClaim(messageId)`, republier dans `<file>.dlq` avec l'en-tête `x-last-error` (tronqué à 1 000 caractères), puis acquitter.
- [ ] **Step 3:** Supprimer le `nack(requeue: true)` immédiat.
- [ ] **Step 4:** Mettre à jour `IntegrationEventConsumerBuilderTests` pour les nouvelles options.
- [ ] **Step 5: Vérifier**
  Run:
  ```
  dotnet test Healthy.Shared/Healthy.Shared.slnx
  ```
  Expected: tests 1.3 et 1.4 verts ; l'ensemble de la solution Shared au vert.

### Task 8: Non-régression des services

- [ ] **Step 1:** Compiler et tester les 7 services (la signature d'`IMessagePublisher` a changé : adapter les mocks si besoin). Les gestionnaires producteurs ont aussi changé (1.8 et 1.9) : adapter leurs tests unitaires si besoin.
  Run:
  ```
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
  ```
  Expected: 0 échec.
- [ ] **Step 2:** Appliquer les migrations sur l'environnement local (`docker compose up -d`, puis `dotnet ef database update` pour les 6 services).

### Task 9: Mettre à jour le runbook

**Files:** Modify `docs/RUNBOOKS.md`

- [ ] **Step 1:** Mettre à jour la section DLQ :
  - files `.retry` ;
  - lecture de `x-retry-count` et `x-last-error` ;
  - **rejeu** : republier le corps et la routing key **sans** `x-retry-count`.
- [ ] **Step 2:** Section outbox : colonnes `LockedUntilUtc` / `LockedBy` ; débloquer une ligne en remettant `LockedUntilUtc` à null.

### Task 10: Jouer la campagne de recette et clôturer

**Files:** Modify `docs/realisation/recette/iteration-01.md`, `matrice-tracabilite.md`, la note `iteration-01.md`, `planning/README.md`, `docs/PLAN_DE_TRAVAIL.md` (statuts 1.1 à 1.7, 5.B.4 à 5.B.6)

- [ ] **Step 1:** Exécuter les CT automatisés et les CT manuels 003 et 006 ; renseigner la campagne.
- [ ] **Step 2:** Compléter « État constaté », « Limites restantes » (ordre non garanti), « Décision de sortie ».

## Dépendances

- Itération 00 close (fixtures, catalogue).
- Docker sur le poste.

## Critères d'acceptation

- [ ] Un même événement republié par l'outbox porte le même `MessageId` (CT-01-001).
- [ ] Broker indisponible → ligne d'outbox non traitée, `AttemptCount` incrémenté (CT-01-002).
- [ ] Un message rejoué depuis la DLQ est retraité (CT-01-003).
- [ ] Indisponibilité transitoire de moins de 30 s → aucun message en DLQ (CT-01-004).
- [ ] Deux processeurs → chaque ligne publiée une seule fois (CT-01-005).
- [ ] Un événement publié au format producteur (camelCase) arrive au gestionnaire avec tous ses champs renseignés (défaut 1.8).
- [ ] Les gestionnaires producteurs écrivent dans l'outbox l'exchange configuré (`RabbitMQ:ExchangeName`) et non le littéral `healthy.exchange` (défaut 1.9) ; `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` est vide ; les tests unitaires des 6 services producteurs sont verts.
- [ ] Aucune référence à `IMessageRetryStore` restante ; 812 tests unitaires (ajustés) au vert.

## Tests et validations

```
dotnet test Healthy.Shared/Healthy.Shared.slnx
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory"   # attendu : vide
```

Validation documentaire : catalogue et runbook relus par l'utilisateur.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Files existantes avec des arguments différents | `PRECONDITION_FAILED` au démarrage | D4 ne modifie pas les arguments des files principales ; test de démarrage sur un broker contenant les anciennes files |
| Republication puis crash avant l'ack | Doublon | Couvert par l'idempotence (claim + itération 02) |
| SQL brut spécifique PostgreSQL | Portabilité | Seul SGBD du projet ; nom de table issu du modèle EF |
| Latence ajoutée par les confirms | Débit outbox réduit | Batch ≤ 100 ; mesurer avec le test de 200 messages |
| Rejeu DLQ avec en-têtes copiés | Message immédiatement renvoyé en DLQ | Procédure du runbook explicite (D7) |

## Décision de sortie

Clôture quand :

- tous les CT sont OK ou leurs réserves acceptées ;
- les migrations sont appliquées en local ;
- le catalogue est à jour.

L'itération 02 s'appuie sur des `MessageId` stables et sur un claim fiable.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 4** (trace, recette, contrat validé, tests rouges).
- **Point d'arrêt 2 : tâches 5 et 6** (publisher et outbox).
- **Point d'arrêt 3 : tâches 7 à 10** (consommateur, non-régression, runbook, recette).
