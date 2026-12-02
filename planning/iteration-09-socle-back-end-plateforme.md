# Iteration 09 - Socle back-end de la plateforme

**Goal:** Les services savent agir au titre d'un établissement de façon prouvée étanche (filtre EF Core et Row-Level Security PostgreSQL avec un rôle applicatif non propriétaire), renvoient des erreurs à code stable, publient des événements à l'enveloppe enrichie, acceptent les écritures idempotentes et ne peuvent plus exposer une route absente du contrat OpenAPI.
**Architecture:** Socle transverse dans `Healthy.Shared` (Domain, Application, Web, Infrastructure, Testing) et dans la Gateway, appliqué aux 7 services existants sans changement fonctionnel. Aucune table métier multi-établissements n'est créée ici (première en itération 12) : l'isolation est prouvée sur un contexte de test dédié.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql, PostgreSQL (RLS, rôles), YARP, `IDistributedCache` (Redis ou mémoire), xUnit, Shouldly, Moq, Testcontainers, NetArchTest, YamlDotNet (lecture du contrat dans les tests), Angular 22 (adaptation du Dashboard aux erreurs).
**Reference executable:** `Healthy.Shared/`, `Healthy.Gateway/`, les 7 services, `Healthy.Dashboard/` ; contrats : [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 2, 3, 9, 12 ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) § A.1, A.5 à A.9 ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 1 et 5 ; [`openapi.yaml`](../docs/api-reference/openapi.yaml) ; [catalogue d'événements](../docs/events/catalogue-evenements.md) § 3 et 6.

## Analyse de l'itération 08 et de l'existant

- Les itérations 00 à 08 sont closes (l'itération 06 attend encore ses validations de publication D16, sans effet ici). La solution compile, la CI est complète (backend, intégration, front, qualité, audit, e2e, sécurité du code).
- **Base de données** : les 7 services et l'image de migrations se connectent avec le superutilisateur `postgres` (`docker/postgres/init.sql`, `docker/migrations/run-migrations.sh`, `appsettings.json`). Un superutilisateur **contourne la RLS** : la séparation des rôles est un prérequis de l'isolation (D2).
- **Erreurs** : `Error(string Code, string Message)` où `Code` est une catégorie (`NotFound`, `Conflict`…), traduite en statut par `ErrorResultExtensions` et exposée dans l'extension `code`. 82 appels des fabriques dans 26 fichiers de production. Le Dashboard n'exploite pas l'extension `code` (constat du 02/12/2026) : il se fonde sur le statut HTTP.
- **Événements** : `IntegrationEvent` ne porte que `EventId` et `OccurredOn` ; les 16 gestionnaires producteurs sérialisent eux-mêmes et appellent `IOutboxWriter.EnqueueAsync(routingKey, typeName, payloadJson)`.
- **Contrat REST** : aucun test ne relie les routes exposées à `openapi.yaml` (créé au cadrage, 74 opérations de la plateforme ; les routes actuelles n'y figurent pas).
- **Gateway** : YARP avec transformation de l'identifiant de corrélation, authentification par la politique de repli, pas de notion d'établissement.
- Tests d'intégration : `PostgreSqlFixture` (`postgres:16-alpine`, superutilisateur du conteneur).

## Objectif

Livrer les mécanismes transverses dont dépendent toutes les itérations 10 à 20, chacun prouvé par des tests, sans régression des 7 services.

## Périmètre

**Inclus :** rôles PostgreSQL séparés ; contexte d'établissement (domaine, application, web, infrastructure) ; RLS et tests croisés ; règles d'architecture ; validation de l'établissement actif à la Gateway ; format d'erreurs C11 (services et Dashboard) ; enveloppe d'événements v2 ; filtre d'idempotence ; test de couverture du contrat OpenAPI ; documentation.

**Exclus :** ports et simulateurs des intégrations externes (D1) ; politiques POL-1xx, claims émis par Keycloak, `IAccessGuard` (itération 11) ; workspace Angular et MAUI (itération 10) ; tables métier multi-établissements (itération 12) ; révision des payloads existants qui portent des données personnelles (itération qui migre chaque événement).

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | Les ports et simulateurs (SMS, paiement, stockage objet) sont **reportés** aux itérations qui les consomment (11, 12, 16, 17), contrairement au découpage initial. | Un port sans consommateur figerait une interface sans usage réel ; le mécanisme de simulateur sera décrit avec le premier port (itération 11). |
| D2 | Deux rôles PostgreSQL communs aux 7 bases : `healthy_migrator` (propriétaire des schémas et des tables, utilisé par les migrations) et `healthy_app` (sans `SUPERUSER` ni `BYPASSRLS`, droits `SELECT, INSERT, UPDATE, DELETE` sur les tables et `USAGE, SELECT` sur les séquences par privilèges par défaut). Mots de passe par variables d'environnement (`HEALTHY_DB_APP_PASSWORD`, `HEALTHY_DB_MIGRATOR_PASSWORD`). | Seul un rôle non propriétaire et non superutilisateur est soumis à la RLS (avec `FORCE ROW LEVEL SECURITY` en complément). |
| D3 | Variables de session `app.establishment_id` et `app.patient_id`, positionnées par un `DbConnectionInterceptor` **à chaque ouverture de connexion** (`set_config(name, value, false)`), avec la chaîne vide quand le contexte est absent. | Les connexions sont poolées : réinitialiser à chaque ouverture évite qu'un contexte précédent fuie d'une requête à l'autre. |
| D4 | Contexte d'établissement porté par `IEstablishmentContext` (lecture) et `IEstablishmentContextAccessor` (écriture, pour les consommateurs d'événements et les tâches planifiées via `using (accessor.Use(establishmentId))`). Aucun contournement de la RLS dans cette itération. | Les consommateurs devront positionner le contexte de l'événement avant d'écrire (DAT § 3). |
| D5 | `Error` devient `Error(string Code, string Message, ErrorCategory Category)` ; `ErrorCategory` reprend les catégories actuelles. Les fabriques existantes sont conservées et produisent un code stable générique : `NotFound(entity, id)` → `<entity en snake_case>.not_found`, les autres → `common.<category en snake_case>` ; de nouvelles surcharges acceptent un code explicite `<domaine>.<raison>`. Problem+json : extension `code` = code stable, extension `category` = catégorie (C11, migration en une fois). | Migration mécanique des 82 appels sans réécrire chaque message ; les codes spécifiques arrivent avec les nouvelles US. |
| D6 | Classification des événements par l'attribut `[EventClassification(DataClassification.X)]` **obligatoire** sur chaque type d'événement d'intégration (règle d'architecture). Classement des 16 événements existants : `patient.*`, `appointment.*`, `billing.*` → `Personal` ; `medicalrecords.*` → `Health` ; `staff.*`, `inventory.*` → `Internal`. | Une classification oubliée doit casser la CI, pas se découvrir en production. |
| D7 | `IntegrationEvent` reçoit `EventVersion` (défaut 1), `Producer`, `CorrelationId`, `EstablishmentId` (nullable), `DataClassification`. Nouvelle surcharge `IOutboxWriter.EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent)` qui **complète** `Producer` (configuration `Messaging:Producer`, à défaut le nom de l'assembly d'entrée sans `Healthy.` ni `.Api`), `CorrelationId` (`ICorrelationIdAccessor`) et `DataClassification` (attribut) avant de sérialiser avec `IntegrationEventJson.Options`. Les 16 gestionnaires producteurs migrent vers cette surcharge ; la surcharge à chaîne devient `internal` à l'infrastructure (utilisée par les tests de l'outbox). | Un seul point d'enrichissement ; compatibilité ascendante des consommateurs (champs ajoutés seulement). |
| D8 | Idempotence : attribut `[Idempotent]` sur les actions de création ; filtre `IdempotencyFilter` qui exige l'en-tête `Idempotency-Key` (UUID), stocke dans `IDistributedCache` (Redis si `Redis:ConnectionString`, sinon mémoire) la réponse (statut, en-têtes utiles, corps) pendant 24 h sous la clé `idem:<sub>:<méthode>:<route>:<clé>`, avec l'empreinte SHA-256 du corps. Même clé en cours : `409 idempotency.in_progress` ; même clé, corps différent : `422 idempotency.key_reused` ; clé absente : `400 idempotency.key_required`. Aucune action existante n'est annotée dans cette itération. | Mécanisme prêt pour les créations du MVP (paramètre `IdempotencyKey` de `openapi.yaml`). |
| D9 | Couverture du contrat : `OpenApiContractCoverage` (Shared.Testing) lit `docs/api-reference/openapi.yaml`, filtre les opérations par `x-service`, et compare aux routes exposées (méthode + gabarit normalisé). Toute route exposée doit être au contrat **ou** dans le fichier figé `tests/<Service>.Api.Tests/Contract/legacy-endpoints.txt` (routes actuelles, liste qui ne peut que décroître). La vérification des politiques (`x-policy`) est ajoutée à l'itération 11 avec les constantes POL-1xx. | Rend la règle « contrat d'abord » exécutable dès la première nouvelle route, sans réécrire les routes actuelles. |
| D10 | Gateway : en-tête `X-Establishment-Id` absent → transmis tel quel (aucun établissement actif) ; présent sur une requête anonyme → supprimé ; présent, authentifié, valeur non UUID → `400 establishment.invalid_id` ; présent et absent du claim `establishments` (ou claim absent) → `403 establishment.not_member`. Les services revérifient (défense en profondeur). Le schéma de développement accepte `Authentication:Development:Establishments` (liste d'UUID séparés par des virgules, rôles d'établissement en itération 11). | Spécification du DAT § 3 et du document de sécurité § 5 ; claim émis par Keycloak en itération 11. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note et cahier de recette | `docs/realisation/implementation-notes/iteration-09.md`, `docs/realisation/recette/iteration-09.md` | Trace et CT-09-001 à 010 |
| Rôles PostgreSQL | `docker/postgres/init.sql`, `docker/migrations/run-migrations.sh`, `docker-compose*.yml`, `.env.example`, `appsettings*.json` des 7 API, `docs/RUNBOOKS.md` | Services sous `healthy_app`, migrations sous `healthy_migrator` |
| Contexte d'établissement | `Healthy.Shared/src/*` (voir Task 4) | Marqueur, contexte, middleware, filtre, intercepteur, extension de migration RLS |
| Preuve d'isolation | `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Establishments/` | Tests croisés verts sous `healthy_app` |
| Règles d'architecture | `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/EstablishmentRules.cs`, `MessagingRules.cs` | Règles actives dans les 8 projets `*.ArchitectureTests` |
| Gateway | `Healthy.Gateway/src/Healthy.Gateway/Middleware/EstablishmentHeaderMiddleware.cs` | D10, tests |
| Erreurs C11 | `Healthy.Shared/src/Healthy.Shared.Domain/Common/Error.cs`, `ErrorCategory.cs`, `Healthy.Shared.Web/ErrorResultExtensions.cs`, `GlobalExceptionMiddleware.cs`, Dashboard `httpErrorDetail` | Format du guide § A.5 partout |
| Enveloppe v2 | `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/*`, `Outbox/EfCoreOutboxWriter.cs`, 16 gestionnaires producteurs | D6, D7, catalogue § 3 à jour |
| Idempotence | `Healthy.Shared/src/Healthy.Shared.Web/Idempotency/*` | D8, tests |
| Couverture du contrat | `Healthy.Shared/tests/Healthy.Shared.Testing/Contracts/OpenApiContractCoverage.cs`, 7 tests `ContractCoverageTests` | D9 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 09

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-09.md`
- Modify: `docs/realisation/README.md` (section « Itération 09 - Socle back-end de la plateforme » : contrats à respecter, liste ci-dessus)

- [ ] **Step 1:** créer la note (canevas du skill : décisions initiales D1 à D10, validations attendues, référence de base `git rev-parse HEAD`).
- [ ] **Step 2:** créer la branche `iteration/09_socle_plateforme` depuis `develop` **après** la fusion de `feature/designsystem` (charte, besoins, cadrage) dans `develop` ; consigner les deux références.

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-09.md`

