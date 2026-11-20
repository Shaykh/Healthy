# Iteration 01 - Notes de realisation

Messagerie fiable : un événement validé en base est publié au moins une fois avec un identifiant stable ; un message en échec est réessayé avec délai, puis mis en DLQ de façon rejouable. Plan : [planning/iteration-01-messagerie-fiable.md](../../../planning/iteration-01-messagerie-fiable.md).

## Decisions initiales

**Référence de base** : `d68b040` (merge de `chore/mise_a_niveau` dans `develop`). Branche de travail : `iteration/01-messagerie-fiable`, créée depuis `develop` après la clôture de l'itération 00. Elle délimite le diff à relire.

Décisions du plan (amendé le 19/11/2026 avant démarrage : D4 par palier, garde de bail D5, D8 à D11) :

| ID | Décision | Justification |
| --- | --- | --- |
| D1 | `MessageId` AMQP = `Id` de la ligne d'outbox | Unique par événement, déjà disponible dans `OutboxMessageRecord` |
| D2 | Publisher confirms activés ; `BasicPublishAsync` lève une exception sur nack | Standard RabbitMQ pour la fiabilité côté producteur |
| D3 | `mandatory: false` conservé | 8 événements n'ont pas de consommateur : par conception, ils seraient tous rejetés |
| D4 | Retry différé par **une file de retry par palier** (`<file>.retry.5000ms`, `.30000ms`, `.120000ms`, nommage en millisecondes validé le 19/11/2026), TTL fixé sur la file, dead-letter vers `<file>` ; compteur dans l'en-tête `x-retry-count` ; au-delà de `MaxRetryCount`, copie dans `<file>.dlq` | Délais réels égaux aux délais configurés, aucun plugin, arguments des files principales inchangés, compteur porté par le message |
| D5 | Bail sur l'outbox (`LockedUntilUtc`, `LockedBy`), réservation atomique `FOR UPDATE SKIP LOCKED`, **garde de bail** à mi-bail, **appliquée au lot et à chaque publication** (jeton annulé à la mi-bail, ligne non comptée en échec) ; écritures de fin de traitement **conditionnées à la propriété du bail** (`LockedBy`) (amendé par la revue 1, REV-01-001 ; jeton propagé jusqu'aux sémaphores, à la connexion et au canal du publisher, REV-01-016) | Sûr en multi-instance, sans transaction longue ; la garde évite les doublons quand un lot ou une seule publication dépasse le bail |
| D6 | `MessageRetryStoreInMemory` et `IMessageRetryStore` supprimés | Remplacés par `x-retry-count` |
| D7 | Rejeu DLQ : republier **sans** `x-retry-count` (procédure du runbook) | Suffisant à ce stade |
| D8 | (1.9) `IOutboxWriter.EnqueueAsync` perd son paramètre `exchange` ; `EfCoreOutboxWriter` lit `RabbitMQ:ExchangeName` | Un seul point de lecture ; aucune dépendance Application vers Infrastructure |
| D9 | (1.8) `IntegrationEventJson.Options` dans `Healthy.Shared.IntegrationEvents` : camelCase en écriture, lecture insensible à la casse | Messages en file déjà en camelCase ; le test de fumée PascalCase reste valide |
| D10 | `MaxRetryCount` = nombre de retries après la première tentative (4 appels au plus avec la valeur 3) | Aligne le compteur sur les paliers de `RetryDelays` |
| D11 | Message illisible directement en DLQ ; `UseDeadLetterQueue = false` : journalisé en `Error` puis acquitté ; copie confirmée **avant** l'ack, échec de copie : `nack(requeue: true)` ; copie publiée avec `mandatory: true` (une file cible absente fait renvoyer la copie : l'hôte redéclare la file cible et retente une fois, puis, si la copie reste non confirmée, attend 1 s avant le requeue ; si le `nack` échoue (canal fermé), l'échec est journalisé et le courtier remet le message en file, mais le consommateur de la file reste arrêté sur l'instance : amendé par les revues 1 et 2, REV-01-002 et REV-01-015, écart à D3 qui ne concernait que le publisher) | Un message illisible ne guérit pas ; aucun message perdu entre la copie et l'ack, même si la file cible a disparu |

## Validations attendues

```powershell
dotnet build Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory" -- ':!docs' ':!planning'   # attendu : vide
git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"   # attendu : vide
```

Suite d'intégration : sous WSL, voir « Exécution des tests d'intégration » du plan.

## Avancement Task 1

Livré : cette note et la section « Iteration 01 » de `docs/realisation/README.md`.

## Avancement Task 2

Livré : `docs/realisation/recette/iteration-01.md` (CT-01-001 à CT-01-010, état « à exécuter ») et `docs/realisation/recette/matrice-tracabilite.md` (défauts 1.1 à 1.9 et 5.B.4 vers CT et tests automatisés).

## Avancement Task 3

Livré (steps 1 à 3b) : `docs/events/catalogue-evenements.md` mis à jour **avant le code** : enveloppe (`MessageId` stable, en-têtes `x-retry-count` et `x-last-error`, JSON camelCase lu sans tenir compte de la casse), topologie (files `<file>.retry.<délai en ms>ms`, `<file>.dlq`), garanties (at-least-once avec confirms, 1 tentative + 3 retries, DLQ, message illisible), défauts 1.8 et 1.9 passés à « corrigé » (cible), exchange configurable.

**Step 4 cochée** : le contrat et les décisions D4 à D11 ont été validés par l'utilisateur au point d'arrêt 1 (voir « Écarts au plan (Task 4) », arbitrage du 19/11/2026). *(Note corrigée par la revue 1, REV-01-007.)*

Convention adoptée dans le catalogue pendant la Task 3 : les sections décrivaient l'état **cible** de l'itération 01, avec la mention « Corrigé (cible, Task n) » tant que les tâches 5 à 8 n'étaient pas livrées. Ces tâches étant livrées, la mention « cible » a été retirée du catalogue par la revue 1 (REV-01-006) ; le statut réel reste tenu par cette note et par le plan de travail.

## Avancement Task 4

Livré : tests rouges et test de caractérisation, dans `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/` :

