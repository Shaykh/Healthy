# Iteration 00 - Socle de pilotage et harnais de tests d'intégration

**Goal:** Mettre en place les règles de travail, la trace de réalisation, le contrat d'événements et un harnais de tests d'intégration réutilisable (PostgreSQL + RabbitMQ en conteneurs), sans modifier le comportement applicatif.
**Architecture:** Aucune modification des services. Ajout de projets de test dans `Healthy.Shared/tests/` et de documents de pilotage.
**Tech Stack:** .NET 10, xUnit, Shouldly, Testcontainers 4.17 (`Testcontainers.PostgreSql`, `Testcontainers.RabbitMq`), Docker Desktop.
**Reference executable:** `Healthy.Shared/` ; contrats : `README.md` (sections messagerie), `docs/RUNBOOKS.md`.

## Analyse de l'itération précédente

Sans objet (première itération). Point de départ :

- 812 tests unitaires au vert ;
- aucun test d'intégration réel (EF InMemory, contrôleurs avec IMediator simulé) ;
- pas de `CLAUDE.md` ni de catalogue d'événements.

## Objectif

Disposer avant tout correctif :

- des conventions écrites ;
- d'un contrat d'événements de référence ;
- d'une base de tests capable de reproduire les défauts de messagerie (itérations 01-02) et d'autorisation (03).

## Périmètre

**Inclus :**

- `CLAUDE.md` ;
- sous-agents `implementeur` et `relecteur` ;
- arborescence `docs/realisation/` ;
- catalogue d'événements ;
- bibliothèque `Healthy.Shared.Testing` (fixtures) ;
- projet `Healthy.Shared.Infrastructure.IntegrationTests` avec un test de fumée ;
- convention de filtrage des tests.

**Exclus :**

- tout correctif applicatif ;
- la CI (itération 06) ;
- les tests d'intégration des services (itération 03).

### Choix de cadrage

| ID | Décision | Justification |
| --- | --- | --- |
| D1 | Testcontainers plutôt qu'un `docker compose` partagé | Isolation par exécution, aucun état résiduel, fonctionne en CI sans orchestration externe |
| D2 | Une fixture par collection xUnit (`ICollectionFixture`) : un conteneur PostgreSQL et un conteneur RabbitMQ partagés par toute la collection | Démarrer un conteneur par test coûte de 3 à 10 s |
| D3 | Les tests d'intégration portent `[Trait("Category", "Integration")]` | Boucle rapide sans Docker : `dotnet test --filter "Category!=Integration"` |
| D4 | Images épinglées identiques au `docker-compose.yml` : `postgres:16-alpine`, `rabbitmq:3-management-alpine` | Parité dev / test |
| D5 | Le catalogue d'événements décrit l'**existant** ; les évolutions (MessageId stable, retry différé) y sont ajoutées dans l'itération qui les réalise | Le contrat doit refléter la réalité à chaque instant |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Conventions | `CLAUDE.md` | ≈ 60 lignes : organisation, commandes, façon de travailler |
| Sous-agents | `.claude/agents/implementeur.md`, `.claude/agents/relecteur.md` | Modèles du skill adaptés (chemins `docs/realisation/`, commandes `dotnet test`) |
| Trace de réalisation | `docs/realisation/README.md`, `docs/realisation/implementation-notes/iteration-00.md` | Règles de réalisation, statut |
| Catalogue d'événements | `docs/events/catalogue-evenements.md` | 16 événements, producteurs, consommateurs, files, enveloppe actuelle |
| Bibliothèque de fixtures | `Healthy.Shared/tests/Healthy.Shared.Testing/` | `PostgreSqlFixture`, `RabbitMqFixture`, helpers |
| Tests d'intégration Shared | `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/` | Test de fumée : base migrée + publication/consommation d'un message |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 00

**Files:**
- Create: `docs/realisation/README.md`
- Create: `docs/realisation/implementation-notes/iteration-00.md`