- [ ] **Step 1:** cas de test dérivés des critères d'acceptation ci-dessous :

| CT | Objet | Type |
| --- | --- | --- |
| CT-09-001 | Les 7 API démarrent et fonctionnent sous `healthy_app` (pile complète) ; les migrations passent sous `healthy_migrator` | Auto (e2e) + Manuel (pile locale fraîche) |
| CT-09-002 | `healthy_app` n'est ni superutilisateur, ni `BYPASSRLS`, ni propriétaire d'une table | Auto (intégration) |
| CT-09-003 | Isolation : une lecture sous l'établissement A ne renvoie aucune ligne de B, y compris en SQL brut | Auto (intégration) |
| CT-09-004 | Accès patient : une lecture « portée patient » ne renvoie que les lignes du patient, dans tous les établissements | Auto (intégration) |
| CT-09-005 | Pool de connexions : le contexte d'une requête ne fuit pas vers la suivante | Auto (intégration) |
| CT-09-006 | Gateway : 400, 403 et suppression de l'en-tête selon D10 | Auto (Gateway.Tests) |
| CT-09-007 | Erreurs : problem+json avec `code` stable et `category`, sur une erreur métier, de validation et une exception | Auto (Web.Tests, API) + Manuel (Dashboard) |
| CT-09-008 | Enveloppe : un événement publié porte `EventVersion`, `Producer`, `CorrelationId`, `DataClassification` ; un consommateur existant le lit sans changement | Auto (intégration) |
| CT-09-009 | Idempotence : rejouer la même requête renvoie la même réponse sans second effet ; corps différent → 422 ; concurrence → 409 | Auto (Web.Tests) |
| CT-09-010 | Une route ajoutée hors contrat et hors liste figée fait échouer le test de couverture | Auto (Api.Tests) |

