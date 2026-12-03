# Iteration 09 - Socle back-end de la plateforme

**Goal:** Les services savent agir au titre d'un établissement de façon prouvée étanche (filtre EF Core et Row-Level Security PostgreSQL avec un rôle applicatif non propriétaire), renvoient des erreurs à code stable, publient des événements à l'enveloppe enrichie, acceptent les écritures idempotentes et ne peuvent plus exposer une route absente du contrat OpenAPI.
**Architecture:** Socle transverse dans `Healthy.Shared` (Domain, Application, Web, Infrastructure, Testing) et dans la Gateway, appliqué aux 7 services existants sans changement fonctionnel. Aucune table métier multi-établissements n'est créée ici (première en itération 12) : l'isolation est prouvée sur un contexte de test dédié.
**Tech Stack:** .NET 10, ASP.NET Core, EF Core + Npgsql, PostgreSQL (RLS, rôles), YARP, StackExchange.Redis (réservation atomique des clés d'idempotence, repli en mémoire), xUnit, Shouldly, Moq, Testcontainers, NetArchTest et Mono.Cecil (analyse des appels), YamlDotNet (lecture du contrat dans les tests), Angular 22 (adaptation du Dashboard aux erreurs).
**Reference executable:** `Healthy.Shared/`, `Healthy.Gateway/`, les 7 services, `Healthy.Dashboard/` ; contrats : [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 2, 3, 9, 12 ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) § A.1, A.5 à A.9 ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 1 et 5 ; [`openapi.yaml`](../docs/api-reference/openapi.yaml) ; [catalogue d'événements](../docs/events/catalogue-evenements.md) § 3 et 6.

## Analyse de l'itération 08 et de l'existant

- Les itérations 00 à 08 sont closes (l'itération 06 attend encore ses validations de publication D16, sans effet ici). La solution compile, la CI est complète (backend, intégration, front, qualité, audit, e2e, sécurité du code).
- La branche `feature/designsystem` (charte, besoins, cadrage) est fusionnée dans `develop` (PR #51, `bd4151d`) : la dépendance de départ est levée.
- **Base de données** : les 7 services et l'image de migrations se connectent avec le superutilisateur `postgres` (`docker/postgres/init.sql`, `docker/migrations/run-migrations.sh`, `appsettings.json`). Un superutilisateur **contourne la RLS** : la séparation des rôles est un prérequis de l'isolation (D2).
- **Erreurs** : `Error(string Code, string Message)` où `Code` est une catégorie (`NotFound`, `Conflict`, `Duplicate`, `Validation`, `InvalidOperation`, `Internal`), traduite en statut par `ErrorResultExtensions` et exposée dans l'extension `code`. 82 appels des fabriques dans 26 fichiers de production, **plus 60 constructions directes `new Error("Internal", …)`** dans 7 dépôts d'infrastructure (message d'exception renvoyé tel quel au client). **Deux endroits comparent `Error.Code` à une catégorie** : `IntegrationEventFailure` (doublon = succès, validation = DLQ directe, itération 02) et `AppointmentCancelledIntegrationEventHandler` de Billing (`Code != "NotFound"`). Le Dashboard n'exploite pas l'extension `code` (constat du 02/12/2026) : il se fonde sur le statut HTTP.
- **Événements** : `IntegrationEvent` ne porte que `EventId` et `OccurredOn` ; les 16 gestionnaires producteurs sérialisent eux-mêmes et appellent `IOutboxWriter.EnqueueAsync(routingKey, typeName, payloadJson)`, seule méthode de l'interface publique `IOutboxWriter` (Application).
- **Contrat REST** : aucun test ne relie les routes exposées à `openapi.yaml` (créé au cadrage, 74 opérations de la plateforme ; les routes actuelles n'y figurent pas).
- **Gateway** : YARP avec transformation de l'identifiant de corrélation, authentification par la politique de repli, pas de notion d'établissement ; aucune réponse problem+json pour ses propres erreurs (401, 403, erreurs du proxy).
- **Politique RLS type du DAT § 3** : `current_setting('app.establishment_id', true)::uuid` échoue (`invalid input syntax for type uuid`) quand la variable vaut la chaîne vide ; corrigée au DAT avant cette itération (D3).
- Tests d'intégration : `PostgreSqlFixture` (`postgres:16-alpine`, superutilisateur du conteneur).

## Objectif

Livrer les mécanismes transverses dont dépendent toutes les itérations 10 à 20, chacun prouvé par des tests, sans régression des 7 services.

## Périmètre

**Inclus :** rôles PostgreSQL séparés ; format d'erreurs C11 (services, Gateway et Dashboard) ; contexte d'établissement (domaine, application, web, infrastructure) ; RLS et tests croisés ; règles d'architecture ; validation de l'établissement actif à la Gateway ; enveloppe d'événements v2 ; filtre d'idempotence ; test de couverture du contrat OpenAPI ; documentation.

**Exclus :** ports et simulateurs des intégrations externes (D1) ; politiques POL-1xx, claims émis par Keycloak, `IAccessGuard` (itération 11) ; workspace Angular et MAUI (itération 10) ; tables métier multi-établissements (itération 12) ; révision des payloads existants qui portent des données personnelles (itération qui migre chaque événement) ; codes d'erreur spécifiques `<domaine>.<raison>` des erreurs existantes (arrivent avec les nouvelles US).

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | Les ports et simulateurs (SMS, paiement, stockage objet) sont **reportés** aux itérations qui les consomment (11, 12, 16, 17), contrairement au découpage initial. | Un port sans consommateur figerait une interface sans usage réel ; le mécanisme de simulateur sera décrit avec le premier port (itération 11). |
| D2 | Deux rôles PostgreSQL communs aux 7 bases : `healthy_migrator` (propriétaire des schémas et des tables, utilisé par les migrations) et `healthy_app` (sans `SUPERUSER` ni `BYPASSRLS`, droits `SELECT, INSERT, UPDATE, DELETE` sur les tables et `USAGE, SELECT` sur les séquences, par privilèges par défaut pour les objets futurs **et** par `GRANT … ON ALL TABLES / ALL SEQUENCES IN SCHEMA public` pour les objets existants). Mots de passe par variables d'environnement (`HEALTHY_DB_APP_PASSWORD`, `HEALTHY_DB_MIGRATOR_PASSWORD`). | Seul un rôle non propriétaire et non superutilisateur est soumis à la RLS (avec `FORCE ROW LEVEL SECURITY` en complément). Les privilèges par défaut ne s'appliquent qu'aux objets créés après eux. |
| D3 | Variables de session `app.establishment_id` et `app.patient_id`, positionnées par un `DbConnectionInterceptor` **à chaque ouverture de connexion** (`ConnectionOpened` et `ConnectionOpenedAsync`, `set_config(name, value, false)`), avec la chaîne vide quand le contexte est absent. La politique lit les variables par `NULLIF(current_setting(name, true), '')::uuid` (DAT § 3 corrigé) : contexte absent → `NULL` → aucune ligne, sans erreur de conversion. Un changement de contexte (`accessor.Use`) n'est pas propagé à une connexion déjà ouverte : le `DbContext` d'un traitement est résolu **à l'intérieur** du `Use` (documenté sur `IEstablishmentContextAccessor` et testé). | Les connexions sont poolées : réinitialiser à chaque ouverture évite qu'un contexte précédent fuie d'une requête à l'autre. `''::uuid` lève une exception. |
| D4 | Contexte d'établissement porté par `IEstablishmentContext` (lecture) et `IEstablishmentContextAccessor` (écriture, pour les consommateurs d'événements et les tâches planifiées via `using (accessor.Use(establishmentId))`). Aucun contournement de la RLS dans cette itération. | Les consommateurs devront positionner le contexte de l'événement avant d'écrire (DAT § 3). |
| D5 | `Error` devient `Error(string Code, string Message, ErrorCategory Category)` ; `ErrorCategory` : `NotFound`, `Validation`, `InvalidOperation`, `Conflict`, `Duplicate`, `Internal`, `Forbidden` (403, ajoutée le 03/12/2026 pour `establishment.not_member` et `auth.forbidden`), `Unauthenticated` (401, ajoutée le 03/12/2026 pour `auth.unauthenticated`). Les fabriques existantes sont conservées et produisent un code stable générique : `NotFound(entity, id)` → `<entity en snake_case>.not_found`, les autres → `common.<category en snake_case>` ; nouvelle fabrique `Error.Internal(message)` → `common.internal`, qui remplace les 60 `new Error("Internal", …)` ; la conversion implicite depuis une chaîne produit `common.internal` (catégorie `Internal`) ; de nouvelles surcharges acceptent un code explicite `<domaine>.<raison>`. **Toute décision prise sur une erreur lit `Category`, jamais `Code`** (`IntegrationEventFailure`, Billing, `ErrorResultExtensions`). Problem+json : extension `code` = code stable, extension `category` = catégorie (C11, migration en une fois) ; pour la catégorie `Internal`, `detail` est un message générique et le message d'origine est journalisé. | Migration mécanique sans réécrire chaque message ; les codes spécifiques arrivent avec les nouvelles US. Une comparaison restée sur `Code` casserait silencieusement la détection des doublons des consommateurs. Les messages d'exception internes ne doivent pas sortir de l'API. |
| D6 | Classification des événements par l'attribut `[EventClassification(DataClassification.X)]` **obligatoire** sur chaque type d'événement d'intégration (règle d'architecture). Classement des 16 événements existants : `patient.*`, `appointment.*`, `billing.*` → `Personal` ; `medicalrecords.*` → `Health` ; `staff.*`, `inventory.*` → `Internal`. | Une classification oubliée doit casser la CI, pas se découvrir en production. |
| D7 | `IntegrationEvent` reçoit `EventVersion` (défaut 1), `Producer`, `CorrelationId`, `EstablishmentId` (nullable), `DataClassification`. La méthode de `IOutboxWriter` devient `EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent)`, qui **complète** `Producer` (configuration `Messaging:Producer`, à défaut le nom de l'assembly d'entrée sans `Healthy.` ni `.Api`), `CorrelationId` (`ICorrelationIdAccessor`), `EstablishmentId` (depuis `IEstablishmentContext` s'il n'est pas déjà renseigné) et `DataClassification` (attribut) avant de sérialiser avec `IntegrationEventJson.Options`. Les 16 gestionnaires producteurs migrent vers cette méthode ; la variante à chaîne est **retirée de l'interface** et reste une méthode `internal` d'`EfCoreOutboxWriter` (`InternalsVisibleTo` pour les tests de l'outbox). | Un seul point d'enrichissement ; compatibilité ascendante des consommateurs (champs ajoutés seulement). Un membre d'interface publique ne peut pas être `internal`. |
| D8 | Idempotence : attribut `[Idempotent]` sur les actions de création ; filtre `IdempotencyFilter` qui exige l'en-tête `Idempotency-Key` (UUID) et s'appuie sur `IIdempotencyStore`, avec une **réservation atomique** de la clé `idem:<sub>:<méthode>:<route>:<clé>` : Redis `SET … NX PX` si `Redis:ConnectionString`, sinon implémentation en mémoire verrouillée (instance unique). La réservation (durée courte configurable, 60 s par défaut) porte l'empreinte SHA-256 du corps ; à la fin, la réponse (statut, en-têtes utiles, corps) est conservée 24 h. Sont conservées les réponses 2xx et 4xx ; une réponse 5xx ou une exception **libère** la réservation (le client peut réessayer). Même clé en cours : `409 idempotency.in_progress` ; même clé, corps différent : `422 idempotency.key_reused` ; clé absente : `400 idempotency.key_required` ; clé non UUID : `400 idempotency.key_invalid`. Aucune action existante n'est annotée dans cette itération. | `IDistributedCache` n'offre pas d'écriture conditionnelle : deux requêtes simultanées passeraient toutes les deux. Mécanisme prêt pour les créations du MVP (paramètre `IdempotencyKey` de `openapi.yaml`). |
| D9 | Couverture du contrat : `OpenApiContractCoverage` (Shared.Testing) lit `docs/api-reference/openapi.yaml`, filtre les opérations par `x-service`, et compare aux routes exposées (méthode + gabarit normalisé). Toute route exposée doit être au contrat **ou** dans le fichier figé `tests/<Service>.Api.Tests/Contract/legacy-endpoints.txt` (routes actuelles, liste qui ne peut que décroître). La vérification des politiques (`x-policy`) est ajoutée à l'itération 11 avec les constantes POL-1xx. | Rend la règle « contrat d'abord » exécutable dès la première nouvelle route, sans réécrire les routes actuelles. |
| D10 | Gateway : en-tête `X-Establishment-Id` absent → transmis tel quel (aucun établissement actif) ; présent sur une requête anonyme → supprimé ; présent, authentifié, valeur non UUID → `400 establishment.invalid_id` ; présent et absent du claim `establishments` (ou claim absent) → `403 establishment.not_member`. Les services revérifient (défense en profondeur). Le schéma de développement accepte `Authentication:Development:Establishments` (liste d'UUID séparés par des virgules, rôles d'établissement en itération 11). | Spécification du DAT § 3 et du document de sécurité § 5 ; claim émis par Keycloak en itération 11. |
| D11 | Filtre EF Core : `modelBuilder.ApplyEstablishmentQueryFilters<TContext>(TContext context) where TContext : DbContext, IEstablishmentFilterSource`, appelé dans `OnModelCreating` avec `this` ; les expressions lisent `CurrentEstablishmentId` et `CurrentPatientId` **sur l'instance du `DbContext`** (constante typée `TContext`), alimentées depuis `IEstablishmentContext` à la construction. Un seul filtre par entité, aligné sur la politique RLS : établissement actif égal à `e.EstablishmentId` **ou** patient actif égal à `e.PatientId` (chaque terme faux quand la valeur du contexte est absente) pour une entité `IEstablishmentScoped` et `IPatientScoped`, la partie correspondante seule sinon. | Le modèle EF est construit une fois par type de contexte et mis en cache : un filtre qui lit un objet extérieur au `DbContext` figerait l'établissement de la première requête. EF Core ne garde qu'un filtre anonyme par entité. |
| D12 | La règle « aucun appel à `IgnoreQueryFilters()` hors liste d'autorisation (vide) » est vérifiée par **analyse des corps de méthodes** (Mono.Cecil, dépendance de NetArchTest) dans `EstablishmentRules`, et non par une règle de dépendance NetArchTest. | NetArchTest ne voit que les dépendances entre types ; `EntityFrameworkQueryableExtensions` est utilisé partout (`ToListAsync`…). |
| D13 | La politique RLS déclare explicitement `WITH CHECK` identique à `USING` (DAT § 3). Conséquence assumée : au niveau base, une écriture au titre d'un patient (`app.patient_id`) est acceptée dans tout établissement ; le contrôle applicatif de ces écritures relève de `IAccessGuard` (itération 11). Limite consignée dans la note et réexaminée à l'itération 12 (première table métier). | Lisibilité de la politique ; la prise de rendez-vous par un patient doit pouvoir écrire dans l'établissement du créneau. |
| D14 | Réponses d'erreur sans corps au format C11 : dans les 7 services et la Gateway, `UseStatusCodePages` produit un problem+json pour 401 (`auth.unauthenticated`), 403 (`auth.forbidden`), 404 de routage (`common.route_not_found`) et 405 (`common.method_not_allowed`) ; à la Gateway, les erreurs du proxy YARP donnent `502 gateway.upstream_unavailable` et `504 gateway.upstream_timeout`. Les réponses des services traversent la Gateway sans modification. | Le critère 4 couvre toutes les erreurs HTTP, Gateway comprise. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note et cahier de recette | `docs/realisation/implementation-notes/iteration-09.md`, `docs/realisation/recette/iteration-09.md` | Trace et CT-09-001 à 011 |
| Rôles PostgreSQL | `docker/postgres/init.sql`, `docker/migrations/run-migrations.sh`, `docker-compose*.yml`, `.env.example`, `appsettings*.json` des 7 API, `docs/RUNBOOKS.md` | Services sous `healthy_app`, migrations sous `healthy_migrator` |
| Erreurs C11 | `Healthy.Shared/src/Healthy.Shared.Domain/Common/Error.cs`, `ErrorCategory.cs`, `Healthy.Shared.Web/ErrorResultExtensions.cs`, `GlobalExceptionMiddleware.cs`, `IntegrationEventFailure.cs`, 7 dépôts (`Error.Internal`), Gateway, Dashboard `httpErrorDetail` | Format du guide § A.5 partout (D5, D14) |
| Contexte d'établissement | `Healthy.Shared/src/*` (voir Task 5) | Marqueur, contexte, middleware, filtre, intercepteur, extension de migration RLS |
| Preuve d'isolation | `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Establishments/` | Tests croisés verts sous `healthy_app` |
| Règles d'architecture | `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/EstablishmentRules.cs`, `MessagingRules.cs` | Règles actives dans les 8 projets `*.ArchitectureTests` |
| Gateway | `Healthy.Gateway/src/Healthy.Gateway/Middleware/EstablishmentHeaderMiddleware.cs` | D10, D14, tests |
| Enveloppe v2 | `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/*`, `IOutboxWriter.cs`, `Outbox/EfCoreOutboxWriter.cs`, 16 gestionnaires producteurs | D6, D7, catalogue § 3 à jour |
| Idempotence | `Healthy.Shared/src/Healthy.Shared.Web/Idempotency/*` | D8, tests |
| Couverture du contrat | `Healthy.Shared/tests/Healthy.Shared.Testing/Contracts/OpenApiContractCoverage.cs`, 7 tests `ContractCoverageTests` | D9 |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 09

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-09.md`
- Modify: `docs/realisation/README.md` (section « Itération 09 - Socle back-end de la plateforme » : contrats à respecter, liste ci-dessus)

- [x] **Step 1:** créer la note (canevas du skill : décisions initiales D1 à D14, validations attendues, référence de base `git rev-parse HEAD`).
- [x] **Step 2:** créer la branche `iteration/09_socle_plateforme` depuis `develop` (qui contient déjà `feature/designsystem`, PR #51, `bd4151d`) ; consigner la référence de départ.

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-09.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation ci-dessous :

| CT | Objet | Type |
| --- | --- | --- |
| CT-09-001 | Les 7 API démarrent et fonctionnent sous `healthy_app` (pile complète) ; les migrations passent sous `healthy_migrator` | Auto (e2e) + Manuel (pile locale fraîche) |
| CT-09-002 | `healthy_app` n'est ni superutilisateur, ni `BYPASSRLS`, ni propriétaire d'une table | Auto (intégration) |
| CT-09-003 | Isolation : une lecture sous l'établissement A ne renvoie aucune ligne de B, y compris en SQL brut | Auto (intégration) |
| CT-09-004 | Accès patient : une lecture « portée patient » ne renvoie que les lignes du patient, dans tous les établissements | Auto (intégration) |
| CT-09-005 | Pool de connexions : le contexte d'une requête ne fuit pas vers la suivante ; sans contexte, zéro ligne et aucune erreur | Auto (intégration) |
| CT-09-006 | Gateway : 400, 403 et suppression de l'en-tête selon D10 | Auto (Gateway.Tests) |
| CT-09-007 | Erreurs : problem+json avec `code` stable et `category`, sur une erreur métier, de validation, interne (sans fuite du message), une exception et une réponse sans corps (401, 404, 502 à la Gateway) | Auto (Web.Tests, API, Gateway.Tests) + Manuel (Dashboard) |
| CT-09-008 | Enveloppe : un événement publié porte `EventVersion`, `Producer`, `CorrelationId`, `EstablishmentId`, `DataClassification` ; un consommateur existant le lit sans changement ; un doublon reçu reste traité comme un succès | Auto (intégration) |
| CT-09-009 | Idempotence : rejouer la même requête renvoie la même réponse sans second effet ; corps différent → 422 ; concurrence → 409 ; 5xx → la clé est libérée | Auto (Web.Tests) |
| CT-09-010 | Une route ajoutée hors contrat et hors liste figée fait échouer le test de couverture | Auto (Api.Tests) |
| CT-09-011 | Filtre EF : deux `DbContext` successifs dans le même processus, sous deux établissements différents, voient chacun leurs seules lignes | Auto (intégration) |

### Task 3: Séparer les rôles PostgreSQL (D2)

**Files:**
- Modify: `docker/postgres/init.sql`, `docker/migrations/run-migrations.sh`, `docker-compose.yml`, `docker-compose.full.yml`, `.env.example`, `Healthy.*/src/*.Api/appsettings.json` et `appsettings.Development.json` (7 API), `docs/RUNBOOKS.md`
- Modify: `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/PostgreSqlFixture.cs` (création des deux rôles et chaînes de connexion `AppConnectionString`, `MigratorConnectionString`)

- [x] **Step 1:** `init.sql` : créer `healthy_migrator` et `healthy_app` (`LOGIN`, `NOSUPERUSER`, `NOBYPASSRLS`, `NOCREATEDB`), rendre `healthy_migrator` propriétaire des 7 bases et de leur schéma `public` ; dans chaque base, `ALTER DEFAULT PRIVILEGES FOR ROLE healthy_migrator IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO healthy_app` et `GRANT USAGE, SELECT ON SEQUENCES TO healthy_app` ; `GRANT CONNECT` et `USAGE` sur le schéma. Les mots de passe viennent des variables d'environnement du conteneur (script shell `init.sh` appelant `psql`, `init.sql` ne pouvant pas lire l'environnement).
- [x] **Step 2:** migrations sous `healthy_migrator`, services sous `healthy_app` (compose, `.env.example`, `appsettings`) ; aucun mot de passe réel commité.
- [x] **Step 3:** runbook, création des rôles sur une base existante, base par base : `ALTER DATABASE <base> OWNER TO healthy_migrator` ; `ALTER SCHEMA public OWNER TO healthy_migrator` ; bloc `DO` qui exécute `ALTER TABLE … OWNER TO healthy_migrator` et `ALTER SEQUENCE … OWNER TO healthy_migrator` pour chaque objet de `public` (`pg_tables`, `pg_sequences`), `__EFMigrationsHistory` compris ; `GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO healthy_app` et `GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO healthy_app` ; puis les privilèges par défaut. **Ne pas utiliser `REASSIGN OWNED BY postgres`** (refusé pour le superutilisateur d'amorçage, propriétaire d'objets système). Nouvelle commande `dotnet ef database update --connection <chaîne migrator>`.
- [x] **Step 4: Vérifier**
```
docker compose -f docker-compose.yml -f docker-compose.full.yml down -v
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
```
Expected: `/health` 200 ; tests d'intégration de Shared verts ; le test de CT-09-002 (Task 6) vérifie les attributs du rôle. Rejouer le runbook sur un volume créé avant la Task 3 (base existante) et consigner le résultat.

> **Point d'arrêt 1** (tâches 1 à 3) : validation des rôles et du runbook avant de toucher au code applicatif.

### Task 4: Socle des erreurs à code stable (C11, D5)

Placée avant le contexte d'établissement : les middlewares des Tasks 5 et 7 renvoient déjà des erreurs C11 (`establishment.*`).

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.Domain/Common/ErrorCategory.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.Domain/Common/Error.cs` (catégorie, `Error.Internal`, conversion implicite), `Healthy.Shared/src/Healthy.Shared.Web/ErrorResultExtensions.cs` (statut par `Category`, `detail` générique pour `Internal`), `Healthy.Shared/src/Healthy.Shared.Infrastructure/Middleware/GlobalExceptionMiddleware.cs`, `Healthy.Shared/src/Healthy.Shared.Application/Common/IntegrationEventFailure.cs` (décision par `Category`, constantes `DuplicateCode` et `ValidationCode` remplacées), `Healthy.Billing/src/Healthy.Billing.Application/IntegrationEvents/AppointmentCancelledIntegrationEventHandler.cs` (`Category != ErrorCategory.NotFound`), les 7 dépôts qui construisent `new Error("Internal", …)` (→ `Error.Internal(…)`), les tests qui vérifient l'extension `code`
- Test: `Healthy.Shared/tests/Healthy.Shared.Domain.Tests/Common/ErrorTests.cs`, `Healthy.Shared.Web.Tests/ErrorResultExtensionsTests.cs`, tests de `IntegrationEventFailure`

- [x] **Step 1:** tests rouges : `Error.NotFound("Patient", id).Code == "patient.not_found"` ; `Error.Conflict("…").Code == "common.conflict"` ; `Error.Internal("…")` → `common.internal`, catégorie `Internal` ; surcharge à code explicite ; `IntegrationEventFailure.IsDuplicate` vrai pour toute erreur de catégorie `Duplicate`, quel que soit son code ; problem+json : `code`, `category`, `type` = `https://healthy.ci/problems/<code>`, `correlationId`, `detail` générique pour `Internal` ; erreurs de validation conservent `errors`.
- [x] **Step 2:** implémenter et migrer ; aucune modification des messages existants (hors `detail` des erreurs internes) ; `git grep -n "\.Code \(==\|!=\)"` dans `src/` ne renvoie plus de comparaison à une catégorie.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Gateway et 7 services
```
Expected: verts.

### Task 5: Contexte d'établissement (D3, D4, D11)

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.Domain/Common/IEstablishmentScoped.cs` (`Guid EstablishmentId { get; }`), `IPatientScoped.cs` (`Guid PatientId { get; }`)
- Create: `Healthy.Shared/src/Healthy.Shared.Application/Establishments/IEstablishmentContext.cs` (`Guid? EstablishmentId`, `Guid? PatientId`), `IEstablishmentContextAccessor.cs` (`IDisposable Use(Guid? establishmentId, Guid? patientId = null)`, avec la règle de D3 sur les connexions déjà ouvertes)
- Create: `Healthy.Shared/src/Healthy.Shared.Web/Establishments/EstablishmentContextMiddleware.cs` (lit `X-Establishment-Id` et le claim `establishments` ; même règles que D10 côté service, réponses C11 ; lit `patient_id`), `EstablishmentContextExtensions.cs` (`AddEstablishmentContext()`, `UseEstablishmentContext()`)
- Create: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Establishments/EstablishmentContext.cs` (implémentation par requête, `AsyncLocal` pour `Use`), `IEstablishmentFilterSource.cs`, `EstablishmentRlsConnectionInterceptor.cs` (ouverture synchrone et asynchrone), `EstablishmentQueryFilterExtensions.cs` (`modelBuilder.ApplyEstablishmentQueryFilters<TContext>(TContext context)` selon D11), `EstablishmentRlsMigrationExtensions.cs` (`migrationBuilder.EnableEstablishmentRls(table, patientColumn: null)` qui génère `ENABLE` et `FORCE ROW LEVEL SECURITY` et la politique du DAT § 3 : `NULLIF(current_setting(…, true), '')::uuid`, `USING` et `WITH CHECK` identiques)
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/DevelopmentAuthenticationHandler.cs` (claim `establishments` depuis `Authentication:Development:Establishments`)
- Modify: `Program.cs` des 7 API (`AddEstablishmentContext`, `UseEstablishmentContext` après l'authentification) ; enregistrement de l'intercepteur dans les 7 `DependencyInjection.cs` d'infrastructure
- Test: `Healthy.Shared/tests/Healthy.Shared.Web.Tests/Establishments/*`, `Healthy.Shared.Infrastructure.Tests/Establishments/*`

- [x] **Step 1:** écrire les tests unitaires rouges (middleware : en-tête absent, invalide, non membre, membre ; accessor : imbrication et restauration ; intercepteur : chemins synchrone et asynchrone, chaîne vide sans contexte ; génération SQL de l'extension de migration, `NULLIF` et `WITH CHECK` compris ; filtre : l'expression du modèle référence l'instance du `DbContext`).
- [x] **Step 2:** implémenter ; format du claim : JSON `[{"id":"<uuid>","roles":["…"]}]` (sécurité § 2.2).
- [x] **Step 3: Vérifier**
```
dotnet build Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
```
Expected: verts ; aucun service ne change de comportement (aucune entité n'est encore `IEstablishmentScoped`).

### Task 6: Prouver l'isolation (tests croisés) et règles d'architecture (D11, D12)

**Files:**
- Create: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests/Establishments/IsolationTestDbContext.cs` (table `isolation_items` : `id`, `establishment_id`, `patient_id`, `label`, migration de test appelant `EnableEstablishmentRls`), `EstablishmentIsolationTests.cs`, `DatabaseRoleTests.cs`
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/EstablishmentRules.cs`
- Modify: les 8 projets `*.ArchitectureTests` (appel des nouvelles règles)

- [x] **Step 1:** tests d'intégration sous `healthy_app` (schéma créé sous `healthy_migrator`) : CT-09-003 (LINQ et `FromSqlRaw` sans filtre : zéro ligne de B), CT-09-004 (portée patient), CT-09-005 (deux requêtes successives sur la même connexion poolée, la seconde sans contexte : zéro ligne, aucune exception), CT-09-011 (deux `DbContext` successifs, établissements A puis B, filtre EF seul puis RLS seule), insertion d'une ligne de B sous le contexte A sans patient refusée par la politique, CT-09-002 (`rolsuper`, `rolbypassrls` faux, aucune table possédée).
- [x] **Step 2:** règles d'architecture : (a) toute entité qui expose une propriété `EstablishmentId` implémente `IEstablishmentScoped` (liste d'exceptions explicite, vide au départ) ; (b) aucun corps de méthode n'appelle `IgnoreQueryFilters()` en dehors d'une liste d'autorisation (vide), par analyse Mono.Cecil (D12), avec un test qui vérifie que la règle détecte un appel volontaire dans un assembly de test.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ArchitectureTests"   # 7 services
```
Expected: verts.

### Task 7: Établissement actif à la Gateway (D10)

**Files:**
- Create: `Healthy.Gateway/src/Healthy.Gateway/Middleware/EstablishmentHeaderMiddleware.cs`
- Modify: `Healthy.Gateway/src/Healthy.Gateway/Program.cs` (après `UseAuthentication`)
- Test: `Healthy.Gateway/tests/Healthy.Gateway.Tests/EstablishmentHeaderMiddlewareTests.cs`

- [x] **Step 1:** tests rouges des quatre cas de D10, réponses problem+json au format C11 (fourni par la Task 4).
- [x] **Step 2:** implémenter.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"
```
Expected: verts (CT-09-006).

> **Point d'arrêt 2** (tâches 4 à 7) : revue du socle des erreurs, du contexte d'établissement, de l'isolation et de la Gateway.

### Task 8: Erreurs sans corps, Gateway et Dashboard (D14)

**Files:**
- Modify: `Healthy.Shared/src/Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs` (`UseStatusCodePages` au format C11 pour les 7 services), `Healthy.Gateway/src/Healthy.Gateway/Program.cs` (même traitement et erreurs du proxy YARP)
- Modify: `Healthy.Dashboard/src/app/core/http/` (`httpErrorDetail` : clé de traduction `errors.<code>` si elle existe, sinon le message actuel par statut), `public/i18n/en.json`, `fr.json` (clés `errors.common.*`, `errors.auth.*`, `errors.establishment.*`)
- Test: `Healthy.Shared.Web.Tests` (401, 403, 404 de routage, 405), `Healthy.Gateway.Tests` (401 et 502 avec un service amont injoignable), tests Vitest de `httpErrorDetail`

- [x] **Step 1:** tests rouges.
- [x] **Step 2:** implémenter.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"   # Shared, Gateway et 7 services
cd Healthy.Dashboard && npx ng test --watch=false --coverage && npx ng lint
```
Expected: verts ; couverture au-dessus du cliquet (CT-09-007 automatisé).

### Task 9: Enveloppe d'événements v2 (D6, D7)

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/DataClassification.cs`, `EventClassificationAttribute.cs`
- Modify: `Healthy.Shared/src/Healthy.Shared.IntegrationEvents/IntegrationEvent.cs`, les 16 types d'événements (attribut), `Healthy.Shared/src/Healthy.Shared.Application/Common/IOutboxWriter.cs` (méthode typée seule), `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxWriter.cs` (variante à chaîne `internal`, `InternalsVisibleTo`), les 16 gestionnaires producteurs, `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/MessagingRules.cs`
- Modify: `docs/events/catalogue-evenements.md` (§ 3 : enveloppe réelle ; fiches : classification ; § 6.1 : marqué réalisé)
- Test: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Outbox/EfCoreOutboxWriterTests.cs`, intégration publication/consommation

- [x] **Step 1:** mettre à jour le catalogue d'abord (règle 2 du planning).
- [x] **Step 2:** tests rouges : enrichissement par la méthode typée, `Producer` par défaut et configuré, `EstablishmentId` repris du contexte s'il est absent et conservé s'il est renseigné, absence d'attribut → règle d'architecture rouge, désérialisation d'un ancien message (sans les nouveaux champs) par les consommateurs.
- [x] **Step 3:** implémenter et migrer les 16 gestionnaires.
- [x] **Step 4: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx
dotnet test Healthy.<Service>/Healthy.<Service>.slnx   # 7 services, intégration comprise (Docker sous WSL)
```
Expected: verts (CT-09-008).

> **Point d'arrêt 3** (tâches 8 et 9) : revue des erreurs sans corps, du Dashboard et de l'enveloppe, impact sur les consommateurs.

### Task 10: Idempotence des écritures (D8)

**Files:**
- Create: `Healthy.Shared/src/Healthy.Shared.Web/Idempotency/IdempotentAttribute.cs`, `IdempotencyFilter.cs`, `IdempotencyOptions.cs`, `IIdempotencyStore.cs`, `InMemoryIdempotencyStore.cs`, `IdempotencyServiceCollectionExtensions.cs` ; `Healthy.Shared/src/Healthy.Shared.Infrastructure/Caching/RedisIdempotencyStore.cs` (`SET … NX PX`)
- Modify: `Healthy.Shared/src/Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs` (enregistrement)
- Test: `Healthy.Shared/tests/Healthy.Shared.Web.Tests/Idempotency/IdempotencyFilterTests.cs` (serveur de test avec une action annotée), test d'intégration de `RedisIdempotencyStore` (Testcontainers Redis, dans `Healthy.Shared.Infrastructure.IntegrationTests`)

- [x] **Step 1:** tests rouges : CT-09-009 (rejeu identique, corps différent, concurrence avec deux requêtes simultanées sur la même clé — exactement une exécution, l'autre 409 —, clé absente, clé non UUID, isolation entre utilisateurs, expiration, 5xx et exception libèrent la clé) ; même scénario de concurrence contre Redis.
- [x] **Step 2:** implémenter.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~Idempotency"
```
Expected: verts (le test Redis sous WSL).

### Task 11: Couverture du contrat OpenAPI (D9)

**Files:**
- Create: `Healthy.Shared/tests/Healthy.Shared.Testing/Contracts/OpenApiContractCoverage.cs` (lecture YAML, normalisation `{id}` → `{}`, préfixes `/api/` et `/api/v{version}/`)
- Create: `Healthy.<Service>/tests/Healthy.<Service>.Api.Tests/Contract/ContractCoverageTests.cs` et `legacy-endpoints.txt` (7 services) ; idem pour la Gateway (routes propres uniquement : `/health`)
- Modify: `Directory.Packages.props` (YamlDotNet, licence MIT)

- [x] **Step 1:** générer `legacy-endpoints.txt` à partir des routes actuelles (une ligne `METHODE gabarit`), triées.
- [x] **Step 2:** test : toute route exposée ∈ contrat (`x-service` du service) ∪ liste figée ; toute ligne de la liste figée est encore exposée (sinon la retirer : la liste ne fait que décroître).
- [x] **Step 3:** CT-09-010 : test qui ajoute une route factice dans un hôte de test et attend l'échec.
- [x] **Step 4: Vérifier**
```
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ContractCoverage"   # 7 services
```
Expected: verts.

### Task 12: Documentation, campagne de recette et clôture

**Files:** Modify: `CLAUDE.md` (commandes : chaînes de connexion, migrations sous `healthy_migrator`), `README.md` (configuration de la base, en-tête `X-Establishment-Id`, `Idempotency-Key`, format d'erreurs), `docs/SECURITE.md` (§ 5 : identité de développement et établissements), `docs/RUNBOOKS.md`, `docs/cadrage/HEALTHY-Architecture-Technique.md` (écarts éventuels), `docs/realisation/recette/iteration-09.md`, note de réalisation, `planning/README.md` (statut)

- [x] **Step 1:** documentation alignée sur le réalisé.
- [x] **Step 2:** campagne : jouer CT-09-001 et CT-09-007 (manuels), constater les cas automatisés en CI.
- [x] **Step 3:** compléter « État constaté », « Limites restantes » (dont D13), « Décision de sortie ».
- [ ] **Step 4: Vérifier** : la CI de la PR est verte (`backend`, `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`).

## Dépendances

- Fusion de `feature/designsystem` dans `develop` (cadrage, contrat, charte) : **faite** (PR #51, `bd4151d`).
- DAT § 3 corrigé (`NULLIF`, `WITH CHECK`) avant la Task 5.
- Docker disponible (WSL) pour les tests d'intégration et la pile complète.

## Critères d'acceptation

1. Les services s'exécutent sous `healthy_app`, non superutilisateur, sans `BYPASSRLS`, propriétaire d'aucune table ; les migrations sous `healthy_migrator`.
2. Sur le contexte de test, aucune lecture ni écriture ne traverse la frontière entre deux établissements, y compris en SQL brut, à travers le pool de connexions et d'un `DbContext` à l'autre.
3. La Gateway applique D10 ; les services revérifient l'appartenance.
4. Toutes les erreurs HTTP des 7 services et de la Gateway, réponses sans corps comprises, suivent le format C11 ; aucun message d'exception interne n'est renvoyé ; le Dashboard reste fonctionnel.
5. Tout événement publié porte l'enveloppe v2 ; tout type d'événement est classifié ; les consommateurs existants lisent les anciens et les nouveaux messages et traitent toujours les doublons comme des succès.
6. Le filtre d'idempotence respecte D8, y compris sous concurrence.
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

Validation documentaire : catalogue § 3 et § 6.1, DAT § 3, runbook, `CLAUDE.md`, README à jour ; note de réalisation complète.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| Environnements locaux existants cassés par le changement de rôles | Moyen | Runbook de migration (changement de propriétaire objet par objet, `GRANT … ON ALL`), ou recréation des volumes ; runbook rejoué sur un volume existant ; annonce dans la note |
| Variables de session qui fuient d'une requête à l'autre via le pool | Critique | D3 et CT-09-005 |
| Filtre EF figé sur l'établissement de la première requête (cache du modèle) | Critique | D11 et CT-09-011 |
| Superutilisateur restant quelque part (tests, CI, compose) masquant la RLS | Élevé | CT-09-002 et revue de toutes les chaînes de connexion |
| Comparaison restante sur `Error.Code` qui change silencieusement un comportement (doublons des consommateurs) | Élevé | D5 (décisions par `Category`), recherche `git grep` en Task 4, CT-09-008 |
| Volume de la migration des erreurs (82 appels et 60 constructions directes) et régressions de tests | Moyen | Fabriques conservées (D5) ; migration mécanique, tests existants comme filet |
| Consommateurs incapables de lire l'enveloppe enrichie | Élevé | Ajout de champs seulement ; test de désérialisation croisée (ancien et nouveau format) |
| Double exécution d'une création sous concurrence | Élevé | Réservation atomique (D8), test de concurrence en mémoire et sur Redis |
| Écriture au titre d'un patient acceptée dans tout établissement au niveau base | Moyen | D13 : contrôle applicatif à l'itération 11, réexamen à l'itération 12 |
| Écart entre la version de PostgreSQL des tests (16) et du compose (19) | Faible | Connu (REV-08-009) ; RLS identique sur ces versions |

## Décision de sortie

L'itération est close quand les critères 1 à 8 sont remplis, la recette jouée et la PR fusionnée avec la CI verte. L'itération 10 (socle front et mobile) peut alors démarrer ; l'itération 11 s'appuiera sur le contexte d'établissement, le claim `establishments` (format fixé ici) et le format d'erreurs.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 3 | Trace, recette, rôles PostgreSQL |
| 2 | 4 à 7 | Socle des erreurs C11, contexte d'établissement, isolation prouvée, Gateway |
| 3 | 8 et 9 | Erreurs sans corps et Dashboard, enveloppe d'événements v2 |
| 4 | 10 à 12 | Idempotence, couverture du contrat, documentation et recette |

Chaque groupe suit la boucle de la méthode : implémenteur (Sonnet), relecteur en contexte vierge (Opus), corrections, contre-revue, puis message de commit proposé.

## Historique du plan

| Date | Modification |
| --- | --- |
| 02/12/2026 | Plan rédigé (D1 : ports reportés aux itérations consommatrices, écart au découpage) et validé par l'utilisateur |
| 03/12/2026 | Révision après analyse du plan contre le code : D3 (`NULLIF`, ouverture synchrone et asynchrone, `Use` sur connexion ouverte), D2 et runbook (`GRANT … ON ALL`, abandon de `REASSIGN OWNED BY postgres`), D5 (catégories complètes, `Error.Internal` pour 60 constructions directes, décisions par `Category`, `detail` générique des erreurs internes), D7 (`EstablishmentId` depuis le contexte, variante à chaîne retirée de l'interface), D8 (réservation atomique, sort des 5xx) ; nouvelles décisions D11 (filtre EF lu sur le `DbContext`), D12 (règle `IgnoreQueryFilters` par Mono.Cecil), D13 (`WITH CHECK`), D14 (erreurs sans corps et Gateway) ; socle des erreurs avancé en Task 4 (point d'arrêt 2), tâches renumérotées 1 à 12 ; CT-09-011 ajouté ; dépendance `feature/designsystem` levée |
