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
| D5 | Bail sur l'outbox (`LockedUntilUtc`, `LockedBy`), réservation atomique `FOR UPDATE SKIP LOCKED`, **garde de bail** à mi-bail | Sûr en multi-instance, sans transaction longue ; la garde évite les doublons quand un lot dépasse le bail |
| D6 | `MessageRetryStoreInMemory` et `IMessageRetryStore` supprimés | Remplacés par `x-retry-count` |
| D7 | Rejeu DLQ : republier **sans** `x-retry-count` (procédure du runbook) | Suffisant à ce stade |
| D8 | (1.9) `IOutboxWriter.EnqueueAsync` perd son paramètre `exchange` ; `EfCoreOutboxWriter` lit `RabbitMQ:ExchangeName` | Un seul point de lecture ; aucune dépendance Application vers Infrastructure |
| D9 | (1.8) `IntegrationEventJson.Options` dans `Healthy.Shared.IntegrationEvents` : camelCase en écriture, lecture insensible à la casse | Messages en file déjà en camelCase ; le test de fumée PascalCase reste valide |
| D10 | `MaxRetryCount` = nombre de retries après la première tentative (4 appels au plus avec la valeur 3) | Aligne le compteur sur les paliers de `RetryDelays` |
| D11 | Message illisible directement en DLQ ; `UseDeadLetterQueue = false` : journalisé en `Error` puis acquitté ; copie confirmée **avant** l'ack, échec de copie : `nack(requeue: true)` | Un message illisible ne guérit pas ; aucun message perdu entre la copie et l'ack |

## Validations attendues

```powershell
dotnet build Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory"   # attendu : vide
git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"   # attendu : vide
```

Suite d'intégration : sous WSL, voir « Exécution des tests d'intégration » du plan.

## Avancement Task 1

Livré : cette note et la section « Iteration 01 » de `docs/realisation/README.md`.

## Avancement Task 2

Livré : `docs/realisation/recette/iteration-01.md` (CT-01-001 à CT-01-010, état « à exécuter ») et `docs/realisation/recette/matrice-tracabilite.md` (défauts 1.1 à 1.9 et 5.B.4 vers CT et tests automatisés).

## Avancement Task 3

Livré (steps 1 à 3b) : `docs/events/catalogue-evenements.md` mis à jour **avant le code** : enveloppe (`MessageId` stable, en-têtes `x-retry-count` et `x-last-error`, JSON camelCase lu sans tenir compte de la casse), topologie (files `<file>.retry.<délai en ms>ms`, `<file>.dlq`), garanties (at-least-once avec confirms, 1 tentative + 3 retries, DLQ, message illisible), défauts 1.8 et 1.9 passés à « corrigé » (cible), exchange configurable.

**Step 4 non cochée** : validation du contrat et des décisions D4, D5, D8 à D11 par l'utilisateur, au point d'arrêt 1 (soumise par l'orchestrateur).

Convention adoptée dans le catalogue : les sections décrivent l'état **cible** de l'itération 01 ; les lignes du §5 portent la mention « corrigé par l'itération 01 (cible, voir note) » tant que les tâches 5 à 8 ne sont pas livrées. Le statut réel est tenu par cette note et par le plan de travail.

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