- [ ] **Step 1: Créer `docs/realisation/README.md`**
  Contenu :
  - objectif ;
  - structure (`implementation-notes/`, `revues/`, `recette/`) ;
  - références obligatoires (`docs/PLAN_DE_TRAVAIL.md`, `planning/`, catalogue d'événements) ;
  - règles de réalisation 1 à 8 du skill, adaptées (règle 1 : « aucune route exposée sans apparaître dans le Swagger du service et être couverte par un test d'API ») ;
  - section « Iteration 00 - Socle » listant les contrats concernés ;
  - tableau de statut.
- [ ] **Step 2: Créer la note `iteration-00.md`** au format du skill. Y consigner la référence de base (`git rev-parse HEAD`), les décisions D1-D5 et les validations attendues.

### Task 2: Écrire `CLAUDE.md`

**Files:**
- Create: `CLAUDE.md`

- [ ] **Step 1: Rédiger** les sections suivantes :
  - **Organisation** : ce qui fait foi (`README.md`, `docs/events/catalogue-evenements.md`), le pilotage (`planning/`, `docs/PLAN_DE_TRAVAIL.md`), la trace (`docs/realisation/`) ;
  - **Structure d'un service** : Domain / Application / Infrastructure / Api ; Shared par `ProjectReference` ;
  - **Conventions** :
    - Result/Error plutôt qu'exceptions métier ;
    - FluentValidation ;
    - outbox obligatoire (pas d'`IMessagePublisher` dans un handler de domaine) ;
    - tests xUnit + Shouldly + Moq, nommage `Given_When_Then` ;
    - **langue** : documentation, commentaires XML (`///`) et notes en français pour tout code **nouveau ou modifié** ; noms de code, messages de log et d'exception en anglais (réduit d'autant le volume de l'itération 08) ;
  - **Commandes** :
    - `dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"` ;
    - tests d'intégration (Docker requis) ;
    - `docker compose up -d` ;
    - migrations EF ;
  - **Particularités** : Windows / PowerShell, fins de ligne à préserver ;
  - **Façon de travailler** : les 5 règles du skill, avec le format de commit H4 (**messages de commit en anglais**, Conventional Commits, corps `Iteration NN (tasks x to y)`).
- [ ] **Step 2: Vérifier** que le fichier fait moins de 80 lignes et que chaque commande citée s'exécute.

### Task 3: Créer les sous-agents

**Files:**
- Create: `.claude/agents/implementeur.md`
- Create: `.claude/agents/relecteur.md`

- [ ] **Step 1:** Reprendre les modèles du skill en remplaçant `realisation/docs/` par `docs/realisation/`, et préciser les commandes de validation .NET et npm.
- [ ] **Step 2: Vérifier** que les deux agents apparaissent dans la liste des agents de Claude Code.

### Task 4: Rédiger le catalogue d'événements

**Files:**
- Create: `docs/events/catalogue-evenements.md`
- Read: `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/**/*.cs`, `Healthy.*/src/*.Infrastructure/DependencyInjection.cs`, `Healthy.*/src/*.Application/DomainEvents/Handlers/*.cs`

- [ ] **Step 1: Portée et topologie**
  - exchange `healthy.exchange` (topic, durable) ;
  - DLX `healthy.dlx` (direct) ;
  - convention de DLQ `<file>.dlq`.
- [ ] **Step 2: Table de routage** : routing key → producteur → files consommatrices → handler. Inclure les **8 abonnements de Notification**, ceux de Billing (2) et de MedicalRecords (1).
- [ ] **Step 3: Enveloppe actuelle** : propriétés AMQP (`MessageId`, `Timestamp`, `ContentType`, en-têtes `traceparent` / `tracestate`) et champs de la classe de base `IntegrationEvent`.
- [ ] **Step 4: Fiche par événement** : champs, types, classification des données (ex. données de santé : `PatientId` = identifiant indirect).
- [ ] **Step 5: Garanties de livraison (état actuel)** : citer explicitement les défauts 1.1 à 1.5 du plan de travail comme limites connues.
- [ ] **Step 6: Vérifier** que chaque `AddSubscription<...>` trouvé par `git grep -n "AddSubscription<" -- "*/src/*.cs"` figure dans la table.

### Task 5: Créer la bibliothèque de fixtures `Healthy.Shared.Testing`

**Files:**
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Healthy.Shared.Testing.csproj` (net10.0, `IsPackable=false`, `IsTestProject=false`)
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/PostgreSqlFixture.cs`
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/RabbitMqFixture.cs`
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Messaging/RabbitMqTestClient.cs`
- Modify: `Healthy.Shared/Healthy.Shared.slnx`

- [ ] **Step 1: Références** : `Testcontainers.PostgreSql` 4.17.0, `Testcontainers.RabbitMq` 4.17.0, `RabbitMQ.Client` 7.2.1, `xunit`.
- [ ] **Step 2: `PostgreSqlFixture : IAsyncLifetime`**
  - démarre `postgres:16-alpine` ;
  - expose `ConnectionString` ;
  - fournit `CreateDatabaseAsync(string name)`, qui renvoie une chaîne de connexion vers une base neuve et garantit l'isolation entre classes de test.
- [ ] **Step 3: `RabbitMqFixture : IAsyncLifetime`**
  - démarre `rabbitmq:3-management-alpine` ;
  - expose `ConnectionString` au format `amqp://`.
- [ ] **Step 4: `RabbitMqTestClient`**, avec ces helpers :
  - `PublishRawAsync(exchange, routingKey, body, messageId?)` ;
  - `GetMessageAsync(queue, timeout)` via `BasicGet`, en boucle avec délai d'attente ;
  - `GetQueueDepthAsync(queue)` ;
  - `PurgeAsync(queue)`.
- [ ] **Step 5: Vérifier**
  Run:
  ```
  dotnet build Healthy.Shared/Healthy.Shared.slnx
  ```
  Expected: build réussi, 0 erreur.

### Task 6: Créer le projet `Healthy.Shared.Infrastructure.IntegrationTests` et un test de fumée

**Files:**
- Create: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Healthy.Shared.Infrastructure.IntegrationTests.csproj`
- Create: `.../Infrastructure/IntegrationCollection.cs` (`[CollectionDefinition("Integration")]` avec les deux fixtures)
- Create: `.../Infrastructure/TestMessagingDbContext.cs` : DbContext de test qui implémente `IHasOutbox` et `IProcessedMessageStoreDbContext`
- Create: `.../SmokeTests.cs`
- Modify: `Healthy.Shared/Healthy.Shared.slnx`

- [ ] **Step 1:** `TestMessagingDbContext` configure `OutboxMessages` et `ProcessedIntegrationMessages` avec Npgsql ; la base est créée par `EnsureCreatedAsync()`.
- [ ] **Step 2: Test `Given_Containers_When_PublishingThroughPublisher_Then_MessageIsReceived`**
  - instancie `RabbitMQMessagePublisher` sur la fixture ;
  - déclare une file liée à `healthy.exchange` ;
  - publie, puis lit le message avec `RabbitMqTestClient`.
- [ ] **Step 3: Test `Given_TestDbContext_When_WritingOutboxMessage_Then_RowIsPersisted`**.
- [ ] **Step 4:** Les deux tests portent `[Trait("Category", "Integration")]` et `[Collection("Integration")]`.
- [ ] **Step 5: Vérifier**
  Run:
  ```
  dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
  dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
  ```
  Expected:
  - 2 tests d'intégration réussis (Docker démarré) ;
  - les 129 tests unitaires existants restent au vert.

### Task 7: Clôturer l'itération

**Files:**
- Modify: `docs/realisation/implementation-notes/iteration-00.md`, `docs/realisation/README.md`, `planning/README.md`, `docs/PLAN_DE_TRAVAIL.md` (statut 5.B.1)

- [ ] **Step 1:** Compléter « État constaté », « Limites restantes », « Décision de sortie ».
- [ ] **Step 2:** Mettre à jour les statuts.

## Dépendances

- Docker Desktop démarré sur le poste.
- Accès au registre Docker Hub (images `postgres`, `rabbitmq`, `testcontainers/ryuk`).

## Critères d'acceptation

- [ ] `CLAUDE.md`, sous-agents, `docs/realisation/` et catalogue d'événements présents et relus.
- [ ] Le catalogue liste les 11 abonnements existants (Notification 8, Billing 2, MedicalRecords 1).
- [ ] `dotnet test ... --filter "Category=Integration"` passe sur un poste avec Docker.
- [ ] Aucun test existant modifié ; 812 tests unitaires toujours au vert.

## Tests et validations

```
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
git grep -n "AddSubscription<" -- "*/src/*.cs"
```

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Docker indisponible sur certains postes ou en CI | Tests d'intégration non exécutables | Filtre `Category!=Integration` ; CI avec runner Docker (itération 06) |
| Proxy d'entreprise bloquant Docker Hub | Échec de récupération des images | Miroir de registre interne, variable `TESTCONTAINERS_HUB_IMAGE_NAME_PREFIX` |
| Temps de démarrage des conteneurs | Tests lents | Fixtures partagées par collection (D2) |

## Décision de sortie

L'itération est close quand les critères d'acceptation sont remplis et le catalogue validé par l'utilisateur. L'itération 01 peut alors démarrer : elle dispose du harnais pour écrire ses tests rouges.

## Exécution proposée

- **Point d'arrêt 1 : tâches 1 à 4** (documents de pilotage et contrat) → relecture du catalogue.
- **Point d'arrêt 2 : tâches 5 à 7** (harnais de tests) → revue de code et commit.