### Task 3: Séparer les rôles PostgreSQL (D2)

**Files:**
- Modify: `docker/postgres/init.sql`, `docker/migrations/run-migrations.sh`, `docker-compose.yml`, `docker-compose.full.yml`, `.env.example`, `Healthy.*/src/*.Api/appsettings.json` et `appsettings.Development.json` (7 API), `docs/RUNBOOKS.md`
- Modify: `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/PostgreSqlFixture.cs` (création des deux rôles et chaînes de connexion `AppConnectionString`, `MigratorConnectionString`)

- [ ] **Step 1:** `init.sql` : créer `healthy_migrator` et `healthy_app` (`LOGIN`, `NOSUPERUSER`, `NOBYPASSRLS`, `NOCREATEDB`), rendre `healthy_migrator` propriétaire des 7 bases et de leur schéma `public` ; dans chaque base, `ALTER DEFAULT PRIVILEGES FOR ROLE healthy_migrator IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO healthy_app` et `GRANT USAGE, SELECT ON SEQUENCES TO healthy_app` ; `GRANT CONNECT` et `USAGE` sur le schéma. Les mots de passe viennent des variables d'environnement du conteneur (script shell `init.sh` appelant `psql`, `init.sql` ne pouvant pas lire l'environnement).
- [ ] **Step 2:** migrations sous `healthy_migrator`, services sous `healthy_app` (compose, `.env.example`, `appsettings`) ; aucun mot de passe réel commité.
- [ ] **Step 3:** runbook : création des rôles sur une base existante (`REASSIGN OWNED BY postgres TO healthy_migrator` base par base, puis les privilèges par défaut) et nouvelle commande `dotnet ef database update --connection <chaîne migrator>`.
- [ ] **Step 4: Vérifier**
```
docker compose -f docker-compose.yml -f docker-compose.full.yml down -v
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
```
Expected: `/health` 200 ; tests d'intégration de Shared verts ; le test de CT-09-002 (Task 5) vérifie les attributs du rôle.

