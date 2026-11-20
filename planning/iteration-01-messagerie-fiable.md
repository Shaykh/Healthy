# Iteration 01 - Messagerie fiable

**Goal:** Garantir qu'un événement validé en base est publié au moins une fois, avec un identifiant stable, et qu'un message en échec est réessayé avec délai, puis mis en DLQ de façon rejouable. Poser d'abord une CI minimale qui protège `develop` dès cette itération.
**Architecture:** Modifications concentrées dans `Healthy.Shared.Infrastructure` (publisher, outbox, consommateur), `Healthy.Shared.Application` (`IOutboxWriter`, `IMessagePublisher`), `Healthy.Shared.IntegrationEvents` (options JSON communes), les 16 gestionnaires producteurs et une migration EF par service producteur (colonnes de bail de l'outbox). CI : un workflow GitHub Actions à la racine (`.github/workflows/ci.yml`) et un `global.json`.
**Tech Stack:** .NET 10, RabbitMQ.Client 7.2.1 (publisher confirms), EF Core 10 / Npgsql, Polly, Testcontainers, GitHub Actions.
**Reference executable:** `Healthy.Shared/src/Healthy.Shared.Infrastructure/{Messaging,Outbox}/` ; contrats : `docs/events/catalogue-evenements.md`, `docs/RUNBOOKS.md`, `docs/PLAN_DE_TRAVAIL.md` § chantier 1.

## Analyse de l'itération 00

L'itération 00 est close le 19/11/2026 (commits `7751928`, `a30780f`, `13ed5f8`). Elle fournit :

- dans `Healthy.Shared.Testing` :
  - `PostgreSqlFixture` (`CreateDatabaseAsync`, `MigrateAsync<TContext>` statique, jamais appelé) ;
  - `RabbitMqFixture` (image `rabbitmq:3-management-alpine`, port de management publié, statistiques échantillonnées à 100 ms) ;
  - `RabbitMqTestClient` (dont `DeleteQueueAsync` / `DeleteExchangeAsync`) et `RabbitMqManagementClient.WaitForAcknowledgementAsync` (attente d'un ack constaté côté courtier, REV-00-010) ;
  - `MessagingTestNames` (exchange, files et DLQ uniques par test, jamais `healthy.exchange`) ;
  - `IntegrationEventPayload.Serialize` (format producteur, camelCase) et `Eventually.AssertAsync` (attente active) ;
- dans `Healthy.Shared.Infrastructure.IntegrationTests` : `TestMessagingDbContext` (implémente `IHasOutbox` et `IProcessedMessageStoreDbContext`, schéma créé par `EnsureCreatedAsync`) et `SmokeTests` ;
- le catalogue d'événements validé, qui décrit l'existant et ses limites 1.1 à 1.9.

État constaté à la clôture :

- 812 tests unitaires au vert (Shared 129, services et Gateway 683) ;
- tests d'intégration **sous WSL uniquement** : 4 réussis, 1 ignoré. Le test ignoré, `Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent`, reproduit le défaut 1.8 (`received.PatientId` = `Guid.Empty`) ;
- le test de consommation actif publie **volontairement en PascalCase** (voir D9) ;
- aucun correctif applicatif livré ; défauts 1.8 et 1.9 reportés ici.

Constats sur le code, qui orientent les décisions ci-dessous :

- `RabbitMQIntegrationEventConsumerHost` libère le claim (`RemoveClaim`) dans le `catch` de chaque échec, mais pas avant l'envoi en DLQ (défaut 1.3) ;
- `RabbitMQMessagePublisher` est un **singleton qui se connecte dans son constructeur** : si le broker est arrêté au premier usage, la résolution échoue avant tout `MarkFailedAsync` (voir Risques) ;
- `IMessagePublisher.PublishAsync<T>` n'est appelé nulle part et sérialise en PascalCase ;
- `EfCoreOutboxWriter` est enregistré en scoped dans les 6 services producteurs.

Constat sur la chaîne de livraison (19/11/2026) : **aucune CI** sur aucune branche (`.github/` absent, pas de `global.json`, pas de Dockerfile). Les tests ne sont exécutés qu'à la main, et les tests d'intégration seulement sous WSL. Les itérations 01 à 05 modifient en profondeur la messagerie, l'authentification et le pipeline CQRS : les livrer sans contrôle automatique n'est pas acceptable. La CI minimale est donc posée ici (Task 1b) ; l'industrialisation complète reste à l'itération 06.

## Exécution des tests d'intégration

Docker n'est disponible que sous WSL sur le poste de développement. Toute commande de ce plan portant `--filter "Category=Integration"` s'exécute ainsi :

```powershell
wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj /mnt/c/Cheick/healthy/ ~/hs-it/ && cd ~/hs-it/Healthy.Shared && dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"'
```

**Prérequis WSL** : le SDK exigé par `global.json` (10.0.403) doit être installé sous WSL, sans quoi `dotnet` échoue dans la copie (le SDK 10.0.115 du paquet Ubuntu ne convient pas : `latestFeature` ne descend pas de la bande 4xx à la bande 1xx). Installation utilisateur : `wsl bash -lc 'curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --version 10.0.403 --install-dir ~/.dotnet'`, puis exporter `DOTNET_ROOT=$HOME/.dotnet` et `PATH=$HOME/.dotnet:$PATH` (fait dans `~/.profile` sur ce poste : `wsl bash -lc 'cd /mnt/c/Cheick/healthy && dotnet --version'` affiche `10.0.403`). Ne pas supprimer `global.json` dans la copie : cela ferait tourner les tests locaux sur un autre SDK que la CI (décision D14).

Il en va de même de `docker compose up -d` (Task 9). Vérifier ensuite que `dotnet ef database update`, lancé depuis Windows, atteint le PostgreSQL de WSL (`localhost:5432`) ; sinon, l'exécuter depuis WSL.

Une fois la Task 1b livrée, la CI (job `integration`, runner `ubuntu-latest` avec Docker) **fait foi** pour les tests d'intégration ; l'exécution sous WSL reste le moyen d'itérer en local.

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
- test de caractérisation de l'outbox transactionnelle (5.B.4) ;
- runbook DLQ ;
- catalogue ;
- **CI minimale** (6.1, partie socle, décision utilisateur du 19/11/2026) et `global.json` (avancé de l'itération 06).

**Exclus :**

- industrialisation complète de la chaîne (itération 06) : Central Package Management, seuils de qualité, CodeQL, Dependabot, audit des vulnérabilités, images Docker publiées, release ;
- idempotence métier des handlers (itération 02) ;
- store durable pour MedicalRecords et Notification (02) ;
- ordre strict des messages par agrégat (limite documentée) ;
- connexion paresseuse du publisher (constructeur bloquant, voir Risques).

### Choix de cadrage

| ID | Décision | Alternatives écartées | Justification |
| --- | --- | --- | --- |
| D1 | `MessageId` AMQP = `Id` de la ligne d'outbox | `EventId` de l'`IntegrationEvent` (oblige à désérialiser le payload) | L'Id d'outbox est unique par événement et déjà disponible dans `OutboxMessageRecord` |
| D2 | Publisher confirms activés (`CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true)`) ; `BasicPublishAsync` lève une exception sur nack | Transactions AMQP (lentes, dépréciées dans l'usage) | Standard RabbitMQ pour la fiabilité côté producteur |
| D3 | `mandatory: false` conservé | `mandatory: true` (piste initiale du plan de travail, ligne 1.2) | 8 événements n'ont pas de consommateur (catalogue §2.1) : par conception (README), ils seraient tous rejetés |
| D4 | Retry différé par **une file de retry par palier**, à TTL fixé sur la file : `<file>.retry.5000ms`, `<file>.retry.30000ms`, `<file>.retry.120000ms` (nom dérivé du délai en millisecondes : aucune collision pour des délais inférieurs à 1 s ; choix validé par l'utilisateur le 19/11/2026), chacune avec `x-message-ttl` = délai, `x-dead-letter-exchange = ""` et `x-dead-letter-routing-key = <file>`. En cas d'échec, le consommateur republie une copie dans la file du palier `RetryDelays[min(count, last)]` avec l'en-tête `x-retry-count` incrémenté, puis acquitte l'original. Au-delà de `MaxRetryCount`, copie dans `<file>.dlq` puis ack. | File unique `<file>.retry` avec `Expiration` par message (RabbitMQ n'expire que le message en tête : un message à 2 min bloque un message à 5 s placé derrière lui) ; plugin `rabbitmq_delayed_message_exchange` (absent de l'image) ; quorum queues + `x-delivery-limit` (recréation des files existantes, PRECONDITION_FAILED) ; `x-death` (piste initiale du plan de travail, ligne 1.5 : incompatible avec une republication explicite) | Délais réels égaux aux délais configurés, même sous charge ; aucun plugin ; arguments des files principales inchangés ; le compteur voyage avec le message (fin du store en mémoire, 1.5). Nommer la file par son délai évite tout PRECONDITION_FAILED si les délais changent (une nouvelle file est créée, l'ancienne est supprimée à la main, voir le runbook) |
| D5 | Bail sur l'outbox : colonnes `LockedUntilUtc` et `LockedBy` ; réservation atomique `UPDATE … WHERE "Id" IN (SELECT … FOR UPDATE SKIP LOCKED LIMIT n) RETURNING …`. **Garde de bail** : le processeur ne publie une ligne que s'il reste au moins la moitié du bail (horloge locale, depuis la réservation) ; sinon il arrête le lot sans publier les lignes restantes, qui seront reprises à l'expiration du bail | Transaction ouverte pendant toute la publication (verrous longs) ; verrou applicatif distribué (Redis optionnel) ; bail sans garde (un lot de 100 lignes avec retries Polly dépasse 60 s : une autre instance reprend les lignes, ce qui crée des doublons) | Sûr en multi-instance, pas de transaction longue, PostgreSQL uniquement (seul SGBD du projet) |
| D6 | `MessageRetryStoreInMemory` et `IMessageRetryStore` supprimés | Les conserver | Remplacés par l'en-tête `x-retry-count` (D4) |
| D7 | Rejeu DLQ : republier **sans** l'en-tête `x-retry-count` (procédure du runbook) ; le claim a été libéré (1.3) | Outil de rejeu dédié | Suffisant à ce stade ; un outil pourra venir plus tard |
| D8 | (1.9) `IOutboxWriter.EnqueueAsync` **perd son paramètre `exchange`** : `EnqueueAsync(string routingKey, string eventTypeName, string payloadJson, CancellationToken)`. `EfCoreOutboxWriter` lit `RabbitMQ:ExchangeName` (défaut `healthy.exchange`) via `IConfiguration` injecté | Options d'exchange injectées dans les 16 gestionnaires ; surcharge sans exchange qui conserve l'ancienne signature (le littéral resterait possible) | Les gestionnaires ne connaissent plus l'exchange : un seul point de lecture de la configuration, aucune dépendance Application → Infrastructure (règle 5.A.2), aucun constructeur de gestionnaire modifié pour 1.9 |
| D9 | (1.8) `IntegrationEventJson.Options` : `JsonNamingPolicy.CamelCase` en écriture, `PropertyNameCaseInsensitive = true` en lecture ; utilisé par les 16 gestionnaires, le consumer host **et** `RabbitMQMessagePublisher.PublishAsync<T>` | Lecture sensible à la casse | Les messages en file sont déjà en camelCase ; l'insensibilité à la casse tolère d'éventuels messages PascalCase et garde valide le test de fumée actif, qui publie volontairement en PascalCase (aucun test existant affaibli) |
| D10 | `MaxRetryCount` = nombre de **retries après la première tentative** : le gestionnaire est appelé au plus `MaxRetryCount + 1` fois (4 avec la valeur par défaut 3), puis le message part en DLQ | Conserver « nombre total de tentatives » (3 appels aujourd'hui) | Aligne le compteur sur les paliers de `RetryDelays` (3 paliers, 3 retries) ; changement de sens documenté dans le XML de l'option et dans le catalogue |
| D11 | Cas limites du consommateur : un message **non désérialisable** (`JsonException`, ou résultat null) part directement en DLQ sans retry ; si `UseDeadLetterQueue = false`, un message qui épuise ses retries est journalisé en `Error` puis acquitté (perdu, comme aujourd'hui un nack sans DLX) ; la copie vers `.retry` ou `.dlq` est publiée sur un canal à confirms, **avant** l'ack de l'original. Si cette publication échoue, l'original est rejeté avec `requeue: true` | Retenter un message illisible ; ack de l'original avant la copie | Un message illisible ne guérit pas avec le temps ; la copie confirmée avant l'ack garantit qu'aucun message n'est perdu entre les deux |
| D12 | CI minimale **GitHub Actions** (plateforme confirmée le 19/11/2026), `.github/workflows/ci.yml`, déclenchée sur `pull_request` vers `develop` et `main`, `push` sur `develop` et `workflow_dispatch`. Trois jobs bloquants : `backend` (matrice des 9 solutions hors `healthy.slnx` et E2E, `dotnet test --filter "Category!=Integration"`), `integration` (`Category=Integration`, Testcontainers sur `ubuntu-latest`), `frontend` (`npm ci`, `ng build`, `ng test` en ChromeHeadless) | Attendre l'itération 06 (5 itérations sans contrôle automatique) ; un job unique séquentiel (diagnostic difficile) | Protéger dès maintenant les changements les plus risqués du plan ; la matrice isole l'échec par solution |
| D13 | Hygiène du workflow dès le départ : `permissions: contents: read` au niveau du workflow, actions **épinglées par SHA** (version en commentaire), `concurrency` avec annulation des exécutions obsolètes, `timeout-minutes` par job, cache NuGet et npm, résultats `.trx` publiés en artefacts | Les ajouter à l'itération 06 | Coût nul à la création, coûteux à rattraper ; limite la surface d'attaque de la chaîne d'approvisionnement |
| D14 | `global.json` créé ici (SDK installé, `rollForward: latestFeature`), et lu par `actions/setup-dotnet` (`global-json-file`) | Version du SDK en dur dans le workflow | Même SDK en local et en CI ; retiré de la Task 2 de l'itération 06 |
| D15 | Les tests rouges (Task 4) sont commités sur la branche d'itération ; la PR vers `develop` n'est ouverte qu'à la clôture, quand tout est vert. Pendant l'itération, la CI est lancée à la demande (`workflow_dispatch` sur `iteration/01-messagerie-fiable`) | Déclencher sur chaque push de branche (CI rouge attendue pendant les points d'arrêt 1 et 2) | La CI rouge garde un sens : elle ne signale que les régressions inattendues |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Publisher fiable | `Messaging/RabbitMQMessagePublisher.cs`, `Application/Common/IMessagePublisher.cs` | Paramètre `messageId`, confirms, span correcte |
| Format et exchange communs | `Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs`, `Application/Common/IOutboxWriter.cs`, `Outbox/EfCoreOutboxWriter.cs`, 16 gestionnaires producteurs | camelCase partout, exchange issu de la configuration |
| Outbox avec bail | `Outbox/EfCoreOutboxStore.cs`, `OutboxMessage.cs`, `OutboxProcessorHostedService.cs`, `OutboxProcessorOptions.cs` | Réservation atomique, garde de bail, `MessageId` = Id d'outbox |
| Consommateur avec retry différé | `Messaging/RabbitMQIntegrationEventConsumerHost.cs`, `IntegrationEventConsumerOptions.cs`, `IntegrationEventConsumerBuilder.cs` | Files `.retry.<délai>`, compteur dans l'en-tête, claim libéré à chaque échec et avant la DLQ |
| Migrations | `Healthy.{Appointment,Billing,Inventory,MedicalRecords,Patient,Staff}/src/*.Infrastructure/Migrations/*_AddOutboxLease.cs` | Colonnes `LockedUntilUtc`, `LockedBy` + index |
| Tests d'intégration | `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Messaging/`, `.../Outbox/` | Un test par défaut corrigé, plus la caractérisation 5.B.4 |
| Contrats et exploitation | `docs/events/catalogue-evenements.md`, `docs/RUNBOOKS.md` | Garanties et procédure de rejeu à jour |
| CI minimale | `.github/workflows/ci.yml`, `global.json` | Jobs `backend`, `integration`, `frontend` verts sur l'état de départ, puis sur la PR de clôture |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 01

**Files:** Create `docs/realisation/implementation-notes/iteration-01.md` ; Modify `docs/realisation/README.md`

- [x] **Step 1:** Note d'itération : référence de base `d68b040` (merge de `chore/mise_a_niveau` dans `develop`, branche `iteration/01-messagerie-fiable`), décisions D1-D11 (dont l'amendement du plan du 19/11/2026 : D4 par palier, garde de bail D5, D8 à D11), validations attendues.
- [x] **Step 2:** Section « Iteration 01 - Messagerie fiable » dans `docs/realisation/README.md` : contrats concernés (catalogue, runbook).

### Task 1b: Poser la CI minimale (6.1, partie socle)

**Files:** Create `global.json`, `.github/workflows/ci.yml` ; Modify `CLAUDE.md` (section Commandes)

- [x] **Step 1:** `global.json` (D14) : version du SDK installé (`dotnet --version`, 10.0.403 le 19/11/2026), `rollForward: latestFeature`. Vérifier que les 9 solutions compilent.
- [x] **Step 2:** `ci.yml` (D12, D13), structure attendue :

  ```yaml
  name: ci
  on:
    pull_request: { branches: [develop, main] }
    push: { branches: [develop] }
    workflow_dispatch:
  permissions: { contents: read }
  concurrency: { group: ci-${{ github.ref }}, cancel-in-progress: true }
  jobs:
    backend:      # matrice : Shared, Gateway, Appointment, Billing, Inventory, MedicalRecords, Notification, Patient, Staff
      runs-on: ubuntu-latest
      timeout-minutes: 20
      strategy: { fail-fast: false, matrix: { solution: [...] } }
      steps: checkout, setup-dotnet (global-json-file), cache NuGet,
             dotnet test Healthy.<S>/Healthy.<S>.slnx --filter "Category!=Integration" --logger trx,
             upload-artifact (*.trx)
    integration:  # Docker disponible sur ubuntu-latest
      steps: ... dotnet test Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"
    frontend:
      defaults: { run: { working-directory: Healthy.Dashboard } }
      steps: setup-node (version de .nvmrc ou de package.json), npm ci, npx ng build,
             npx ng test --watch=false --browsers=ChromeHeadless
  ```

  Chaque action référencée par son SHA de commit complet, avec la version en commentaire (`actions/checkout@<sha> # v4.x.y`).
- [x] **Step 3:** Les projets d'intégration créés plus tard (itérations 02 et 03) sont ajoutés au job `integration` par l'itération qui les crée ; le consigner dans `CLAUDE.md`.
- [x] **Step 4: Vérifier** sur l'**état de départ** (avant tout test rouge) : pousser la branche (accord explicite de l'utilisateur, action visible sur GitHub), puis lancer le workflow à la main.

  ```powershell
  git push -u origin iteration/01-messagerie-fiable
  ```

  puis, dans GitHub : Actions → ci → Run workflow sur `iteration/01-messagerie-fiable`.
  Expected : les 3 jobs sont verts ; 812 tests unitaires (même nombre qu'à l'itération 00) ; intégration : 4 réussis, 1 ignoré ; durée totale consignée dans la note (cible : moins de 15 min).
  **Fait avec écart (20/11/2026)** : la branche a été poussée et la CI a tourné sur la **PR #3**, donc sur l'état final de l'itération et non sur l'état de départ (aucune exécution manuelle du workflow avant les tests rouges). Les jobs `backend`, `integration` et `frontend` y sont verts (fait communiqué par l'utilisateur). Les nombres de tests par job et la durée totale ne sont pas consignés : non vérifiés ici.
- [x] **Step 5:** Recommander à l'utilisateur (réglage GitHub, hors dépôt) de rendre les checks `backend`, `integration` et `frontend` obligatoires sur `develop` ; consigner sa décision dans la note.
  **Décision (20/11/2026)** : l'utilisateur accepte la recommandation ; réglage **à faire par l'utilisateur** (hors dépôt), **pas encore fait** à la date de clôture.

### Task 2: Rédiger le cahier de recette

**Files:** Create `docs/realisation/recette/iteration-01.md`, `docs/realisation/recette/matrice-tracabilite.md`

- [x] **Step 1:** Un cas de test par critère d'acceptation du chantier 1 :

  | CT | Cas | Défaut | Type |
  | --- | --- | --- | --- |
  | CT-01-001 | MessageId stable lors d'une republication | 1.1 | Auto |
  | CT-01-002 | Broker refuse la publication (nack) → ligne non marquée traitée, `AttemptCount` incrémenté | 1.2 | Auto |
  | CT-01-003 | Rejeu DLQ retraité | 1.3 | Auto + Manuel (console RabbitMQ, procédure du runbook) |
  | CT-01-004 | Indisponibilité transitoire < 30 s → pas de DLQ | 1.4, 1.5 | Auto |
  | CT-01-005 | Deux processeurs → une seule publication | 1.6 | Auto |
  | CT-01-006 | Trace continue HTTP → outbox → consommateur | 1.7 | Manuel (exporteur console ou Jaeger) |
  | CT-01-007 | Événement au format producteur (camelCase) consommé avec tous ses champs | 1.8 | Auto |
  | CT-01-008 | Exchange écrit dans l'outbox = exchange configuré | 1.9 | Auto (unitaire) |
  | CT-01-009 | Broker arrêté **après** le démarrage du service (`docker stop` sous WSL) → ligne non traitée, `AttemptCount` incrémenté ; publication reprise au redémarrage du broker | 1.2 | Manuel |
  | CT-01-010 | Rollback de la transaction métier → aucune ligne d'outbox | 5.B.4 | Auto |

- [x] **Step 2:** Initialiser la matrice de traçabilité (identifiant du plan de travail → CT → test automatisé).

### Task 3: Mettre à jour le contrat avant le code

**Files:** Modify `docs/events/catalogue-evenements.md`

Le catalogue (§1 et §5) documente déjà les défauts 1.6 à 1.9 comme limites de l'existant ; cette tâche les fait évoluer.

- [x] **Step 1:** Enveloppe : `MessageId` = Id d'outbox (stable) ; en-têtes `x-retry-count` et `x-last-error` ; format JSON camelCase, lecture insensible à la casse (D9).
- [x] **Step 2:** Topologie : files `<file>.retry.<délai en ms>ms` (une par palier, `x-message-ttl`, DLX = exchange par défaut, routing key = `<file>`) et `<file>.dlq`.
- [x] **Step 3:** Garanties : at-least-once avec confirms, 1 tentative + 3 retries (5 s, 30 s, 2 min, D10), puis DLQ ; message illisible directement en DLQ (D11) ; limites restantes (ordre non garanti entre instances).
- [x] **Step 3b:** Défauts 1.8 et 1.9 : options JSON communes ; exchange lu dans la configuration par `EfCoreOutboxWriter` (D8). Les deux défauts passent de « limite de l'existant » à « corrigé » dans le §1 et le §5.
- [x] **Step 4:** Faire valider le contrat **et les décisions D4, D5, D8 à D11** par l'utilisateur (**point d'arrêt**).

### Task 4: Écrire les tests rouges

**Files:** Create, dans `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/` :

- `Messaging/PublisherReliabilityTests.cs`
- `Messaging/ConsumerRetryAndDlqTests.cs`
- `Outbox/OutboxProcessorConcurrencyTests.cs`
- `Outbox/OutboxTransactionTests.cs`

et, pour le défaut 1.9, `Outbox/ProducerExchangeConfigurationTests.cs` dans `Healthy.Patient.Infrastructure.Tests` et `Healthy.Appointment.Infrastructure.Tests`.

Pour chaque test : vérifier qu'il échoue **pour la raison du défaut visé** (et non par erreur de compilation, de délai ou d'environnement), et consigner la sortie dans la note.

- [x] **Step 1: `Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical`** (1.1)
  - publier deux fois la même ligne via `OutboxProcessorHostedService` (forcer l'échec de `MarkProcessedAsync` au premier passage avec un store décoré) ;
  - lire les deux messages et comparer `BasicProperties.MessageId` à l'Id de la ligne.
- [x] **Step 2: `Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending`** (1.2)
  - provoquer un **vrai nack** : lier à l'exchange de test une file `x-max-length = 0`, `x-overflow = reject-publish` ;
  - régler `OutboxProcessor:MaxPublishAttempts = 1` pour que le processeur ne repasse pas sur la ligne ;
  - vérifier que `ProcessedAtUtc` reste null et que `AttemptCount` = 1.
  - Rouge attendu aujourd'hui : sans confirms, la ligne est marquée traitée.
- [x] **Step 3: `Given_MessageInDlq_When_Replayed_Then_HandlerIsInvoked`** (1.3)
  - handler qui échoue toujours, puis bascule en succès ; délais de retry courts (`WithRetryDelays` de 100 ms, ou options équivalentes dans le test) ;
  - attendre l'arrivée en DLQ ;
  - republier le corps sans en-tête de retry, **avec le même `MessageId`** ;
  - vérifier que le handler est appelé.
- [x] **Step 4: `Given_TransientHandlerFailure_When_RecoveringWithinRetryBudget_Then_NoDlq`** (1.4, 1.5)
  - délais de retry courts dans le test (par exemple 200 ms, 500 ms, 1 s) ; le test ne doit pas dépendre des délais par défaut ;
  - le handler échoue lors des 3 premières tentatives puis réussit (4ᵉ appel, D10) ;
  - vérifier : DLQ vide, message traité, au moins un délai observé entre deux tentatives (horodatages du handler).
  - Rouge attendu aujourd'hui : 3 échecs immédiats puis DLQ.
- [x] **Step 5: `Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce`** (1.6)
  - 200 lignes ; 2 instances d'`OutboxProcessorHostedService` sur la même base, démarrées ensemble (`Task.WhenAll`), `BatchSize = 200` ;
  - publisher décoré qui ajoute un court délai (par exemple 10 ms) par publication, pour que les deux lots se chevauchent **à coup sûr** ;
  - attendre 200 messages, puis une période de calme (par exemple 3 s) ; vérifier qu'il en reste exactement 200, avec 200 `MessageId` distincts.
  - Rouge attendu aujourd'hui : plus de 200 messages. Si le test est vert avant correctif, renforcer le chevauchement : un test rouge n'est pas optionnel.
- [x] **Step 5b: Test rouge du défaut 1.8** (format JSON) : retirer le `Skip` du test `Given_ProducerFormatPayload_When_ConsumerHostReceivesIt_Then_HandlerGetsPopulatedEvent` (publie un payload camelCase produit par `IntegrationEventPayload.Serialize`, comme l'outbox). Il doit échouer avec `received.PatientId` à `Guid.Empty`. **Ce défaut commence par ce test rouge**, avant tout correctif.
- [x] **Step 5c: Test rouge du défaut 1.9** (exchange configurable, décision utilisateur du 19/11/2026)
  - dans les projets **`Healthy.Patient/tests/Healthy.Patient.Infrastructure.Tests`** (`PatientCreatedEventHandler`) et **`Healthy.Appointment/tests/Healthy.Appointment.Infrastructure.Tests`** (`AppointmentCancelledEventHandler`), fichier `Outbox/ProducerExchangeConfigurationTests.cs`. Ces projets référencent Application, Infrastructure et `Microsoft.EntityFrameworkCore.InMemory` ; les projets `*.Application.Tests` ne voient pas `EfCoreOutboxWriter` et ne conviennent pas ;
  - le gestionnaire réel et `EfCoreOutboxWriter` sont résolus par un `ServiceCollection` : `IConfiguration` (`RabbitMQ:ExchangeName = test.exchange`), DbContext du service sur EF InMemory (base nommée par test) enregistré comme `IHasOutbox`, `ILogger<>` ; le test compile **avant et après** le changement de signature D8 (aucun appel direct au constructeur d'`EfCoreOutboxWriter`) ;
  - appeler `Handle`, puis `SaveChangesAsync` ; vérifier que l'unique ligne d'`OutboxMessages` porte `Exchange = test.exchange`.
  - Rouge attendu aujourd'hui : `healthy.exchange`, écrit en dur par le gestionnaire. **Ce défaut commence par ce test rouge**, avant tout correctif.
- [x] **Step 5d: `Given_RolledBackTransaction_When_EnqueuingOutboxMessage_Then_NoOutboxRow`** (5.B.4, caractérisation) : écrire une ligne d'outbox dans une transaction annulée ; vérifier qu'aucune ligne n'est persistée. **Vert attendu dès l'écriture** : ce n'est pas un défaut, mais une garantie à protéger contre la régression ; le consigner comme tel.
- [x] **Step 6: Vérifier que les tests sont rouges pour la bonne raison**
  Run (WSL, voir « Exécution des tests d'intégration ») :

  ```powershell
  dotnet test tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration"
  ```

  Run (Windows) :

  ```powershell
  dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"
  dotnet test Healthy.Appointment/Healthy.Appointment.slnx --filter "Category!=Integration"
  ```

  Expected : les 6 tests d'intégration des défauts 1.1 à 1.4, 1.6 et 1.8 échouent avec un message lié au défaut visé ; les 2 tests unitaires 1.9 échouent sur `healthy.exchange` ; le test 5.B.4 et les tests de fumée actifs passent.

### Task 5: `MessageId` stable, publisher confirms, span (1.1, 1.2, 1.7)

**Files:**

- Modify: `Healthy.Shared/src/Healthy.Shared.Application/Common/IMessagePublisher.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorHostedService.cs`
- Modify: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Messaging/RabbitMQMessagePublisherTests.cs`

- [x] **Step 1:** Signature `PublishJsonAsync(string payloadJson, string exchange, string routingKey, string? messageId = null, CancellationToken ct = default)`. Si `messageId` est null, générer un GUID (compatibilité).
- [x] **Step 2:** `OutboxProcessorHostedService` passe `message.Id.ToString()`.
- [x] **Step 3:** Créer le canal avec `new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true)`. Laisser remonter `PublishException` pour que l'outbox appelle `MarkFailedAsync`. Ne pas retenter dans la pipeline Polly un nack (`PublishException`) : Polly ne retente que les erreurs de connexion ou de canal.
- [x] **Step 4:** (1.7) Englober `BasicPublishAsync` dans le `using` de l'activité `rabbitmq.publish`. Injecter le contexte de `Activity.Current` quand l'activité est null.
- [x] **Step 5: Vérifier**
  Run : `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"`, puis la suite d'intégration sous WSL.
  Expected : tests 1.1 et 1.2 verts ; tous les tests unitaires de Shared verts.

### Task 6: Format JSON commun et exchange configurable (1.8, 1.9)

**Files:**

- Create: `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/IntegrationEventJson.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs` (désérialisation)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQMessagePublisher.cs` (`PublishAsync<T>`)
- Modify: `Healthy.Shared/src/Healthy.Shared.Application/Common/IOutboxWriter.cs`, `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxWriter.cs` (D8)
- Modify: `Healthy.*/src/*.Application/DomainEvents/Handlers/*.cs` (16 gestionnaires producteurs)
- Modify: les tests unitaires des 6 services producteurs et de Shared qui construisent `EfCoreOutboxWriter` ou simulent `IOutboxWriter`

- [x] **Step 1:** (1.8) Introduire `IntegrationEventJson.Options` (D9) dans **`Healthy.Shared.IntegrationEvents`** et non dans `Healthy.Shared.Infrastructure` : les 16 gestionnaires producteurs vivent dans les projets `*.Application`, qui ne référencent que `Healthy.Shared.Application`, `Healthy.Shared.Domain` et `Healthy.Shared.IntegrationEvents` ; une référence Application → Infrastructure violerait la règle 5.A.2 (itération 04). `Healthy.Shared.Infrastructure` y accède transitivement. L'utiliser dans le consumer host (`JsonSerializer.Deserialize`), dans `PublishAsync<T>` et dans les 16 gestionnaires producteurs, à la place des options locales `JsonNamingPolicy.CamelCase`. Le test du Step 5b passe au vert, le test de fumée PascalCase reste vert.
- [x] **Step 2:** (1.9, D8) Retirer le paramètre `exchange` de `IOutboxWriter.EnqueueAsync` ; `EfCoreOutboxWriter` reçoit `IConfiguration` et lit `RabbitMQ:ExchangeName` (défaut `healthy.exchange`). Retirer le littéral des 16 gestionnaires. Les tests du Step 5c passent au vert. Les tests de services de l'itération 03 en bénéficient : `ApiFactoryBase` pourra injecter l'exchange unique de `MessagingTestNames`.
- [x] **Step 3: Vérifier**
  Run : `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` et, pour chaque service producteur (Appointment, Billing, Inventory, MedicalRecords, Patient, Staff) :

  ```powershell
  dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"
  ```

  Puis la suite d'intégration sous WSL.
  Expected : 0 échec ; tests 1.8 et 1.9 verts ; `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` ne renvoie plus rien.

### Task 7: Bail sur l'outbox (1.6)

**Files:**

- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxMessage.cs` (+ `LockedUntilUtc`, `LockedBy`)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/IOutboxStore.cs`, `EfCoreOutboxStore.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorHostedService.cs` (garde de bail)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/OutboxProcessorOptions.cs` (+ `LeaseSeconds`, défaut 60)
- Modify: la configuration EF de `OutboxMessage` dans chacun des 6 DbContext producteurs (index `(ProcessedAtUtc, LockedUntilUtc, CreatedAtUtc)`)
- Create: migration `AddOutboxLease` dans les 6 services

- [x] **Step 1:** Renommer `GetPendingAsync` en `ClaimPendingAsync(batchSize, maxAttempts, instanceId, leaseDuration, ct)`.
  - Requête : `FromSql` avec `UPDATE … SET "LockedUntilUtc" = now() + @lease, "LockedBy" = @instance WHERE "Id" IN (SELECT "Id" … WHERE "ProcessedAtUtc" IS NULL AND ("LockedUntilUtc" IS NULL OR "LockedUntilUtc" < now()) [AND "AttemptCount" < @max] ORDER BY "CreatedAtUtc" LIMIT @n FOR UPDATE SKIP LOCKED) RETURNING *`.
  - SQL non composable : `AsNoTracking()` puis matérialisation (`ToListAsync`) **avant** toute projection vers `OutboxMessageRecord`.
  - Noms de table, de schéma et de colonnes lus depuis le modèle EF (`context.Model.FindEntityType(typeof(OutboxMessage))`), jamais codés en dur.
- [x] **Step 2:** `MarkProcessedAsync` / `MarkFailedAsync` remettent `LockedUntilUtc` à null.
- [x] **Step 3:** (D5) Garde de bail dans `OutboxProcessorHostedService` : mémoriser l'instant de réservation ; avant chaque publication, si plus de la moitié de `LeaseSeconds` s'est écoulée, journaliser un avertissement et arrêter le lot. Valider au démarrage que `LeaseSeconds` > 0.
- [x] **Step 4:** Générer les 6 migrations :

  ```powershell
  cd Healthy.<Service>/src/Healthy.<Service>.Api
  dotnet ef migrations add AddOutboxLease --project ../Healthy.<Service>.Infrastructure/Healthy.<Service>.Infrastructure.csproj
  ```

  Relire chaque migration : uniquement l'ajout de 2 colonnes nullables et d'un index.
- [x] **Step 5: Vérifier**
  Run : suite d'intégration sous WSL ; `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"`.
  Expected : test 1.6 vert (200 messages, 200 MessageId distincts) ; test unitaire de la garde de bail vert.

### Task 8: Retry différé, compteur porté par le message, claim libéré (1.3, 1.4, 1.5)

**Files:**

- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/RabbitMQIntegrationEventConsumerHost.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/IntegrationEventConsumerOptions.cs` (+ `RetryDelays`, défaut `[5s, 30s, 2min]` ; XML de `MaxRetryCount` réécrit selon D10)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Messaging/IntegrationEventConsumerBuilder.cs` (+ `WithRetryDelays(params TimeSpan[])`)
- Delete: `Messaging/IMessageRetryStore.cs`, `Messaging/MessageRetryStoreInMemory.cs`, `tests/.../MessageRetryStoreInMemoryTests.cs` (suppression justifiée par D6 : le comportement testé disparaît, il est couvert par les tests des Steps 3 et 4 de la Task 4)
- Modify: `Messaging/IntegrationEventConsumerServiceCollectionExtensions.cs` (retrait de l'enregistrement du store)

- [x] **Step 1:** Créer les canaux de consommation avec publisher confirms (D11). À la déclaration de chaque abonnement, déclarer une file par palier distinct de `RetryDelays` : `<file>.retry.<délai en ms>ms` (durable, `x-message-ttl` = délai en ms, `x-dead-letter-exchange = ""`, `x-dead-letter-routing-key = <file>`). **Ne pas modifier** les arguments de `<file>` (compatibilité avec les files existantes).
- [x] **Step 2:** Lire `x-retry-count` (0 si absent ; accepter les types numériques AMQP `int`, `long`, `byte[]`).
  - Échec de désérialisation ou résultat null : `RemoveClaim(messageId)`, copie dans `<file>.dlq` avec `x-last-error`, puis ack (D11).
  - Échec du handler et `count < MaxRetryCount` : **`RemoveClaim(messageId)`** (sinon la copie, qui garde le même `MessageId`, serait acquittée sans traitement à son retour), puis republier dans `<file>.retry.<RetryDelays[min(count, last)]>` en copiant **les `BasicProperties` d'origine** (`MessageId`, `ContentType`, `Timestamp`, en-têtes dont `traceparent`) avec `x-retry-count = count + 1`, attendre la confirmation, puis acquitter l'original.
  - Échec du handler et `count >= MaxRetryCount` : `RemoveClaim(messageId)`, republier dans `<file>.dlq` avec les mêmes propriétés et l'en-tête `x-last-error` (tronqué à 1 000 caractères), attendre la confirmation, puis acquitter. Si `UseDeadLetterQueue = false` : journaliser en `Error` et acquitter (D11).
  - Échec de la republication : `BasicNackAsync(requeue: true)` de l'original (D11).
- [x] **Step 3:** Supprimer le `nack(requeue: true)` immédiat après un échec du handler.
- [x] **Step 4:** Mettre à jour `IntegrationEventConsumerBuilderTests` pour les nouvelles options.
- [x] **Step 5: Vérifier**
  Run : `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"`, puis la suite d'intégration sous WSL.
  Expected : tests 1.3 et 1.4 verts ; l'ensemble de la solution Shared au vert.

### Task 9: Non-régression des services

- [x] **Step 1:** Compiler et tester les 7 services et la Gateway (signatures d'`IMessagePublisher` et d'`IOutboxWriter` modifiées : adapter les mocks si besoin).
  Run :

  ```powershell
  foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
  ```

  Expected : 0 échec ; nombre de tests consigné dans la note et comparé aux 812 de l'itération 00 (écart expliqué : tests supprimés au titre de D6, tests ajoutés).
- [x] **Step 2:** Appliquer les migrations sur l'environnement local (`docker compose up -d` sous WSL, puis `dotnet ef database update` pour les 6 services, voir « Exécution des tests d'intégration »).

### Task 10: Mettre à jour le runbook

**Files:** Modify `docs/RUNBOOKS.md`

- [x] **Step 1:** Mettre à jour la section DLQ :
  - files `.retry.<délai en ms>ms` (une par palier) ; suppression manuelle des files d'un palier abandonné après un changement de `RetryDelays` ;
  - lecture de `x-retry-count` et `x-last-error` ;
  - **rejeu** : republier le corps, la routing key et le `MessageId` **sans** `x-retry-count`.
- [x] **Step 2:** Section outbox : colonnes `LockedUntilUtc` / `LockedBy` ; débloquer une ligne en remettant `LockedUntilUtc` à null ; message « lease guard » dans les journaux (lot interrompu, reprise automatique).

### Task 11: Jouer la campagne de recette et clôturer

**Files:** Modify `docs/realisation/recette/iteration-01.md`, `matrice-tracabilite.md`, la note `iteration-01.md`, `planning/README.md`, `docs/PLAN_DE_TRAVAIL.md` (statuts 1.1 à 1.9, 5.B.4 à 5.B.6, 6.1 « socle livré »)

- [x] **Step 1:** Exécuter les CT automatisés et les CT manuels 003, 006 et 009 ; renseigner la campagne.
  **Partiel (19/11/2026)** : CT automatisés et CT manuels 003 (partiel) et 009 joués ; **CT-01-006 non exécuté** (aucun jeton d'authentification disponible pour appeler l'API Patient). Voir la recette et la note.
  **Clôture (20/11/2026)** : réserves CT-01-003 (manuel partiel), CT-01-006 (non exécuté) et CT-01-009 (ligne d'outbox insérée en SQL) **acceptées explicitement par l'utilisateur le 19/11/2026** ; CT-01-006 n'a pas été rejoué. Les CT automatisés ont aussi tourné en CI sur la PR #3.
- [x] **Step 2:** Compléter « État constaté », « Limites restantes » (ordre non garanti, constructeur bloquant du publisher), « Décision de sortie ».

## Dépendances

- Itération 00 close (fixtures, catalogue).
- Docker sous WSL (voir « Exécution des tests d'intégration »).

## Critères d'acceptation

- [x] Un même événement republié par l'outbox porte le même `MessageId` (CT-01-001). *(preuve : CT-01-001 OK ; CI verte)*
- [x] Broker qui refuse la publication ou arrêté après le démarrage → ligne d'outbox non traitée, `AttemptCount` incrémenté (CT-01-002, CT-01-009). *(CT-01-002 OK (auto, CI verte) ; CT-01-009 joué à la main avec la réserve acceptée (ligne insérée en SQL))*
- [x] Un message rejoué depuis la DLQ est retraité (CT-01-003). *(auto OK (CI verte) ; partie manuelle partielle, réserve acceptée le 19/11/2026)*
- [x] Indisponibilité transitoire de moins de 30 s → aucun message en DLQ (CT-01-004). *(CT-01-004 OK ; CI verte)*
- [x] Deux processeurs → chaque ligne publiée une seule fois (CT-01-005). *(CT-01-005 OK ; CI verte)*
- [x] Un événement publié au format producteur (camelCase) arrive au gestionnaire avec tous ses champs renseignés (CT-01-007, défaut 1.8). *(CT-01-007 OK ; CI verte)*
- [x] Les gestionnaires producteurs n'écrivent plus d'exchange ; l'outbox porte l'exchange configuré (`RabbitMQ:ExchangeName`) (CT-01-008, défaut 1.9) ; `git grep -n '"healthy.exchange"' -- "Healthy.*/src/*Application/*"` est vide ; les tests unitaires des 6 services producteurs sont verts. *(CT-01-008 OK ; `git grep` vide constaté à la recette ; CI verte)*
- [x] Une transaction annulée ne laisse aucune ligne d'outbox (CT-01-010, 5.B.4). *(CT-01-010 OK ; CI verte)*
- [x] Aucune référence à `IMessageRetryStore` restante ; tous les tests unitaires au vert, nombre consigné et écart avec les 812 de l'itération 00 expliqué. *(831 tests unitaires verts, consignés dans la note (écart avec les 812 : tests ajoutés par l'itération) ; `git grep "IMessageRetryStore\|MessageRetryStoreInMemory" -- ':!docs' ':!planning'` rejoué le 20/11/2026 : vide)*
- [x] CI : les jobs `backend`, `integration` et `frontend` sont verts sur la PR de clôture vers `develop` ; les tests d'intégration de l'itération y sont exécutés (D12). *(jobs verts sur la PR #3, tests d'intégration exécutés (fait communiqué par l'utilisateur le 20/11/2026))*

## Tests et validations

```powershell
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
foreach ($s in git ls-files '*.slnx' | ? { $_ -notin 'healthy.slnx','Healthy.E2E/Healthy.E2E.slnx' }) { dotnet test $s --filter "Category!=Integration" }
git grep -n "IMessageRetryStore\|MessageRetryStoreInMemory" -- ':!docs' ':!planning'   # attendu : vide
```

Suite d'intégration : sous WSL (voir « Exécution des tests d'intégration ») pendant l'itération ; en CI (job `integration`) pour la clôture.

Validation documentaire : catalogue et runbook relus par l'utilisateur.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Files existantes avec des arguments différents | `PRECONDITION_FAILED` au démarrage | D4 ne modifie pas les arguments des files principales ; files de retry nommées par leur délai ; test de démarrage sur un broker contenant les anciennes files |
| Republication puis crash avant l'ack | Doublon | Couvert par l'idempotence (claim + itération 02) |
| Bail expiré pendant un lot | Doublon de publication | Garde de bail (D5) : le lot s'arrête à mi-bail |
| SQL brut spécifique PostgreSQL | Portabilité | Seul SGBD du projet ; noms issus du modèle EF |
| Latence ajoutée par les confirms | Débit outbox réduit | Batch ≤ 100 ; mesurer avec le test de 200 messages |
| Rejeu DLQ avec en-têtes copiés | Message immédiatement renvoyé en DLQ | Procédure du runbook explicite (D7) |
| Publisher singleton connecté dans son constructeur | Broker arrêté au premier usage : le processeur échoue avant `MarkFailedAsync`, `AttemptCount` n'augmente pas (ligne non perdue, reprise au retour du broker) | Hors périmètre ; consigné en limite restante ; CT-01-009 cible un arrêt **après** le démarrage |
| Tests rouges qui passent avant correctif (course non reproduite) | Défaut non prouvé | Chevauchement forcé (Task 4 Step 5) ; sorties rouges consignées |
| Tests d'intégration instables sur les runners partagés (démarrage des conteneurs, tests à délais) | CI rouge sans régression | Délais de test configurables (Task 4) ; `Eventually.AssertAsync` ; toute instabilité est corrigée, jamais contournée par un retry de job |
| Minutes GitHub Actions limitées si le dépôt est privé | CI bloquée en fin de mois | Annulation des exécutions obsolètes (D13), déclencheurs limités aux PR et à `develop` (D15) ; durée suivie dans la note |
| Tests front Karma sans navigateur sur le runner | Job `frontend` rouge | Chrome est préinstallé sur `ubuntu-latest` ; `--browsers=ChromeHeadless`. Karma sera remplacé par Vitest à l'itération 07 |

## Décision de sortie

Clôture quand :

- tous les CT sont OK ou leurs réserves acceptées ;
- les migrations sont appliquées en local ;
- le catalogue est à jour.

L'itération 02 s'appuie sur des `MessageId` stables et sur un claim fiable.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 et 1b** (trace, CI minimale verte sur l'état de départ).
- **Point d'arrêt 2 : tâches 2 à 4** (recette, contrat et décisions D4, D5, D8 à D11 validés, tests rouges).
- **Point d'arrêt 3 : tâches 5 et 6** (publisher, format JSON et exchange : Shared et 16 gestionnaires).
- **Point d'arrêt 4 : tâches 7 et 8** (outbox avec bail, consommateur avec retry différé).
- **Point d'arrêt 5 : tâches 9 à 11** (non-régression, runbook, recette, PR de clôture avec CI verte).

## Historique du plan

| Date | Modification | Origine |
| --- | --- | --- |
| 19/11/2026 | Amendement avant démarrage : section d'analyse de l'itération 00 complétée ; exécution des tests sous WSL ; D4 (une file de retry par palier au lieu d'une file à TTL par message), garde de bail (D5), D8 (exchange lu par `EfCoreOutboxWriter`), D9 (options JSON), D10 (sens de `MaxRetryCount`), D11 (cas limites du consommateur) ; claim libéré à chaque retry ; tests 1.2, 1.4, 1.6 et 1.9 rendus déterministes et ciblés ; test de caractérisation 5.B.4 ; CT-01-007 à CT-01-010 ; Task 5 scindée (5 : publisher, 6 : format et exchange) et quatrième point d'arrêt ; statuts de clôture 1.1 à 1.9 | Analyse du plan avant démarrage, demandée par l'utilisateur |
| 19/11/2026 | Plan finalisé : projets et mode opératoire du test rouge 1.9 précisés (Task 4, Step 5c : `*.Infrastructure.Tests` de Patient et Appointment, EF InMemory, résolution par `ServiceCollection`) ; référence de base `d68b040` et branche `iteration/01-messagerie-fiable` créée depuis `develop` après fusion de l'itération 00 (H5 respectée) | Vérification de l'état de préparation |
| 19/11/2026 | CI minimale intégrée à l'itération : Task 1b (`global.json`, `ci.yml` avec jobs `backend`, `integration`, `frontend`), décisions D12 à D15, critère d'acceptation CI, trois risques, cinq points d'arrêt au lieu de quatre | Constat de l'utilisateur : aucune CI dans le dépôt ; choix « l'intégrer à l'itération 01 » |
| 20/11/2026 | **Clôture** : PR #3 fusionnée dans `develop` (commit de fusion `61bac0d`, contenu `e9df1fe`) ; CI verte sur la PR (jobs `backend`, `integration`, `frontend`, tests d'intégration exécutés) ; runbook et catalogue validés par l'utilisateur ; Task 1b Step 4 cochée avec écart (CI sur la PR et non sur l'état de départ) ; Step 5 : checks obligatoires sur `develop` à régler par l'utilisateur ; Task 11 Step 1 et critères d'acceptation cochés, réserves CT-01-003, 006 et 009 acceptées le 19/11/2026 | Fusion de la PR #3 et faits communiqués par l'utilisateur |