- `Messaging/PublisherReliabilityTests.cs` : 1.1 (`Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical`), 1.2 (`Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending`) et une garde de harnais verte, `Given_RejectingQueue_When_PublishingOnConfirmChannel_Then_BrokerNacks` ;
- `Messaging/ConsumerRetryAndDlqTests.cs` : 1.3 (`Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked`), 1.4 et 1.5 (`Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq`) ;
- `Outbox/OutboxProcessorConcurrencyTests.cs` : 1.6 ;
- `Outbox/OutboxTransactionTests.cs` : 5.B.4 (caractérisation, vert dès l'écriture) ;
- `SmokeTests.cs` : `Skip` retiré du test 1.8 (`Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent`), commentaires XML mis à jour ;
- aides : `Infrastructure/InterceptingProxy.cs`, `OutboxProcessorInstance.cs`, `OutboxTestData.cs`, `ConsumerBuilderTestExtensions.cs` ; dans `Healthy.Shared.Testing` : paramètre `queueArguments` de `RabbitMqTestClient.DeclareBoundQueueAsync` et `MessagingTestNames.RetryQueue(int)`.

Pour le défaut 1.9 : `Healthy.Patient/tests/Healthy.Patient.Infrastructure.Tests/Outbox/ProducerExchangeConfigurationTests.cs` (`PatientCreatedEventHandler`) et `Healthy.Appointment/tests/Healthy.Appointment.Infrastructure.Tests/Outbox/ProducerExchangeConfigurationTests.cs` (`AppointmentCancelledEventHandler`). Aucun code applicatif n'est modifié.

### Sorties rouges (19/11/2026)

Commande (WSL, copie rsync fraîche de `~/hs-it`) : `dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"`. Résultat : **12 tests, 6 échecs, 6 réussites** ; exécuté deux fois, mêmes résultats (pas d'instabilité constatée).

| Défaut | Test | Échec constaté (raison) |
| --- | --- | --- |
| 1.1 | `PublisherReliabilityTests.Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical` | `first.Properties.MessageId` attendu `11a8e93a-d418-4313-a939-d14652dc9ab0` (Id de la ligne), obtenu `f15799e2-105b-42c9-b3c6-cd44f0680ec9` (GUID généré à la publication) |
| 1.2 | `PublisherReliabilityTests.Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending` | `result.ProcessedAtUtc should be null but was 2026-11-19T11:46:39Z` : « a message nacked by the broker must not be marked as processed (defect 1.2) » |
| 1.3 | `ConsumerRetryAndDlqTests.Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked` | `succeeded == probe.Succeeded.Task should be True but was False` après 10 s : le message rejoué n'atteint pas le gestionnaire (claim non libéré, acquitté et ignoré) |
| 1.4, 1.5 | `ConsumerRetryAndDlqTests.Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq` | `GetQueueDepthAsync(DLQ) should be 0u but was 1u` en 0,5 s : 3 échecs immédiats puis DLQ |
| 1.6 | `OutboxProcessorConcurrencyTests.Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce` | `received.Count should be 200 but was 400` : chaque ligne publiée par les deux instances |
| 1.8 | `SmokeTests.Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent` | `received.PatientId should be 6bda6ee5-3754-45d5-9e28-a0d4ef6ff195 but was 00000000-0000-0000-0000-000000000000` |

Vérifiés **verts** : `OutboxTransactionTests.Given_RolledBackTransaction_When_EnqueuingOutboxMessage_Then_NoOutboxRow` (5.B.4, garantie à protéger, pas un défaut), la garde `Given_RejectingQueue_When_PublishingOnConfirmChannel_Then_BrokerNacks` (prouve que `x-max-length = 0` avec `reject-publish` produit bien un nack sur un canal à confirms : le rouge du test 1.2 vient du publisher, pas du courtier) et les 4 tests de fumée actifs (dont le test PascalCase, aucun test existant affaibli).

Défaut 1.9, Windows : `dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"` : 1 échec (`Given_ConfiguredExchange_When_PatientCreatedEventIsHandled_Then_OutboxRowUsesConfiguredExchange`, `row.Exchange` attendu `test.exchange`, obtenu `healthy.exchange`), 33 réussites dans le projet ; `dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"` : 1 échec (`Given_ConfiguredExchange_When_AppointmentCancelledEventIsHandled_Then_OutboxRowUsesConfiguredExchange`, même écart), 32 réussites ; les autres projets des deux solutions sont verts. Shared, hors intégration : 129 tests verts (inchangé).

### Écarts au plan (Task 4)

- **`WithRetryDelays` n'existe pas encore** (Task 8) : pour que les tests 1.3 et 1.4 compilent avant le correctif, `ConsumerBuilderTestExtensions.WithRetryDelaysWhenAvailable` l'appelle par réflexion (sans effet tant que la méthode est absente). À remplacer par l'appel direct à la Task 8.
- **Nommage des files de retry en millisecondes** (arbitrage de l'utilisateur, 19/11/2026, D4 à D11 validées) : `<file>.retry.<délai en ms>ms`. Constat initial : un nommage en secondes aurait fait collisionner les délais inférieurs à 1 s (`.retry.0s`). Les tests 1.3 (100 ms) et 1.4 (200 ms, 500 ms, 1 s) utilisent donc des délais courts, conformément au plan.
- **Décorateurs par `DispatchProxy`** (`InterceptingProxy`) pour faire échouer `MarkProcessedAsync` une fois (1.1) et ralentir la publication (1.6) : le test ne dépend pas des signatures de `IOutboxStore` / `IMessagePublisher`, qui changent aux Tasks 5 et 7.
- **Test 1.6** : `OutboxProcessorOptions.MaxBatchSize` plafonne le lot à 100, donc `BatchSize = 200` donne deux lots de 100 par instance ; le chevauchement est obtenu par les deux instances démarrées ensemble et le délai de 10 ms.
- **Garde de harnais ajoutée** (`Given_RejectingQueue_…`), non prévue au plan : la suite compte 12 tests au lieu de 11.
- **Tâches 5 et 6 devront adapter** `OutboxTransactionTests` et `SmokeTests` (`writer.EnqueueAsync` perd son paramètre `exchange`, D8) et construire `EfCoreOutboxWriter` avec `IConfiguration` ; ces appels sont directs, comme dans le test de fumée existant. `OutboxProcessorInstance` construit `OutboxProcessorHostedService` et `EfCoreOutboxStore` par leurs constructeurs actuels (à reprendre si leur signature change à la Task 7).
- Le plan du 19/11/2026 a été complété par une Task 1b (CI minimale, D12 à D15) pendant l'exécution ; elle n'est **pas** traitée ici (hors des tâches 1 à 4 confiées).

## Avancement Task 1b

Steps 1 à 3 réalisés le 19/11/2026. Steps 4 (push et exécution du workflow) et 5 (réglage de protection de branche) **non exécutés**, en attente de l'accord de l'utilisateur.

### Livré

- `global.json` : SDK `10.0.403` (`dotnet --version`), `rollForward: latestFeature`. Les 9 solutions de service (Shared, Gateway, Appointment, Billing, Inventory, MedicalRecords, Notification, Patient, Staff ; hors `healthy.slnx` et E2E) compilent avec ce SDK (`dotnet build`, code de sortie 0 pour chacune).
- `.github/workflows/ci.yml` : déclencheurs `pull_request` (develop, main), `push` (develop), `workflow_dispatch` ; `permissions: contents: read` ; `concurrency` avec annulation ; jobs `backend` (matrice de 9 solutions, 20 min, `--filter "Category!=Integration"`, `.trx` en artefact), `integration` (30 min, projet `Healthy.Shared.Infrastructure.IntegrationTests`, `Category=Integration`, `.trx` en artefact), `frontend` (20 min, `npm ci`, `npx ng build`, `npx ng test --watch=false --browsers=ChromeHeadless`). Cache NuGet (`actions/cache`, clé sur les `*.csproj`) et cache npm (`setup-node`).
- `CLAUDE.md` (section Commandes) : description de la CI et consigne Step 3 (les projets d'intégration créés par une itération s'ajoutent au job `integration`).

### SHA et versions retenus

SHA lus avec `git ls-remote` sur les dépôts officiels ; ce sont des tags légers (aucun tag annoté), donc des SHA de commit.

| Action | Version | SHA |
| --- | --- | --- |
| actions/checkout | v6.1.0 | d23441a48e516b6c34aea4fa41551a30e30af803 |
| actions/setup-dotnet | v5.4.0 | 26b0ec14cb23fa6904739307f278c14f94c95bf1 |
| actions/cache | v5.1.0 | caa296126883cff596d87d8935842f9db880ef25 |
| actions/upload-artifact | v7.0.2 | cf430e030ddbb5b0abf93d22962f4752f3646cd9 |
| actions/setup-node | v6.5.0 | 249970729cb0ef3589644e2896645e5dc5ba9c38 |

Node : 22 (LTS, compatible Angular 19.2 : ^18.19.1 || ^20.11.1 || >=22). Ni `.nvmrc` ni `engines` dans `package.json` : la version est fixée dans le workflow. Poste local : Node 24.22.1.

### Écarts au plan

- `gh` n'est pas installé : SHA obtenus par `git ls-remote` plutôt que par `gh api`.
- Pas de `.nvmrc` : version de Node choisie dans le workflow (voir ci-dessus).
- Le projet frontend s'appelle `healthy-dashboard` (`package.json`), les tests utilisent Karma/Jasmine (`ng test`), sans lanceur personnalisé : `ChromeHeadless` est le lanceur intégré de karma-chrome-launcher.
- Le cache NuGet utilise `actions/cache` (pas de `packages.lock.json` ni de `Directory.Packages.props` dans le dépôt).
- Les artefacts `.trx` sont nommés par job (`trx-backend-<solution>`, `trx-integration`) ; une action `upload-artifact` v4+ interdit les noms en double.
- Non vérifié : le workflow n'a pas été exécuté (Step 4) ; la syntaxe YAML n'a pas été validée par GitHub.

## Avancement Tasks 5 et 6

Réalisées le 19/11/2026 (steps cochés dans le plan). Point d'arrêt 3 atteint (commité dans `3d89823`).

### Livré (Tasks 5 et 6)

- **Task 5** : `IMessagePublisher.PublishJsonAsync(payloadJson, exchange, routingKey, string? messageId = null, ct)` ; `OutboxProcessorHostedService` passe `message.Id.ToString()` (D1). `RabbitMQMessagePublisher` : canal créé avec `CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true)` (D2) ; les deux méthodes de publication partagent `PublishCoreAsync` ; `BasicPublishAsync` s'exécute dans le span `rabbitmq.publish` et le contexte de `Activity.Current` est injecté même si le span est nul (1.7) ; la pipeline Polly ne retente plus une `PublishException` (nack) ni une annulation.
- **Task 6** : `Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs` (`Options` : camelCase en écriture, insensible à la casse en lecture, D9), utilisé par le consumer host, `PublishAsync<T>` et les 16 gestionnaires (options locales supprimées). `IOutboxWriter.EnqueueAsync` perd `exchange` (D8) ; `EfCoreOutboxWriter(IHasOutbox, IConfiguration)` lit `RabbitMQ:ExchangeName` (défaut `healthy.exchange`) ; le littéral est retiré des 16 gestionnaires. Aucun enregistrement DI à modifier (`IConfiguration` est déjà résolu par le conteneur).
- **Tests adaptés** (aucun supprimé ni affaibli) : `OutboxTransactionTests` et `SmokeTests` construisent `EfCoreOutboxWriter` avec une `IConfiguration` en mémoire (exchange de test, jamais `healthy.exchange`) et n'appellent plus `EnqueueAsync` avec un exchange ; `SmokeTests` vérifie en plus `row.Exchange`. Les tests unitaires des services et de Shared n'utilisaient ni `EfCoreOutboxWriter` ni `PublishJsonAsync` (hors tests 1.9 de la Task 4) : aucun autre changement.

### Sorties de test (Tasks 5 et 6)

- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` : 129 réussis (Domain 50, Application 16, Infrastructure 52, Web 11), 0 échec.
- Services producteurs, `--filter "Category!=Integration"`, 0 échec : Appointment 208 (68/83/33/24), Billing 83 (8/45/13/17), Inventory 87 (7/34/25/21), MedicalRecords 68 (4/30/17/17), Patient 114 (8/50/34/22), Staff 91 (17/35/22/17). Les tests 1.9 (`ProducerExchangeConfigurationTests`, Patient et Appointment) sont verts.
- `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` : aucun résultat.
- Intégration (WSL), 12 tests : 8 réussis, 3 échecs attendus (1.3, 1.4, 1.6, tâches 7 et 8), 0 ignoré. Verts : 1.1 `Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical`, 1.2 `Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending`, 1.8 `Given_ProducerFormatPayload_…`, 5.B.4, garde de harnais, 4 tests de fumée dont le PascalCase (D9). Rouges : `Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked` (1.3), `Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq` (1.4), `Given_TwoProcessors_…_EachMessagePublishedOnce` (1.6).

### Écarts au plan (Tasks 5 et 6)

- **Polly** : le plan demande de ne retenter que les erreurs de connexion ou de canal ; la pipeline retente toujours toute exception **sauf** `PublishException` et `OperationCanceledException` (liste d'exclusion plutôt que liste blanche, pour ne pas manquer un type d'exception de connexion de RabbitMQ.Client). Même effet pour le nack.
- **`PublishAsync<T>`** : son `MessageId` reste un GUID généré (la signature n'est pas modifiée par le plan).
- **Tests de Shared** : `RabbitMQMessagePublisherTests` (prévu dans la liste des fichiers de la Task 5) n'a pas été modifié : il ne touche ni `PublishJsonAsync` ni les confirms ; le comportement est prouvé par les tests d'intégration 1.1 et 1.2.
- **Poste WSL** : le SDK WSL (10.0.115) est inférieur à celui de `global.json` (10.0.403, `latestFeature` ne rétrograde pas de bande). La copie `~/hs-it/` a été exécutée **sans `global.json`** (`rm ~/hs-it/global.json` après le `rsync`) ; le dépôt n'est pas modifié. À reporter dans la procédure du plan / CLAUDE.md (non fait ici).
- Fins de ligne : les fichiers modifiés conservent leur fin de ligne (CRLF dans le dépôt de travail) ; le fichier `RabbitMQIntegrationEventConsumerHost.cs` est en LF, conservé.

## Avancement Tasks 7 et 8

Réalisées le 19/11/2026 (steps cochés dans le plan). Point d'arrêt 4 atteint (commité dans `3d89823`).

### Livré (Tasks 7 et 8)

- **Task 7 (bail sur l'outbox, 1.6)** : `OutboxMessage` + `LockedUntilUtc`, `LockedBy` ; `IOutboxStore.GetPendingAsync` renommé `ClaimPendingAsync(batchSize, maxAttempts, instanceId, leaseDuration, ct)` ; `EfCoreOutboxStore` réserve par `UPDATE … WHERE "Id" IN (SELECT … FOR UPDATE SKIP LOCKED LIMIT n) RETURNING *` (`FromSqlRaw`, `AsNoTracking`, matérialisation avant projection ; table, schéma et colonnes lus dans le modèle EF) ; `MarkProcessedAsync` / `MarkFailedAsync` remettent `LockedUntilUtc` à null. `OutboxProcessorOptions.LeaseSeconds` (défaut 60, validé > 0 dans le constructeur du processeur, donc à la résolution du service au démarrage) ; garde de bail dans `OutboxProcessorHostedService` (avertissement « Lease guard: batch interrupted … », arrêt du lot passé la moitié du bail, mesuré depuis **avant** l'appel de réservation, donc de façon prudente). Identifiant d'instance : `<MachineName>:<guid>` généré par processeur. Index `(ProcessedAtUtc, LockedUntilUtc, CreatedAtUtc)` dans les 6 DbContext producteurs ; 6 migrations `AddOutboxLease` générées et relues (2 `AddColumn` nullables `LockedBy` text et `LockedUntilUtc` timestamptz, 1 `CreateIndex` ; `Down` symétrique). Notification n'a pas d'outbox : aucune migration.
- **Task 8 (retry différé, 1.3, 1.4, 1.5)** : `RabbitMQIntegrationEventConsumerHost` : canaux avec publisher confirms, une file `<file>.retry.<ms>ms` par palier distinct (durable, `x-message-ttl`, DLX = exchange par défaut, routing key = `<file>`) ; arguments de `<file>` inchangés. Compteur `x-retry-count` (`int`, `long`, `short`, `byte`, `byte[]` acceptés ; 0 si absent). Échec du handler : `RemoveClaim`, puis copie confirmée (mêmes `BasicProperties` via `new BasicProperties(original)`, en-têtes copiés dont `traceparent`, `x-retry-count` incrémenté, `x-last-error` tronqué à 1 000 caractères) vers le palier `RetryDelays[min(count, last)]` ou, quand `count >= MaxRetryCount`, vers `<file>.dlq`, puis ack de l'original ; échec de la copie : `BasicNack(requeue: true)`. Message illisible (`JsonException` ou résultat null) : `RemoveClaim` et DLQ directe. `UseDeadLetterQueue = false` : journal `Error` puis ack. Le `nack(requeue: true)` immédiat est supprimé. `IntegrationEventConsumerOptions.RetryDelays` (défaut 5 s, 30 s, 2 min ; XML de `MaxRetryCount` réécrit selon D10), `IntegrationEventConsumerBuilder.WithRetryDelays(params TimeSpan[])` (refuse une liste vide et les délais ≤ 0).
- **Suppressions (D6)** : `IMessageRetryStore`, `MessageRetryStoreInMemory`, `MessageRetryStoreInMemoryTests` (6 tests). Justification : le comportement testé (compteur d'essais en mémoire par `MessageId`) disparaît, remplacé par l'en-tête `x-retry-count` ; il est couvert par les tests d'intégration 1.3 et 1.4 (Task 4, Steps 3 et 4). Aucun autre test supprimé ni affaibli. `git grep "IMessageRetryStore\|MessageRetryStoreInMemory"` ne renvoie plus rien hors `docs/` et `planning/` (traces historiques).
- **Tests** : unitaires `OutboxProcessorLeaseGuardTests` (garde de bail : lot interrompu après un bail à moitié écoulé ; lot complet sinon ; `LeaseSeconds` ≤ 0 refusé) et 4 cas ajoutés à `IntegrationEventConsumerBuilderTests` (délais par défaut, délais configurés, liste vide, délai ≤ 0). L'aide transitoire `ConsumerBuilderTestExtensions.WithRetryDelaysWhenAvailable` (réflexion) est supprimée : `ConsumerRetryAndDlqTests` appelle `WithRetryDelays` directement. `OutboxProcessorInstance` n'a pas eu besoin d'adaptation (le constructeur d'`EfCoreOutboxStore` est inchangé ; `InterceptingProxy` est générique).

### Sorties de test (Tasks 7 et 8)

- `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` : 131 réussis (Domain 50, Application 16, Infrastructure 54, Web 11), 0 échec. Infrastructure : 52 aux Tasks 5 et 6, moins 6 (D6), plus 4 (builder) et 4 (garde de bail, `Theory` comprise) = 54.
- Services producteurs, `--filter "Category!=Integration"`, 0 échec, effectifs inchangés par rapport aux Tasks 5 et 6 : Appointment 208, Billing 83, Inventory 87, MedicalRecords 68, Patient 114, Staff 91 (voir le compte rendu pour le détail par projet).
- Intégration (WSL), 12 tests : **12 réussis, 0 échec, 0 ignoré**. Passent désormais : 1.3 `Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked` (649 ms), 1.4 `Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq` (2 s), 1.6 `Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce` (5 s, 200 messages, 200 `MessageId` distincts) ; 1.1, 1.2, 1.8, 5.B.4 et les tests de fumée restent verts.

### Écarts au plan (Tasks 7 et 8)

- **Nouvelle référence de paquet** : `Healthy.Shared.Infrastructure.csproj` référence désormais `Microsoft.EntityFrameworkCore.Relational` 10.0.6 (même version que tous les services). `FromSqlRaw`, `GetTableName`, `GetColumnName` et `StoreObjectIdentifier` (lecture des noms depuis le modèle EF, exigée par le Step 1) vivent dans ce paquet, absent jusque-là ; aucun paquet tiers nouveau.
- **Copie vers la file de retry ou la DLQ par l'exchange par défaut** (`""`, routing key = nom de file) pour les deux cibles, y compris la DLQ (le plan ne précise pas l'exchange de la copie DLQ ; la file `<file>.dlq` reste liée à `healthy.dlx` comme avant, seul le chemin de la copie diffère de celui d'un `nack` sans requeue).
- **Validation de `LeaseSeconds`** dans le constructeur du processeur (levée de `InvalidOperationException` à la résolution du service) plutôt que dans `ExecuteAsync`, où une exception serait avalée par la tâche de fond.
- **Garde de bail testée en temps réel** (bail de 1 s, publication de 700 ms) : le plan ne prévoit pas d'abstraction d'horloge ; la marge (700 ms contre 500 ms) évite l'instabilité.
- **`DefaultRetryDelays`** exposé en champ statique public d'`IntegrationEventConsumerOptions` pour que le builder et les options partagent la même valeur par défaut.
- **Instantanés de modèle EF** : `ProductVersion` passe de `10.0.0` à `10.0.6` dans les 6 `*ModelSnapshot.cs` (effet de bord de la génération par les outils installés, sans autre changement que les 2 propriétés et l'index).
- **Poste WSL** : même contournement qu'aux Tasks 5 et 6 : après `rsync`, `rm ~/hs-it/global.json` dans la **copie uniquement** (SDK WSL 10.0.115 plus ancien que `global.json`) ; le dépôt n'est pas modifié.
- **Index non déclaré dans `TestMessagingDbContext`** : la base de test utilise `EnsureCreated` ; l'index n'est pas nécessaire à la preuve du bail.
- Fins de ligne et encodage conservés (CRLF pour les fichiers CRLF, LF pour `RabbitMQIntegrationEventConsumerHost.cs`, BOM conservé sur les migrations générées).

## Avancement Tasks 9 à 11

Réalisées le 19/11/2026 (steps 1 et 2 des Tasks 9 et 10 cochés ; Task 11 : step 2 coché, **step 1 partiel**, voir plus bas). Point d'arrêt 5 : **non clos**, la PR de clôture et l'exécution de la CI sont en attente d'accord de l'utilisateur. Commité dans `3d89823`.

### Task 9 : non-régression

`foreach … dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions (hors `healthy.slnx` et E2E) : **816 tests, 0 échec, 0 ignoré**.

| Solution | Projets (Domain / Application / Infrastructure / Api) | Total |
| --- | --- | --- |
| Shared | 50 / 16 / 54 / 11 (Web) | 131 |
| Appointment | 68 / 83 / 33 / 24 | 208 |
| Billing | 8 / 45 / 13 / 17 | 83 |
| Inventory | 7 / 34 / 25 / 21 | 87 |
| MedicalRecords | 4 / 30 / 17 / 17 | 68 |
| Notification | 2 / 18 / 1 / 2 | 23 |
| Patient | 8 / 50 / 34 / 22 | 114 |
| Staff | 17 / 35 / 22 / 17 | 91 |
| Gateway | 11 (un projet) | 11 |
| **Total** | | **816** |

Écart avec les **812** de l'itération 00 (Shared 129, services et Gateway 683) : **+4**. Shared : 129 - 6 (`MessageRetryStoreInMemoryTests`, D6) + 4 (`IntegrationEventConsumerBuilderTests`) + 4 (`OutboxProcessorLeaseGuardTests`, `Theory` comprise) = 131. Services et Gateway : 683 + 2 (`ProducerExchangeConfigurationTests`, Patient et Appointment) = 685. Total : 131 + 685 = 816.

Autres vérifications : `git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory" -- ':!docs' ':!planning'` : vide ; `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` : vide. Suite d'intégration sous WSL (copie fraîche, sans `global.json`) : **12 réussis, 0 échec, 0 ignoré** (32 s).

**Step 2 (migrations locales)** : `docker compose up -d` sous WSL (PostgreSQL 16, RabbitMQ 3, Keycloak ; `healthy-redis` n'a pas démarré, port 6379 déjà occupé par un conteneur étranger du poste, `redis-extranet`, non touché). `localhost:5432` est joignable depuis Windows : `dotnet ef database update` lancé depuis Windows pour les 6 services producteurs (Patient, Staff, Billing, Inventory, MedicalRecords, Appointment), migration `AddOutboxLease` appliquée sur chacun. Contrôle SQL sur les 6 bases : colonnes `LockedUntilUtc` et `LockedBy` présentes, un index sur `LockedUntilUtc`, une entrée `AddOutboxLease` dans `__EFMigrationsHistory`. Notification (hors liste du plan, sans outbox) a aussi été migrée (`InitialCreate`) pour pouvoir démarrer le service pendant la recette. À l'arrêt des travaux, les conteneurs sont **arrêtés** (`docker compose stop`) ; les volumes, donc les migrations, sont conservés.

### Task 10 : runbook

`docs/RUNBOOKS.md` : section DLQ réécrite (politique 1 + 3 retries, files `<file>.retry.<ms>ms`, lecture de `x-retry-count` et `x-last-error`, rejeu sans `x-retry-count` avec le même `MessageId`, suppression des files d'un palier abandonné) ; section outbox complétée (`LeaseSeconds`, colonnes `LockedUntilUtc` / `LockedBy`, déblocage par `UPDATE … SET "LockedUntilUtc" = NULL`, message `Lease guard: batch interrupted …`). Le texte a été corrigé après la recette (routing key d'origine à lire sur la liaison de la file principale, en-tête `x-dotnet-pub-seq-no` à ne pas copier). Le reste du fichier (en anglais, antérieur) n'est pas retraduit.

### Task 11 : recette

Détail et résultats dans [recette/iteration-01.md](../recette/iteration-01.md). Synthèse : CT automatisés (001, 002, 004, 005, 007, 008, 010) **OK** ; CT-01-003 **OK en automatisé, manuel partiel** ; CT-01-009 **OK avec écart de mode opératoire** ; **CT-01-006 non exécuté**.

### Écarts au plan (Tasks 9 à 11)

- **CT-01-006 non exécuté** : l'API Patient n'a pas pu être appelée (voir ci-dessous). Le step 1 de la Task 11 reste donc décoché. Seule une observation partielle (même `TraceId` de `outbox.publish` à `rabbitmq.consume`, sur une ligne insérée en SQL) a été faite ; elle ne vaut pas CT.
- **Authentification** : sans `Authentication:Authority`, `POST /api/patients` répond 500 (`The AuthorizationPolicy named: 'RequireReceptionistOrAbove' was not found`), alors que le README annonce l'authentification désactivée par défaut. C'est le chantier 3 (itération 03), non traité ici. La création d'un utilisateur de test dans Keycloak (API d'administration) n'a pas été autorisée : elle n'a pas été contournée.
- **CT-01-009** : ligne d'outbox insérée en SQL (payload `patient.created` camelCase, `Exchange` = `healthy.exchange`) au lieu d'une création par l'API ; le reste du scénario est celui du cahier. Délai avant le premier `AttemptCount` : plus de 25 s (bail posé pendant les nouvelles tentatives internes du publisher), environ 1 min au total.
- **CT-01-003 manuel** : le gestionnaire n'a pas pu être mis en échec par une panne de base (les gestionnaires de Notification attrapent l'erreur : `Failed to create notification …`, message acquitté, aucun retry). Le message a été rendu illisible pour atteindre la DLQ ; le rejeu a été joué selon le runbook. Le passage par les files de retry n'a pas été rejoué à la main.
- **Routing key des copies en DLQ** (découverte pendant le CT-01-003) : la copie est publiée par l'exchange par défaut ; sa routing key est celle de la DLQ, l'originale n'est pas conservée. Le runbook indique de la lire sur la liaison de la file principale. Le plan ne prévoyait pas de la conserver (voir Limites).
- **Redis** : conflit de port sur le poste (voir Step 2) ; hors périmètre de la recette.
- **Migration de Notification** appliquée en plus des 6 services du plan (nécessaire pour démarrer le service).
- Poste WSL : même contournement qu'aux Tasks 5 à 8 (`global.json` supprimé dans la copie `~/hs-it/` uniquement).
- `CLAUDE.md` non modifié (consigne) : la procédure WSL sans `global.json` reste à y reporter par l'utilisateur. *(Traité par la revue 1, REV-01-005 : le SDK 10.0.403 est désormais installé sous WSL et la procédure est corrigée dans le plan et la recette ; le texte proposé pour `CLAUDE.md` figure dans la section « Revue 1 ».)*
- **Non fait, en attente d'accord de l'utilisateur** : PR de clôture vers `develop` et exécution du workflow `ci.yml` (Task 1b steps 4 et 5, critère d'acceptation CI).

## État constaté (19/11/2026, commit `3d89823`, avant les corrections de la revue 1)

- Tests unitaires : 816 réussis, 0 échec (Shared 131, services et Gateway 685) ; écart avec l'itération 00 expliqué ci-dessus.
- Tests d'intégration sous WSL : 12 réussis, 0 échec, 0 ignoré. Les 6 tests rouges de la Task 4 (1.1, 1.2, 1.3, 1.4/1.5, 1.6, 1.8) sont verts ; 5.B.4 et la garde de harnais sont restés verts.
- Défauts 1.1 à 1.6, 1.8 et 1.9 : corrigés dans le code et prouvés par un test vert. **1.7** (span englobant l'envoi, `traceparent` injecté même sans listener) : code livré, **sans test automatisé** ; CT-01-006 non exécuté. *(Depuis la revue 1 : maillon outbox vers message prouvé par un test, et défaut de propagation sans listener corrigé, voir REV-01-011.)*
- Migrations : appliquées sur l'environnement local pour les 6 services producteurs.
- Runbook et catalogue à jour ; **validation du runbook par l'utilisateur en attente**.
- **CI : jamais exécutée.** Le workflow `.github/workflows/ci.yml` n'a pas été poussé ; sa syntaxe n'est pas validée par GitHub ; les jobs `backend`, `integration` et `frontend` n'ont donc jamais tourné. Le critère d'acceptation CI reste ouvert.
- Commité (`90809f7`, `3d89823`) ; la revue 1 (REV-01-001 à 014) a été rendue ensuite : voir la section « Revue 1 » ci-dessous.

## Revue 1 (19/11/2026) : traitement des constats

Document : [revues/iteration-01-revue-1.md](../revues/iteration-01-revue-1.md) (REV-01-001 à REV-01-014, verdict « Corrections requises »). Corrections appliquées dans l'arbre de travail, **non commitées** (relecture de l'utilisateur d'abord). Les correctifs de code ont commencé par un test rouge (voir la colonne « Preuve »).

| Constat | Gravité | Traitement | Preuve |
| --- | --- | --- | --- |
| REV-01-001 | Majeur | **Corrigé.** `OutboxProcessorHostedService` : chaque publication reçoit un jeton lié, annulé à `lease/2 - temps écoulé` ; à l'annulation (jeton du lot non annulé), journal `Warning`, arrêt du lot, **sans** `MarkFailedAsync`. `IOutboxStore` : `MarkProcessedAsync(id, instanceId, ct)` et `MarkFailedAsync(id, instanceId, error, ct)` (signatures changées, tests Moq adaptés sans affaiblissement). `EfCoreOutboxStore` : `ExecuteUpdateAsync` ; `MarkFailedAsync` seulement si `LockedBy = instanceId` et `ProcessedAtUtc IS NULL` ; `MarkProcessedAsync` marque toujours la ligne mais ne libère que son propre bail. D5, catalogue (§1) et runbook mis à jour | Test unitaire `Given_PublicationOutlastingHalfLease_…` **rouge puis vert** (échec constaté : la publication n'était jamais annulée) ; tests d'intégration `OutboxStoreLeaseOwnershipTests` (5 tests). Écart : ces 5 tests d'intégration n'ont pas été observés rouges (la signature a changé avec le correctif, ils ne compilent pas contre l'ancien code) |
| REV-01-002 | Majeur | **Corrigé.** `ForwardAsync` publie avec `mandatory: true` ; `PublishReturnException` est attrapée par le `catch` existant (requeue, journal). Écart à D3 (qui ne concernait que le publisher) consigné dans D11. Runbook : ne supprimer une ancienne file qu'une fois toutes les instances redémarrées | Test d'intégration `Given_MissingRetryQueue_…` : **rouge** avec `mandatory: false` (message perdu), vert avec `true`. Complété par REV-01-015 (boucle de requeue, voir « Revue 2 ») |
| REV-01-003 | Majeur | **Corrigé.** `///` traduits en français : consumer host, `EfCoreOutboxStore`, `IOutboxStore`, `OutboxProcessorHostedService`, `IMessagePublisher`, `IOutboxWriter` (résumés entièrement réécrits) ; coquille « dés » corrigée ; `IOutboxStore` réécrit en français pour toute l'interface | `dotnet build` : 0 erreur |
| REV-01-004 | Majeur | **Corrigé** (voir écart de langue). `README.md` : retry différé par palier, `MaxRetryCount`, DLQ par copie confirmée, message illisible, `WithRetryDelays`, renvoi vers le catalogue §5 et le runbook ; `LeaseSeconds` et multi-instance dans la politique d'outbox | `grep` : plus de « nack'd with requeue » ni de « max delivery attempts » |
| REV-01-005 | Majeur | **Corrigé par l'option recommandée, sauf `CLAUDE.md`.** SDK 10.0.403 installé sous WSL en espace utilisateur (`dotnet-install.sh --install-dir ~/.dotnet`, aucun `sudo`) ; plan (« Exécution des tests d'intégration ») et prérequis 1 du cahier de recette complétés. **`CLAUDE.md` non modifié** (la revue exige l'accord de l'utilisateur) : texte proposé ci-dessous | La suite d'intégration a été exécutée sous WSL **avec** `global.json` (`dotnet --version` : 10.0.403), sans suppression du fichier. **Soldé hors dépôt le 19/11/2026** : l'utilisateur a ajouté l'export de `DOTNET_ROOT` et du `PATH` vers `~/.dotnet` dans `~/.profile` sous WSL ; la commande de `CLAUDE.md` fonctionne telle quelle (`dotnet --version` : 10.0.403). |
| REV-01-006 | Mineur | **Corrigé.** Mention « cible » retirée du catalogue ; 1.1 à 1.6, 1.8, 1.9 « Corrigé (itération 01, test …) » ; 1.7 « Code livré, maillon HTTP : CT-01-006 non exécuté (réserve) » ; `x-last-error` posé sur chaque copie, routing key de la copie = file cible | `grep cible` : seules les occurrences du mot « cible » (file cible) restent |
| REV-01-007 | Mineur | **Corrigé.** Statuts « commité (`3d89823`), revue 1 en cours » (note, `docs/realisation/README.md`, `planning/README.md`, `PLAN_DE_TRAVAIL.md`) ; Step 4 de la Task 3 corrigée ; nommage `<file>.retry.<délai en ms>ms` ; commande `git grep` corrigée (`-- ':!docs' ':!planning'`) dans la note et le plan | `git grep` corrigé : vide |
| REV-01-008 | Mineur | **Corrigé.** `ReadRetryCount` renvoie `Math.Max(0, …)` ; il est `internal` (`InternalsVisibleTo` pour `Healthy.Shared.Infrastructure.Tests`) ; le constructeur du consumer host lève `InvalidOperationException` si `MaxRetryCount > 0` et `RetryDelays` est vide ou contient un délai ≤ 0 | Tests `RabbitMQIntegrationEventConsumerHostTests` (9 cas), dont `Given_NegativeRetryCountHeader_…` et `Given_EmptyRetryDelays_…` (compilation rouge avant correctif) |
| REV-01-009 | Mineur | **Corrigé dans cette itération** (pas de report). Le gestionnaire reste dans le `try` d'échec ; `MarkProcessed` puis l'ack passent dans `CompleteAfterSuccessAsync`, qui journalise un échec sans `RemoveClaim` ni retry | Test d'intégration `Given_HandlerSucceededButMarkProcessedFails_…` : **rouge** (gestionnaire appelé deux fois) avant, vert après |
| REV-01-010 | Mineur | **Corrigé.** Trois tests ajoutés à `ConsumerRetryAndDlqTests` : `Given_PermanentHandlerFailure_…` (4 appels, `x-retry-count` = 3), `Given_UnreadableBody_…` (aucun appel, files de retry vides, `x-retry-count` = 0, `x-last-error`), `Given_ExistingQueuesFromPreviousVersion_…` (files à DLX historique, pas de `PRECONDITION_FAILED`). Le chemin `UseDeadLetterQueue = false` n'est **pas** testé (le constat ne le demandait pas dans la correction attendue). Aide ajoutée : `RabbitMqTestClient.DeclareQueueAsync` | Suite d'intégration : 12 initiaux + 11 nouveaux (voir ci-dessous) ; tests verts dès l'écriture (comportement déjà correct, caractérisation) |
| REV-01-011 | Mineur | **Corrigé, et défaut réel trouvé.** Test `Given_OutboxRowWithTraceParent_…` ajouté (`OutboxTestData.SeedAsync` accepte un `traceParent`) : il était **rouge**. Sans listener, `StartActivity("outbox.publish")` renvoie `null` et le `trace-id` de la ligne était perdu (le repli sur `Activity.Current` du publisher ne voyait rien). Correctif (hors texte de la revue, nécessaire à la preuve) : `StartPublishActivity` crée une `Activity` locale, fille du contexte stocké, quand la source n'a pas de listener. Matrice : 1.7 passe à « Auto (partiel) + Manuel » ; la réserve CT-01-006 ne porte plus que sur le maillon HTTP | Rouge constaté sous WSL (en-tête `traceparent` absent), vert après correctif |
| REV-01-012 | Mineur | **Corrigé.** Runbook : requête de déblocage filtrée par `LockedBy`, avertissement, requête de relevé des identifiants | `grep '"LockedBy" = ' docs/RUNBOOKS.md` |
| REV-01-013 | Mineur | **Corrigé.** Les 3 tests du builder renommés selon la convention (`Given_RetryDelays_When_Building_Then_OptionsCarryConfiguredDelays`, `Given_NoDelay_When_ConfiguringRetryDelays_Then_Throws`, `Given_NonPositiveDelay_When_ConfiguringRetryDelays_Then_Throws`) | Aucun test supprimé ni affaibli |
| REV-01-014 | Mineur | **Corrigé.** `DefaultRetryDelays` exposé en `IReadOnlyList<TimeSpan>` (`Array.AsReadOnly`), `WithRetryDelays` copie les délais ; `IntegrationEventJson.Options` figé par `MakeReadOnly(populateMissingResolver: true)` ; XML de `UseDeadLetterQueue` réécrit en français (copie confirmée, DLX conservé pour compatibilité) | Tests `Given_DefaultOptions_When_MutatingDefaultRetryDelays_Then_NotPossible`, `Given_CallerArray_When_MutatedAfterConfiguring_Then_OptionsAreUnchanged`, `Given_SharedJsonOptions_When_Read_Then_AreReadOnly` |

### Validations après corrections

- `dotnet build Healthy.Shared/Healthy.Shared.slnx` : 0 erreur.
- `dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions : **829 réussis, 0 échec** (Shared 144 = 50 / 16 / 67 / 11, soit +13 ; services et Gateway inchangés, 685).
- Suite d'intégration sous WSL (SDK 10.0.403, `global.json` conservé) : **23 réussis, 0 échec** (12 initiaux + 11 nouveaux).

### Écarts et décisions de la revue 1

- **Signatures de `IOutboxStore`** : `instanceId` ajouté aux deux méthodes (`MarkProcessedAsync` aussi, pour ne libérer que son propre bail) ; les mocks du test de garde de bail ont été adaptés (aucun affaiblissement).
- **Langue du paragraphe README** : arbitrée par l'utilisateur le 19/11/2026 ; les deux puces de messagerie (politique d'échec de l'outbox, consommateur) du `README.md` sont passées en français (voir « Revue 2 »).
- **REV-01-005 soldé hors dépôt** (19/11/2026) : l'utilisateur a ajouté l'export de `DOTNET_ROOT=$HOME/.dotnet` et de `PATH=$HOME/.dotnet:$PATH` dans `~/.profile` sous WSL ; `wsl bash -lc 'cd /mnt/c/Cheick/healthy && dotnet --version'` renvoie 10.0.403 et la commande de `CLAUDE.md` fonctionne telle quelle. `CLAUDE.md` n'est donc pas modifié, et le contournement (export dans la commande) n'a plus lieu d'être.
- **Installation du SDK sous WSL** : `~/.dotnet` (espace utilisateur), exporté par `~/.profile` (voir ci-dessus).
- **Pas de nouveau projet de tests d'intégration** : `ci.yml` inchangé (les nouveaux tests sont dans le projet déjà couvert par le job `integration`).
- **Test `Given_MissingRetryQueue_…`** : l'assertion `>= 2` appels, qui figeait la boucle de requeue, est remplacée (REV-01-015, voir « Revue 2 ») par une assertion bornée ; justification écrite ci-dessous.
- **Hors périmètre non traité** : Task 1b steps 4 et 5 (CI) ; chemin `UseDeadLetterQueue = false` non testé. Réserves de recette acceptées par l'utilisateur le 19/11/2026 (voir « Revue 2 »).

## Revue 2 (19/11/2026) : traitement des constats

Document : [revues/iteration-01-revue-2.md](../revues/iteration-01-revue-2.md) (REV-01-015 à REV-01-018). Décisions de l'utilisateur intégrées au même lot : langue du README, réserves de recette, REV-01-005 (voir ci-dessous).

| Constat | Gravité | Traitement | Preuve |
| --- | --- | --- | --- |
| REV-01-015 | Majeur | **Corrigé** par la correction proposée. `RabbitMQIntegrationEventConsumerHost` : la déclaration de la file de retry (`DeclareRetryQueueAsync`) et celle de la DLQ avec son exchange et sa liaison (`DeclareDeadLetterQueueAsync`) sont extraites de `StartAsync` (mêmes arguments, appelées aussi au démarrage). `ForwardAsync` reçoit un délégué de redéclaration : sur `PublishReturnException`, il redéclare la file cible puis retente la copie **une seule fois**, puis acquitte l'original si la copie est confirmée. Si la copie reste non confirmée (redéclaration impossible, nack, canal fermé), l'original n'est jamais acquitté (D11) : journal `Critical`, attente bornée de 1 s (`RequeueDelayOnCopyFailure`), puis `nack(requeue: true)`. Runbook, catalogue §5 et D11 mis à jour | `Given_MissingRetryQueue_…` (renommé `…_QueueIsRecreatedAndHandlerCalledMaxRetryPlusOneTimes`) et nouveau `Given_MissingDeadLetterQueue_When_RetriesExhausted_Then_DlqIsRecreatedAndHandlerCalledMaxRetryPlusOneTimes` : **rouges** avant le correctif (boucle : le premier échoue à l'attente d'une DLQ à 1 message, le second sur une DLQ absente), **verts** après ; rouges de nouveau si l'appel de redéclaration est neutralisé (mutation, copie WSL) |
| REV-01-016 | Mineur | **Corrigé.** `RabbitMQMessagePublisher` : le jeton est propagé de `PublishCoreAsync` (jeton du rappel Polly) à `GetChannelAsync`, `EnsureConnectionAsync`, `EnsureChannelAsync`, `WaitAsync` des deux sémaphores, `CreateConnectionAsync`, `CreateChannelAsync` et `ExchangeDeclareAsync`. Les appels du constructeur n'ont pas de jeton (démarrage). **Limite résiduelle consignée** : `TryDisposeConnectionAsync` (fermeture d'une ancienne connexion rompue, `CloseAsync`) et le gestionnaire `OnConnectionShutdownAsync` ne sont pas bornés par le jeton ; leur durée relève du délai propre au client. Catalogue (ligne « Outbox multi-instance (D5) ») mis à jour | `grep -nE "WaitAsync\(\)\|CreateConnectionAsync\(\)\|async _ =>"` : seule reste l'attente de `OnConnectionShutdownAsync` (hors chemin de publication) ; suites unitaires et d'intégration vertes. Pas de test dédié : le délai de connexion du client ne se simule pas sans courtier injoignable |
| REV-01-017 | Mineur | **Corrigé.** `///` de `RetryQueueName` traduit en français | Relecture du diff |
| REV-01-018 | Mineur | **Corrigé.** `docs/PLAN_DE_TRAVAIL.md` : statuts 1.1 à 1.6, 1.8 et 1.9 « commité (`3d89823`), revue 1 traitée ; en attente de CI » ; journal : « pas de PR » | `grep -n "en attente de revue, de commit\|ni PR ni commit" docs/PLAN_DE_TRAVAIL.md` : vide |

### Écarts et décisions de la revue 2

- **Assertion `>= 2` remplacée (justification écrite, règle 5)** : l'assertion de `Given_MissingRetryQueue_…` exigeait que le gestionnaire soit rappelé « au moins deux fois », c'est-à-dire qu'elle figeait la boucle de requeue sans limite (REV-01-015) : elle contredisait D10 (au plus `MaxRetryCount + 1` appels). Elle est remplacée par une assertion bornée : exactement 4 appels, message en DLQ, file de retry recréée, file principale vide. Le test est renommé en conséquence. Ce n'est pas un affaiblissement : la garantie vérifiée (aucun message perdu) est conservée et complétée.
- **Test de la DLQ absente** : le client de test ne sonde pas la DLQ avant sa recréation (un sondage passif d'une file absente ferme son canal, 404) ; il attend les 4 appels, laisse 2 s à une éventuelle boucle, puis vérifie 1 message en DLQ avec `x-retry-count` = 3.
- **Cas résiduel sans test** : l'échec de la redéclaration elle-même (`PRECONDITION_FAILED`) n'est pas couvert par un test d'intégration ; il est borné par le code (`Critical`, 1 s, requeue) et décrit dans le runbook et le catalogue.
- **Attente de 1 s dans le consommateur** : elle occupe le consommateur de la file concernée pendant ce délai (prefetch), uniquement dans le cas résiduel ci-dessus.
- **Piège de l'environnement de test** : la copie WSL conserve `bin`/`obj` entre deux `rsync` ; une mutation y laissait un binaire plus récent que les sources restaurées, d'où une exécution sur du code muté. Les `bin`/`obj` du projet Infrastructure sont supprimés avant chaque exécution.
- **Langue du README (décision de l'utilisateur, 19/11/2026)** : les deux puces de messagerie du `README.md` (politique d'échec de l'outbox, consommateur) sont traduites en français ; le reste du README n'est pas modifié. Elles décrivent aussi la redéclaration de la file cible.
- **Réserves de recette acceptées (décision de l'utilisateur, 19/11/2026)** : CT-01-003 (manuel partiel), CT-01-006 (non exécuté) et CT-01-009 (ligne d'outbox insérée en SQL). Consigné dans la recette. Le **step 1 de la Task 11 n'est pas coché** au-delà de ce qui est fait : CT-01-006 reste non exécuté, sa réserve est seulement acceptée.
- **REV-01-005 soldé hors dépôt (décision de l'utilisateur, 19/11/2026)** : voir « Écarts et décisions de la revue 1 ». Le plan et la recette ne présentent plus l'export comme un contournement.

### Validations après corrections de la revue 2

- `dotnet build Healthy.Shared/Healthy.Shared.slnx` : 0 erreur (4 avertissements `NU1903` préexistants).
- `dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions : **829 réussis, 0 échec** (inchangé : aucun test unitaire ajouté ou retiré).
- Suite d'intégration sous WSL (SDK 10.0.403, `global.json` conservé) : **24 réussis, 0 échec** (23 + 1 nouveau test).

## Revue 3 (19/11/2026) : traitement des constats

| Constat | Gravité | Traitement | Preuve |
| --- | --- | --- | --- |
| REV-01-019 | Mineur | **Corrigé par l'option 1 (code), sans recréation du canal.** Dans `ForwardAsync`, le `nack` (après l'attente de 1 s) est protégé par un `try/catch` : un échec (canal fermé) est journalisé en `Critical` (`Could not nack the original message after a failed copy to …; the channel is closed …`) et n'est plus propagé hors du gestionnaire. `ForwardAsync` passe de `private` à `internal` pour être testable (`InternalsVisibleTo` existant). XML, catalogue §5, runbook et D11 décrivent le comportement réel ; « par message » remplacé par « pour la file, sur l'instance » | `Given_CopyReturnedTwiceAndClosedChannel_…` (Moq : `BasicPublishAsync` lève `PublishReturnException`, `BasicNackAsync` lève `AlreadyClosedException`) : **rouge** sans le `try/catch` (l'exception sort de `ForwardAsync`), **vert** avec. `Given_CopyReturnedTwiceAndOpenChannel_…` : `nack` émis avec requeue après au moins 900 ms. Mutation M4 (suppression de `Task.Delay`) : **les deux tests rouges** (l'attente de 1 s est désormais couverte) |
| REV-01-020 | Mineur | **Corrigé** : index (`docs/realisation/README.md`, `planning/README.md` aux deux endroits) et journal de `PLAN_DE_TRAVAIL.md` mentionnent les revues 1, 2 et 3 ; CT-01-006 n'est plus une condition de clôture (réserve acceptée) ; matrice 5.B.6 cite `Given_MissingDeadLetterQueue_…` | `grep` de la revue |
| REV-01-021 | Mineur | **Corrigé** : un point ajouté avant chacune des quatre mentions en gras (recette `:75`, `:78`, `:81` ; note `:248`) | `grep` de la revue vide |

### Écarts et décisions de la revue 3

- **Limite honnête, sans recréation du canal** : si la redéclaration ferme le canal, le consommateur de la file ne reprend pas seul sur cet abonnement (le canal n'est recréé nulle part). Le courtier remet le message en file à la fermeture du canal : aucune perte, aucun original acquitté. Le journal `Critical` le signale ; l'action est dans le runbook (corriger la file, redémarrer l'instance). Ni recréation du canal ni arrêt de l'application n'ont été ajoutés : ils ne figurent pas au plan (choix d'architecture à décider), et le déclencheur reste théorique.
- **Test de l'attente de 1 s** : tests unitaires (Moq) avec une borne basse de 900 ms mesurée à l'horloge ; l'attente de 1 s n'est pas injectable (constante), le test dure donc environ 1 s chacun.
- **Cas du canal fermé non couvert en intégration** : provoquer une erreur de canal sur redéclaration d'une file absente n'est pas possible sans conditions artificielles ; le test unitaire simule le canal fermé.

### Validations après corrections de la revue 3

- `dotnet build Healthy.Shared/Healthy.Shared.slnx` : 0 erreur (4 avertissements `NU1903` préexistants).
- `dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions : **831 réussis, 0 échec** (829 + 2 nouveaux tests ; Shared Infrastructure.Tests : 69).
- Suite d'intégration sous WSL (commande de `CLAUDE.md` telle quelle, `rsync --delete`, `bin`/`obj` supprimés) : **24 réussis, 0 échec** (inchangée).

## Revue 4 (19/11/2026) : traitement des constats

| Constat | Gravité | Traitement | Preuve |
| --- | --- | --- | --- |
| REV-01-022 | Mineur | **Corrigé** : `docs/RUNBOOKS.md` ne cite plus `PRECONDITION_FAILED` pour le canal ouvert ; il figure uniquement dans le cas du canal fermé, avec la mention des deux journaux `Critical` successifs. Alignement sur le catalogue §5 | `grep -c PRECONDITION_FAILED docs/RUNBOOKS.md` = 2 (cas du canal fermé et file à arguments modifiés) ; CR = LF |
| REV-01-023 | Mineur | **Corrigé** : le second test vérifie `BasicNackAsync(7, false, true, …)` `Times.Once` ; résumé de classe complété ; `using System.Diagnostics` replacé ; `CreateHost` accepte un journal optionnel, réutilisé par les tests de `ForwardAsync` | Mutation `requeue: false` rejouée : T1 et T2 rouges (fichier restauré, `cmp` identique) |
| REV-01-024 | Mineur | **Corrigé par l'option 1 (code)** : un `CancellationTokenSource _stopping`, annulé en tête de `StopAsync`, rend l'attente de 1 s interruptible ; si l'arrêt est demandé, l'échec du `nack` est journalisé en `Information` (`the host is stopping`) au lieu du `Critical` « consumer … stopped ». Le `nack` reste tenté. Le jeton d'arrêt de l'hôte n'étant pas disponible dans `ForwardAsync` (appelé depuis un gestionnaire d'événements RabbitMQ), l'indicateur est propre à l'hôte ; il est libéré dans `Dispose` | `Given_HostStoppedDuringRequeueDelay_…` : **rouge** sur le code précédent (durée de 1 s, journal `Critical`), **vert** ensuite. T1 et T2 restent verts |

### Décision de l'utilisateur (19/11/2026)

La limite « consommateur arrêté sur l'instance après fermeture du canal » est **acceptée explicitement** pour clore l'itération 01 (condition de clôture 2 de la revue 4). Reprise automatique rattachée à l'itération 06 : `planning/iteration-06-industrialisation.md` (Task 3, Step 3) et `docs/PLAN_DE_TRAVAIL.md` (7.7).

## Limites restantes

- **Ordre non garanti** : un message en échec revient après son palier de retry, derrière les messages suivants ; plusieurs instances d'un service (outbox ou consommateurs) publient et consomment sans ordre global. Les consommateurs ne doivent pas en dépendre (idempotence : itération 02).
- **Constructeur bloquant du publisher** : `RabbitMQMessagePublisher` est un singleton qui se connecte dans son constructeur. Si le courtier est arrêté au premier usage, la résolution échoue avant `MarkFailedAsync` : `AttemptCount` n'augmente pas (la ligne n'est pas perdue et est reprise au retour du courtier). CT-01-009 ne couvre que l'arrêt **après** le démarrage ; ce scénario n'a pas été joué.
- **Échecs de gestionnaire silencieux** : les gestionnaires existants attrapent les erreurs d'écriture et laissent acquitter ; le retry différé et la DLQ ne jouent que pour une exception ou un message illisible (itération 02).
- **Routing key d'origine non conservée** sur les copies de retry et de DLQ ; l'en-tête technique `x-dotnet-pub-seq-no` est copié avec les autres.
- **`PublishAsync<T>`** garde un `MessageId` généré (non utilisé par les producteurs, qui passent par l'outbox).
- Polly : liste d'exclusion (`PublishException`, annulation) plutôt que liste blanche ; l'effet est celui du plan.
- `mandatory: false` conservé (D3) : une publication sans file liée n'échoue pas.
- **Canal fermé pendant la redéclaration** : le consommateur de la file concernée reste arrêté sur l'instance jusqu'à son redémarrage (REV-01-019) ; l'attente de 1 s n'est pas injectable.
- Tout changement de `RetryDelays` laisse les anciennes files de retry en place (suppression manuelle, runbook).
- Authentification désactivée = 500 sur les routes à politique (chantier 3).
- CI exécutée sur la PR #3 (jobs verts, 20/11/2026) ; durée et coût des jobs non consignés.

## Décision de sortie proposée

Proposition initiale (état au 19/11/2026 ; état final dans la section « Clôture » ci-dessous) : l'itération 01 peut être déclarée close quand :

1. le diff (Tasks 1b à 11) a été relu, puis commité sur accord explicite ;
2. la PR vers `develop` est ouverte et les jobs `backend`, `integration` et `frontend` sont verts (critère d'acceptation CI, D12) ;
3. CT-01-006 est joué (jeton Keycloak ou environnement avec authentification adaptée), ou sa réserve est acceptée explicitement (**acceptée le 19/11/2026**) ;
4. les réserves de recette sont acceptées : CT-01-003 manuel partiel, CT-01-009 par ligne d'outbox SQL (**acceptées le 19/11/2026**) ;
5. le runbook et le catalogue sont validés ;
6. les limites ci-dessus sont acceptées (ordre, constructeur du publisher, échecs silencieux reportés à l'itération 02) ; en particulier la limite « le consommateur d'une file ne reprend pas seul après la fermeture de son canal (aucun message perdu, le courtier remet en file ; redémarrage de l'instance requis) » : **acceptée par l'utilisateur le 19/11/2026**, reprise automatique reportée à l'itération 06 (7.7).

L'itération 02 s'appuie sur des `MessageId` stables et sur un claim libéré à chaque retry et avant la DLQ.

## Clôture (20/11/2026)

- **Fusion** : la PR #3 (`iteration/01-messagerie-fiable`) est fusionnée dans `develop` ; commit de fusion `61bac0d`, contenu `e9df1fe`. Branche de trace : `docs/cloture-iteration-01`.
- **CI** (fait communiqué par l'utilisateur) : les jobs `backend`, `integration` et `frontend` sont verts sur la PR #3 ; les tests d'intégration y ont été exécutés. Les nombres de tests par job et la durée totale ne sont pas consignés (non vérifiés ici). Dernière validation locale consignée : 831 tests unitaires, 24 tests d'intégration (WSL), tous verts.
- **Task 1b, Step 4 (écart)** : le plan prévoyait de lancer le workflow à la main sur l'état de départ, avant les tests rouges. La branche n'a été poussée qu'à la fin ; la CI a donc tourné sur la PR (état final). L'objectif (CI verte avant fusion) est atteint ; la vérification sur l'état de départ n'a pas eu lieu.
- **Task 1b, Step 5** : l'utilisateur accepte de rendre les checks `backend`, `integration` et `frontend` obligatoires sur `develop` ; réglage GitHub **à faire par l'utilisateur**, **non fait** à la date de clôture.
- **Validations de l'utilisateur** : `docs/RUNBOOKS.md` et `docs/events/catalogue-evenements.md` validés.
- **Réserves acceptées (19/11/2026)** : CT-01-003 (manuel partiel), CT-01-006 (non exécuté, jamais rejoué), CT-01-009 (ligne d'outbox insérée en SQL) ; limite « consommateur arrêté après fermeture du canal » reportée à l'itération 06 (7.7). Revues 1 à 4 soldées, verdict final « Conforme ».

### Décision de sortie (état final)

| # | Condition | État |
| --- | --- | --- |
| 1 | Diff relu et commité sur accord | Fait (`3d89823`, `e9df1fe`) |
| 2 | PR vers `develop` ouverte, jobs `backend`, `integration`, `frontend` verts | Fait (PR #3, CI verte) |
| 3 | CT-01-006 joué ou réserve acceptée | Réserve acceptée (19/11/2026), non joué |
| 4 | Réserves de recette acceptées | Fait (19/11/2026) |
| 5 | Runbook et catalogue validés | Fait (20/11/2026) |
| 6 | Limites acceptées | Fait (19/11/2026) ; reprise automatique du consommateur : itération 06 (7.7) |

**L'itération 01 est close**, fusionnée dans `develop` (`61bac0d`). Reste hors dépôt : rendre les checks obligatoires sur `develop` (utilisateur).