> **Point d'arrêt 1** (tâches 1 à 3) : validation des rôles et du runbook avant de toucher au code applicatif.

### Task 4: Contexte d'établissement (D3, D4)

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.Domain/Common/IEstablishmentScoped.cs` (`Guid EstablishmentId { get; }`), `IPatientScoped.cs` (`Guid PatientId { get; }`)
- Create: `Healthy.Shared/src/Healthy.Shared.Application/Establishments/IEstablishmentContext.cs` (`Guid? EstablishmentId`, `Guid? PatientId`), `IEstablishmentContextAccessor.cs` (`IDisposable Use(Guid? establishmentId, Guid? patientId = null)`)
- Create: `Healthy.Shared/src/Healthy.Shared.Web/Establishments/EstablishmentContextMiddleware.cs` (lit `X-Establishment-Id` et le claim `establishments` ; même règles que D10 côté service ; lit `patient_id`), `EstablishmentContextExtensions.cs` (`AddEstablishmentContext()`, `UseEstablishmentContext()`)
- Create: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Establishments/EstablishmentContext.cs` (implémentation par requête, `AsyncLocal` pour `Use`), `EstablishmentRlsConnectionInterceptor.cs`, `EstablishmentQueryFilterExtensions.cs` (`modelBuilder.ApplyEstablishmentQueryFilters(IEstablishmentContext)` : filtre global sur toute entité `IEstablishmentScoped`, et sur `IPatientScoped` quand seul `PatientId` est positionné), `EstablishmentRlsMigrationExtensions.cs` (`migrationBuilder.EnableEstablishmentRls(table, patientColumn: null)` qui génère `ENABLE` et `FORCE ROW LEVEL SECURITY` et la politique du DAT § 3)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/DevelopmentAuthenticationHandler.cs` (claim `establishments` depuis `Authentication:Development:Establishments`)
- Modify: `Program.cs` des 7 API (`AddEstablishmentContext`, `UseEstablishmentContext` après l'authentification) ; enregistrement de l'intercepteur dans les 7 `DependencyInjection.cs` d'infrastructure
- Test: `Healthy.Shared/tests/Healthy.Shared.Web.Tests/Establishments/*`, `Healthy.Shared.Infrastructure.Tests/Establishments/*`

- [ ] **Step 1:** écrire les tests unitaires rouges (middleware : en-tête absent, invalide, non membre, membre ; accessor : imbrication et restauration ; génération SQL de l'extension de migration).
- [ ] **Step 2:** implémenter ; format du claim : JSON `[{"id":"<uuid>","roles":["…"]}]` (sécurité § 2.2).
- [ ] **Step 3: Vérifier**
```
dotnet build Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
```
Expected: verts ; aucun service ne change de comportement (aucune entité n'est encore `IEstablishmentScoped`).

### Task 5: Prouver l'isolation (tests croisés) et règles d'architecture

**Files:**
- Create: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Establishments/IsolationTestDbContext.cs` (table `isolation_items` : `id`, `establishment_id`, `patient_id`, `label`, migration de test appelant `EnableEstablishmentRls`), `EstablishmentIsolationTests.cs`, `DatabaseRoleTests.cs`
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/EstablishmentRules.cs`
- Modify: les 8 projets `*.ArchitectureTests` (appel des nouvelles règles)

- [ ] **Step 1:** tests d'intégration sous `healthy_app` (schéma créé sous `healthy_migrator`) : CT-09-003 (LINQ et `FromSqlRaw` sans filtre : zéro ligne de B), CT-09-004 (portée patient), CT-09-005 (deux requêtes successives sur la même connexion poolée, la seconde sans contexte : zéro ligne), insertion d'une ligne de B sous le contexte A refusée par la politique (`WITH CHECK`), CT-09-002 (`rolsuper`, `rolbypassrls` faux, aucune table possédée).
- [ ] **Step 2:** règles d'architecture : (a) toute entité qui expose une propriété `EstablishmentId` implémente `IEstablishmentScoped` (liste d'exceptions explicite, vide au départ) ; (b) aucune classe n'utilise `IgnoreQueryFilters()` en dehors d'une liste d'autorisation (vide).
- [ ] **Step 3: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ArchitectureTests"   # 7 services
```
Expected: verts.

### Task 6: Établissement actif à la Gateway (D10)

**Files:**
- Create: `Healthy.Gateway/src/Healthy.Gateway/Middleware/EstablishmentHeaderMiddleware.cs`
- Modify: `Healthy.Gateway/src/Healthy.Gateway/Program.cs` (après `UseAuthentication`)
- Test: `Healthy.Gateway/tests/Healthy.Gateway.Tests/EstablishmentHeaderMiddlewareTests.cs`

- [ ] **Step 1:** tests rouges des quatre cas de D10, réponses problem+json au format C11 (la Task 7 fournit le format ; écrire ici le corps attendu final).
- [ ] **Step 2:** implémenter.
- [ ] **Step 3: Vérifier**
```
dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"
```
Expected: verts (CT-09-006).

> **Point d'arrêt 2** (tâches 4 à 6) : revue du contexte d'établissement, de l'isolation et de la Gateway.

### Task 7: Format d'erreurs à code stable (C11, D5)

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.Domain/Common/ErrorCategory.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Domain/Common/Error.cs`, `Healthy.Shared/src/Healthy.Shared.Web/ErrorResultExtensions.cs`, `Healthy.Shared/src/Healthy.Shared.Infrastructure/Middleware/GlobalExceptionMiddleware.cs`, les 26 fichiers qui appellent les fabriques (si une signature change), les tests qui vérifient l'extension `code`
- Modify: `Healthy.Dashboard/src/app/core/http/` (`httpErrorDetail` : clé de traduction `errors.<code>` si elle existe, sinon le message actuel par statut), `public/i18n/en.json`, `fr.json` (clés `errors.common.*`)
- Test: `Healthy.Shared/tests/Healthy.Shared.Domain.Tests/Common/ErrorTests.cs`, `Healthy.Shared.Web.Tests/ErrorResultExtensionsTests.cs`, tests Vitest de `httpErrorDetail`

- [ ] **Step 1:** tests rouges : `Error.NotFound("Patient", id).Code == "patient.not_found"` ; `Error.Conflict("…").Code == "common.conflict"` ; surcharge à code explicite ; problem+json : `code`, `category`, `type` = `https://healthy.ci/problems/<code>`, `correlationId` ; erreurs de validation conservent `errors`.
- [ ] **Step 2:** implémenter et migrer ; aucune modification des messages existants.
- [ ] **Step 3: Vérifier**
```
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Gateway et 7 services
cd Healthy.Dashboard && npx ng test --watch=false --coverage && npx ng lint
```
Expected: verts ; couverture au-dessus du cliquet (CT-09-007 automatisé).

### Task 8: Enveloppe d'événements v2 (D6, D7)

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/DataClassification.cs`, `EventClassificationAttribute.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/IntegrationEvent.cs`, les 16 types d'événements (attribut), `Healthy.Shared/src/Healthy.Shared.Application/.../IOutboxWriter.cs`, `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxWriter.cs`, les 16 gestionnaires producteurs, `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/MessagingRules.cs`
- Modify: `docs/events/catalogue-evenements.md` (§ 3 : enveloppe réelle ; fiches : classification ; § 6.1 : marqué réalisé)
- Test: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Outbox/EfCoreOutboxWriterTests.cs`, intégration publication/consommation

- [ ] **Step 1:** mettre à jour le catalogue d'abord (règle 2 du planning).
- [ ] **Step 2:** tests rouges : enrichissement par la surcharge typée, `Producer` par défaut et configuré, absence d'attribut → règle d'architecture rouge, désérialisation d'un ancien message (sans les nouveaux champs) par les consommateurs.
- [ ] **Step 3:** implémenter et migrer les 16 gestionnaires.
- [ ] **Step 4: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx   # 7 services, intégration comprise (Docker sous WSL)
```
Expected: verts (CT-09-008).

> **Point d'arrêt 3** (tâches 7 et 8) : revue des erreurs et de l'enveloppe, impact sur le Dashboard et les consommateurs.

### Task 9: Idempotence des écritures (D8)

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.Web/Idempotency/IdempotentAttribute.cs`, `IdempotencyFilter.cs`, `IdempotencyOptions.cs`, `IdempotencyServiceCollectionExtensions.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs` (enregistrement)
- Test: `Healthy.Shared/tests/Healthy.Shared.Web.Tests/Idempotency/IdempotencyFilterTests.cs` (serveur de test avec une action annotée)

- [ ] **Step 1:** tests rouges : CT-09-009 (rejeu identique, corps différent, concurrence avec deux requêtes simultanées, clé absente, clé non UUID, isolation entre utilisateurs, expiration).
- [ ] **Step 2:** implémenter.
- [ ] **Step 3: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~Idempotency"
```
Expected: verts.

### Task 10: Couverture du contrat OpenAPI (D9)

**Files:**
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Contracts/OpenApiContractCoverage.cs` (lecture YAML, normalisation `{id}` → `{}`, préfixes `/api/` et `/api/v{version}/`)
- Create: `Healthy.<Service>/tests/Healthy.<Service>.Api.Tests/Contract/ContractCoverageTests.cs` et `legacy-endpoints.txt` (7 services) ; idem pour la Gateway (routes propres uniquement : `/health`)
- Modify: `Directory.Packages.props` (YamlDotNet, licence MIT)

- [ ] **Step 1:** générer `legacy-endpoints.txt` à partir des routes actuelles (une ligne `METHODE gabarit`), triées.
- [ ] **Step 2:** test : toute route exposée ∈ contrat (`x-service` du service) ∪ liste figée ; toute ligne de la liste figée est encore exposée (sinon la retirer : la liste ne fait que décroître).
- [ ] **Step 3:** CT-09-010 : test qui ajoute une route factice dans un hôte de test et attend l'échec.
- [ ] **Step 4: Vérifier**
```
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ContractCoverage"   # 7 services
```
Expected: verts.

### Task 11: Documentation, campagne de recette et clôture

**Files:** Modify: `CLAUDE.md` (commandes : chaînes de connexion, migrations sous `healthy_migrator`), `README.md` (configuration de la base, en-tête `X-Establishment-Id`, `Idempotency-Key`, format d'erreurs), `docs/SECURITE.md` (§ 5 : identité de développement et établissements), `docs/RUNBOOKS.md`, `docs/cadrage/HEALTHY-Architecture-Technique.md` (écarts éventuels), `docs/realisation/recette/iteration-09.md`, note de réalisation, `planning/README.md` (statut)

- [ ] **Step 1:** documentation alignée sur le réalisé.
- [ ] **Step 2:** campagne : jouer CT-09-001 et CT-09-007 (manuels), constater les cas automatisés en CI.
- [ ] **Step 3:** compléter « État constaté », « Limites restantes », « Décision de sortie ».
- [ ] **Step 4: Vérifier** : la CI de la PR est verte (`backend`, `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`).

## Dépendances

- Fusion de `feature/designsystem` dans `develop` (cadrage, contrat, charte).
- Docker disponible (WSL) pour les tests d'intégration et la pile complète.

## Critères d'acceptation

1. Les services s'exécutent sous `healthy_app`, non superutilisateur, sans `BYPASSRLS`, propriétaire d'aucune table ; les migrations sous `healthy_migrator`.
2. Sur le contexte de test, aucune lecture ni écriture ne traverse la frontière entre deux établissements, y compris en SQL brut et à travers le pool de connexions.
3. La Gateway applique D10 ; les services revérifient l'appartenance.
4. Toutes les erreurs HTTP des 7 services et de la Gateway suivent le format C11 ; le Dashboard reste fonctionnel.
5. Tout événement publié porte l'enveloppe v2 ; tout type d'événement est classifié ; les consommateurs existants lisent les anciens et les nouveaux messages.
6. Le filtre d'idempotence respecte D8.
7. Une route hors contrat et hors liste figée fait échouer la CI.
8. Aucun test existant supprimé ou affaibli ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
dotnet build healthy.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Gateway, 7 services
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"    # sous WSL
dotnet format Healthy.<Service>/Healthy.<Service>.slnx --verify-no-changes
cd Healthy.Dashboard && npx ng test --watch=false --coverage && npx ng lint
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && curl http://localhost:5160/health
```

Validation documentaire : catalogue § 3 et § 6.1, runbook, `CLAUDE.md`, README à jour ; note de réalisation complète.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Environnements locaux existants cassés par le changement de rôles | Moyen | Runbook de migration (`REASSIGN OWNED`), ou recréation des volumes ; annonce dans la note |
| Variables de session qui fuient d'une requête à l'autre via le pool | Critique | D3 et CT-09-005 |
| Superutilisateur restant quelque part (tests, CI, compose) masquant la RLS | Élevé | CT-09-002 et revue de toutes les chaînes de connexion |
| Volume de la migration des erreurs (82 appels) et régressions de tests | Moyen | Fabriques conservées (D5) ; migration mécanique, tests existants comme filet |
| Consommateurs incapables de lire l'enveloppe enrichie | Élevé | Ajout de champs seulement ; test de désérialisation croisée (ancien et nouveau format) |
| Écart entre la version de PostgreSQL des tests (16) et du compose (19) | Faible | Connu (REV-08-009) ; RLS identique sur ces versions |

## Décision de sortie

L'itération est close quand les critères 1 à 8 sont remplis, la recette jouée et la PR fusionnée avec la CI verte. L'itération 10 (socle front et mobile) peut alors démarrer ; l'itération 11 s'appuiera sur le contexte d'établissement, le claim `establishments` (format fixé ici) et le format d'erreurs.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, recette, rôles PostgreSQL |
| 2 | 4 à 6 | Contexte d'établissement, isolation prouvée, Gateway |
| 3 | 7 et 8 | Erreurs C11, enveloppe d'événements v2 |
| 4 | 9 à 11 | Idempotence, couverture du contrat, documentation et recette |

Chaque groupe suit la boucle de la méthode : implémenteur (Sonnet), relecteur en contexte vierge (Opus), corrections, contre-revue, puis message de commit proposé.

## Historique du plan

| Date | Modification |
| --- | --- |
| 02/12/2026 | Plan rédigé (D1 : ports reportés aux itérations consommatrices, écart au découpage) et validé par l'utilisateur |
