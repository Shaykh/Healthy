# Iteration 09 - Notes de realisation

Socle back-end de la plateforme : rôles PostgreSQL séparés, erreurs à code stable, contexte d'établissement et isolation prouvée (filtre EF Core et RLS), établissement actif à la Gateway, enveloppe d'événements v2, idempotence des écritures, couverture du contrat OpenAPI. Plan : [planning/iteration-09-socle-back-end-plateforme.md](../../../planning/iteration-09-socle-back-end-plateforme.md) (version révisée du 03/12/2026).

## Portée

Livrer les mécanismes transverses dont dépendent les itérations 10 à 20, chacun prouvé par des tests, sans régression des 7 services (voir « Périmètre » du plan). Exclus : ports et simulateurs des intégrations externes (D1), politiques POL-1xx et `IAccessGuard` (itération 11), workspace Angular et MAUI (itération 10), tables métier multi-établissements (itération 12), révision des payloads existants qui portent des données personnelles.

## Decisions initiales

**Référence de base** : `71698c2` (`git rev-parse HEAD` du 03/12/2026, branche `iteration/09_socle_plateforme` créée depuis `develop` local, qui contient déjà `feature/designsystem`, PR #51, `bd4151d`). `develop` local est en avance d'un commit sur `origin/develop` (`71698c2`, révision du plan) : c'est voulu. Elle délimite le diff à relire.

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Ports et simulateurs d'intégrations externes reportés aux itérations qui les consomment (11, 12, 16, 17) | Plan |
| D2 | Rôles PostgreSQL `healthy_migrator` (propriétaire) et `healthy_app` (ni `SUPERUSER` ni `BYPASSRLS`), mots de passe par `HEALTHY_DB_APP_PASSWORD` et `HEALTHY_DB_MIGRATOR_PASSWORD` | Plan ; **livré (Task 3)** |
| D3 | Variables de session `app.establishment_id` et `app.patient_id` positionnées à chaque ouverture de connexion, politique par `NULLIF(…)::uuid` | Plan |
| D4 | `IEstablishmentContext` et `IEstablishmentContextAccessor` (`Use`), aucun contournement de la RLS | Plan |
| D5 | `Error(Code, Message, Category)`, fabriques conservées, codes stables, décisions par `Category`, `detail` générique pour `Internal` | Plan |
| D6 | `[EventClassification]` obligatoire sur chaque événement d'intégration (règle d'architecture) | Plan |
| D7 | Enveloppe v2 (`EventVersion`, `Producer`, `CorrelationId`, `EstablishmentId`, `DataClassification`), `IOutboxWriter.EnqueueAsync<TEvent>` | Plan |
| D8 | Idempotence : `[Idempotent]`, `IdempotencyFilter`, réservation atomique (Redis `SET NX PX` ou mémoire) | Plan |
| D9 | Couverture du contrat : `OpenApiContractCoverage`, `legacy-endpoints.txt` décroissant | Plan |
| D10 | Gateway : `X-Establishment-Id` (absent, anonyme, non UUID, non membre) | Plan |
| D11 | Filtre EF lu sur l'instance du `DbContext`, aligné sur la RLS | Plan |
| D12 | Règle `IgnoreQueryFilters` par analyse Mono.Cecil | Plan |
| D13 | `WITH CHECK` identique à `USING` ; limite assumée sur les écritures au titre d'un patient (réexamen à l'itération 12) | Plan |
| D14 | Réponses d'erreur sans corps au format C11 (`UseStatusCodePages`, erreurs du proxy YARP) | Plan |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note créée, section du `docs/realisation/README.md`, branche créée depuis `develop`, référence de départ consignée |
| Task 2 | Cahier de recette CT-09-001 à 011 rédigé (cas dérivés des critères d'acceptation) |
| Task 3 | `dotnet test` sans Docker de Shared et des 7 services dont l'`appsettings.json` change ; `dotnet format --verify-no-changes` ; sous WSL : pile complète neuve (`/health` 200, migrations sous `healthy_migrator`, API sous `healthy_app`), tests d'intégration de Shared, runbook rejoué sur un volume créé avant la Task 3 |
| Task 4 | `dotnet test --filter "Category!=Integration"` (Shared, Gateway, 7 services) ; `git grep` des comparaisons à `Error.Code` |
| Task 5 | `dotnet build` et tests de Shared sans Docker |
| Task 6 | Tests d'intégration de Shared (WSL) ; tests d'architecture des 7 services |
| Task 7 | Tests de la Gateway |
| Task 8 | Tests des solutions ; `npx ng test --watch=false --coverage` et `npx ng lint` |
| Task 9 | Tests de Shared et des 7 services, intégration comprise (WSL) |
| Task 10 | Tests `Idempotency` (le test Redis sous WSL) |
| Task 11 | Tests `ContractCoverage` des 7 services |
| Task 12 | Campagne : CT-09-001 et CT-09-007 manuels ; CI de la PR verte (`backend`, `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`) |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 et 2 faits (voir « Avancement Task 1 ») |
| Task 2 : cahier de recette | Step 1 fait : CT-09-001 à 011 rédigés dans [recette/iteration-09.md](../recette/iteration-09.md) |
| Task 3 : rôles PostgreSQL (D2) | Steps 1 à 4 faits (voir « Avancement Task 3 ») ; **point d'arrêt 1 soumis à l'utilisateur** |
| Task 4 : socle des erreurs C11 (D5) | Steps 1 à 3 faits (voir « Avancement Task 4 ») |
| Task 5 : contexte d'établissement (D3, D4, D11) | Steps 1 à 3 faits (voir « Avancement Task 5 ») |
| Task 6 : preuve d'isolation et règles d'architecture | Steps 1 à 3 faits (voir « Avancement Task 6 ») ; **tests d'intégration validés sous WSL** |
| Task 7 : établissement actif à la Gateway (D10) | Steps 1 à 3 faits (voir « Avancement Task 7 ») ; **point d'arrêt 2 soumis à l'utilisateur** |
| Task 8 : erreurs sans corps, Gateway et Dashboard (D14) | Steps 1 à 3 faits (voir « Avancement Task 8 ») |
| Task 9 : enveloppe d'événements v2 (D6, D7) | Steps 1 à 4 faits (voir « Avancement Task 9 ») ; **point d'arrêt 3 soumis à l'utilisateur** |
| Task 10 : idempotence des écritures (D8) | Steps 1 à 3 faits (voir « Avancement Task 10 ») |
| Task 11 : couverture du contrat OpenAPI (D9) | Steps 1 à 4 faits (voir « Avancement Task 11 ») |
| Task 12 : documentation, campagne, clôture | Steps 1 à 3 faits ; Step 4 (CI de la PR) **à constater par l'utilisateur** ; **point d'arrêt 4 soumis à l'utilisateur** (voir « Avancement Task 12 ») |

## Avancement Task 1 : trace de réalisation de l'itération 09

### Step 1 : note et README

Note créée (ce document : décisions D1 à D14, validations attendues, référence de base). Section « Iteration 09 - Socle back-end de la plateforme » ajoutée à `docs/realisation/README.md` (contrats à respecter, lien vers la note et le cahier de recette) et ligne 09 ajoutée au tableau « Statut » (en cours).

### Step 2 : branche

`git checkout -b iteration/09_socle_plateforme` depuis `develop` local : référence de départ `71698c260262299d6e22bce15f0aa0f8f64ab5cf`, arbre de travail propre au départ.

## Avancement Task 2 : cahier de recette

`docs/realisation/recette/iteration-09.md` : CT-09-001 à CT-09-011 (type, exigence, tâche qui livre le cas, test automatisé ou procédure, statut « À jouer »), prérequis de l'environnement (volume neuf, mots de passe de développement, WSL), pas-à-pas manuel de CT-09-001 (pile locale fraîche : migrations, rôles, propriétaires, connexions) et du volet Dashboard de CT-09-007, matrice critères d'acceptation et cas, synthèse de campagne à compléter à la Task 12. Les noms de classes de test viennent du plan ; les noms de méthodes seront ajoutés à la livraison de chaque tâche. Le skill « cahier-de-recette » n'a pas été utilisé : le format est celui des cahiers existants (`recette/iteration-08.md`), comme demandé.

## Avancement Task 3 : séparation des rôles PostgreSQL (D2)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `docker/postgres/init.sh` (nouveau, LF) | Appelé par l'entrypoint PostgreSQL au premier démarrage : lit `HEALTHY_DB_APP_PASSWORD` et `HEALTHY_DB_MIGRATOR_PASSWORD` (obligatoires, sinon échec), appelle `psql` (`ON_ERROR_STOP`) sur `init.sql` puis, pour chacune des 7 bases, sur `init-database.sql`. Les mots de passe passent en variables psql (`:'app_password'`), jamais en dur. |
| `docker/postgres/init.sql` | Remplacé : crée `healthy_migrator` et `healthy_app` (`LOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE`). Les `CREATE DATABASE` sont déplacés dans `init-database.sql`. |
| `docker/postgres/init-database.sql` (nouveau) | Par base (variable psql `database`) : `CREATE DATABASE … OWNER healthy_migrator`, `GRANT CONNECT … TO healthy_app`, puis dans la base `ALTER SCHEMA public OWNER TO healthy_migrator`, `GRANT USAGE ON SCHEMA public`, `ALTER DEFAULT PRIVILEGES FOR ROLE healthy_migrator IN SCHEMA public` (`SELECT, INSERT, UPDATE, DELETE` sur les tables, `USAGE, SELECT` sur les séquences). |
| `docker-compose.yml` | Service `postgres` : variables `HEALTHY_DB_APP_PASSWORD` et `HEALTHY_DB_MIGRATOR_PASSWORD` (valeurs de développement par défaut, comme `POSTGRES_PASSWORD`) ; `init.sh` monté dans `/docker-entrypoint-initdb.d`, les deux fichiers SQL montés hors de ce dossier (`/opt/healthy/postgres`) pour que l'entrypoint ne les exécute pas seuls. |
| `docker-compose.full.yml` | `migrations` : `HEALTHY_DB_MIGRATOR_USER` et `HEALTHY_DB_MIGRATOR_PASSWORD` ; les 7 API : `Username=healthy_app;Password=${HEALTHY_DB_APP_PASSWORD:-healthy_app_dev}`. Plus aucune référence à `POSTGRES_USER` ni à `POSTGRES_PASSWORD` côté services. |
| `docker/migrations/run-migrations.sh` | Utilise `healthy_migrator` (`HEALTHY_DB_MIGRATOR_USER`, défaut `healthy_migrator`) et `HEALTHY_DB_MIGRATOR_PASSWORD` (obligatoire, aucune valeur par défaut dans le script). Fins de ligne CRLF de la copie de travail conservées (l'index est en LF). |
| `.env.example` | Ajout de `HEALTHY_DB_APP_PASSWORD=healthy_app_dev` et `HEALTHY_DB_MIGRATOR_PASSWORD=healthy_migrator_dev` (valeurs de développement explicites, commentées). |
| `Healthy.*/src/*.Api/appsettings.json` (7) | `Username=healthy_app;Password=healthy_app_dev` (hôte `localhost`, développement). |
| `Healthy.Shared/tests/Healthy.Shared.Testing/Containers/PostgreSqlFixture.cs` | `InitializeAsync` crée les deux rôles après le démarrage du conteneur ; `AppConnectionString` et `MigratorConnectionString` (base par défaut) ; helpers statiques `ToAppConnectionString(string)` et `ToMigratorConnectionString(string)` pour une base créée par `CreateDatabaseAsync` ; `CreateDatabaseAsync` crée la base comme `init-database.sql` (propriétaire `healthy_migrator`, droits de `healthy_app`) et renvoie toujours la chaîne du superutilisateur du conteneur. |
| `docs/RUNBOOKS.md` | Commandes de migration avec `--connection` (rôle `healthy_migrator`), variables du job `migrations`, étape 4 de la recréation du volume (`init.sh`), nouvelle section « Séparation des rôles PostgreSQL (itération 09, D2) : convertir une base existante ». |

### Écarts au plan

1. **Découpage des SQL** : le plan parle d'un `init.sh` appelant `psql` ; `init.sql` est conservé pour les rôles et un second fichier, `init-database.sql`, porte le traitement par base (un seul fichier répété sept fois, ou un fichier `\connect` par base, aurait dupliqué les droits). Pas d'effet sur le contrat.
2. **Séquences liées dans le runbook** : le bloc `DO` du runbook exclut les séquences liées à une colonne (identité ou `serial`) du `ALTER SEQUENCE … OWNER TO`, car PostgreSQL les refuse (`cannot change owner of sequence "t_id_seq" … linked to table`, vérifié sur une base jetable) ; elles changent de propriétaire avec leur table. Les bases actuelles n'ont aucune séquence, la garde ne sert qu'aux bases futures. Le plan demandait `ALTER SEQUENCE` pour chaque objet de `pg_sequences` : l'intention est respectée, la garde évite un échec.
3. **`appsettings.Development.json` inexistants** : le plan cite `appsettings.json` et `appsettings.Development.json` ; aucune API n'a de fichier `appsettings.Development.json` (seul `appsettings.json` existe). Les 7 `appsettings.json` sont modifiés, aucun fichier créé.
4. **Mots de passe de développement dans les fichiers compose** : les valeurs par défaut (`healthy_app_dev`, `healthy_migrator_dev`) figurent aussi dans `docker-compose*.yml` (`${VAR:-valeur}`) et les `appsettings.json`, comme le faisaient déjà `postgres` / `postgres`. Raison : le job `e2e` de la CI et un poste sans `.env` démarrent la pile sans variable ; une variable obligatoire (`${VAR:?}`) les casserait. Aucun mot de passe réel ; le risque reste celui déjà tenu dans [RISKS_AND_IMPROVEMENTS.md](../../RISKS_AND_IMPROVEMENTS.md) (mis à jour).
5. **Fichiers hors liste du plan, modifiés pour rester cohérents** (commandes de migration devenues fausses sans `--connection` : `healthy_app` ne peut plus créer de table) : `README.md` (démarrage rapide, section 3 des migrations, dépannage de la connexion, ligne PostgreSQL du tableau), `docs/realisation/recette/environnement-recette-locale.md` (identifiants, étape 2), `docs/RISKS_AND_IMPROVEMENTS.md` (valeurs par défaut). La mise à jour complète du README et de `CLAUDE.md` reste à la Task 12.
6. **Tests des services non modifiés** : plusieurs tests unitaires des API et de l'infrastructure (`HealthCheckExtensionsTests`, `DependencyInjectionTests`) portent encore `Username=postgres;Password=postgres` ou `Username=test` : ce sont des chaînes factices, aucune connexion n'est ouverte, elles ne désignent aucun superutilisateur côté service. Laissées telles quelles.
7. **Tests d'intégration des services** : ils se connectent toujours en superutilisateur du conteneur de test (`CreateDatabaseAsync` renvoie la chaîne du superutilisateur). Aucune table n'est encore protégée par la RLS ; le passage de ces tests sous `healthy_app` (schéma migré sous `healthy_migrator`) est traité avec la preuve d'isolation (Task 6, `IsolationTestDbContext` et `DatabaseRoleTests`) et à l'itération 12 pour les tables métier. Point ouvert à confirmer au point d'arrêt.
8. **Fins de ligne** : la copie de travail est en CRLF (`core.autocrlf=true`, aucun `.gitattributes`), l'index en LF. Fichiers existants conservés tels quels ; `init.sh` créé en LF ; `init.sql` et `init-database.sql` en CRLF comme `init.sql` d'origine. Pour les validations sous WSL, la copie `~/hs-it` est normalisée en LF (sinon `run-migrations.sh` et `init.sh` échoueraient sous Linux). **Piège constaté** : `sed -i` de Git Bash retire les CR ; les fichiers CRLF modifiés avec `sed` ont été rétablis en CRLF (`git ls-files --eol` : `w/crlf` partout).

### Vérification des chaînes de connexion du dépôt (risque « superutilisateur restant »)

| Emplacement | Constat |
| --- | --- |
| `docker-compose.full.yml` (7 API, job `migrations`) | `healthy_app` et `healthy_migrator` |
| `docker-compose.yml` | `POSTGRES_USER` / `POSTGRES_PASSWORD` : seulement le superutilisateur du conteneur (initialisation, `pg_isready`) |
| `Healthy.*/src/*.Api/appsettings.json` (7) | `healthy_app` |
| `Healthy.Gateway`, `Healthy.E2E` | Aucune chaîne PostgreSQL (la Gateway ne se connecte qu'à Redis ; les E2E passent par la Gateway) |
| `.github/workflows/ci.yml`, job `e2e` | `docker compose … up -d --build` sans variable : les valeurs par défaut des fichiers compose s'appliquent, aucune adaptation nécessaire. Job `integration` : Testcontainers (`PostgreSqlFixture`), pas de variable. |
| `docs/` et README | Mis à jour (écart 5) ; `docs/cadrage/` non modifié (pas de chaîne de connexion) |
| Tests des services | Chaînes factices (écart 6) ; tests d'intégration : superutilisateur du conteneur de test (écart 7) |

### Step 4 : validations

**Unitaires et format (Windows, sans Docker).**

| Solution | Résultat |
| --- | --- |
| Shared | 322 verts (Domain 51, Application 53, Architecture 45, Web 27, Infrastructure 146) |
| Patient | 141 verts (8, 64, 39, 7, 23) |
| Staff | 128 verts (17, 47, 27, 7, 30) |
| Billing | 158 verts (19, 94, 20, 7, 18) |
| Inventory | 107 verts (7, 46, 25, 7, 22) |
| MedicalRecords | 107 verts (4, 57, 21, 7, 18) |
| Appointment | 247 verts (68, 114, 33, 7, 25) |
| Notification | 65 verts (4, 44, 7, 7, 3) |
| `dotnet build Healthy.Shared/Healthy.Shared.slnx` | 0 avertissement, 0 erreur |
| `dotnet format Healthy.Shared/Healthy.Shared.slnx --verify-no-changes` | code de sortie 0 |

La Gateway et les tests d'intégration des services n'ont pas été rejoués (aucun fichier concerné modifié ; les tests d'intégration des services relèvent du point d'arrêt suivant).

**Pile complète sous WSL (copie `~/hs-it`, projet Compose `hs-it`).** Le conteneur Docker de WSL ne survit pas à la fermeture de la session WSL : une session de maintien (`sleep`) a été gardée ouverte pendant les validations. Les trois conteneurs `healthy-*` du poste de l'utilisateur ont été renommés temporairement (`*-user-bak`, noms de conteneur fixes du compose) puis rétablis ; son volume `healthy_healthy_postgres_data` n'a pas été touché.

1. **Volume neuf, version de la Task 3** (après `down -v`) : `init.sh` exécuté (`running /docker-entrypoint-initdb.d/init.sh`, deux `CREATE ROLE`, sept bases) ; `GET http://localhost:5160/health` : **200** à la première tentative, les 7 backends et Redis `Healthy` ; job `migrations` terminé (code 0, sept « Applying migrations for … » puis « All migrations applied ») sous `healthy_migrator` ; `pg_roles` : `healthy_app` et `healthy_migrator` avec `rolsuper`, `rolbypassrls`, `rolcreatedb`, `rolcreaterole` tous à `f` ; `\du` : `postgres` seul superutilisateur ; dans les 7 bases, 0 table n'appartient à un autre rôle que `healthy_migrator` (4, 4, 5, 3, 4, 3, 3 tables) ; `pg_stat_activity` : les 7 services connectés sous `healthy_app` uniquement ; les 7 API répondent `200` sur `/health`. Écriture de bout en bout (jeton Keycloak de `e2e-admin`) : `POST /api/v1/Patients` par la Gateway → **201**, `GET` → 200, ligne `patient.created` de l'outbox publiée (`ProcessedAtUtc` renseigné) puis dossier médical créé par le consommateur de MedicalRecords (1 ligne) : le processeur d'outbox, le consommateur et les API fonctionnent sous `healthy_app`.
2. **Tests d'intégration de Shared** (`dotnet test Healthy.Shared.slnx --filter "Category=Integration"` sous WSL, `PostgreSqlFixture` avec rôles) : **40 verts**, 0 échec. Le SDK de WSL (10.0.115) étant plus ancien que `global.json` (10.0.403), la version du seul `global.json` de la copie jetable `~/hs-it` a été abaissée ; le dépôt n'est pas modifié.
3. **Runbook sur un volume créé avant la Task 3.** Volume créé par la version `develop` d'origine (`git archive HEAD`, job `migrations` sous `postgres`, 7 bases migrées, aucun rôle `healthy_*`, toutes les tables propriétés de `postgres`). Le texte du runbook a été **extrait de `docs/RUNBOOKS.md`** (blocs `bash` de la section) puis exécuté tel quel : rôles créés, 7 bases converties. Résultat : propriétaire de chaque base et de `public` : `healthy_migrator` ; 0 table et 0 séquence restant à un autre propriétaire (`__EFMigrationsHistory` comprise) ; `healthy_app` lit `__EFMigrationsHistory` mais ne peut pas créer de table (`permission denied for schema public`) ; historiques de migrations intacts (5, 9, 10, 4, 8, 3, 4 lignes avant et après). La pile de la Task 3 a ensuite été démarrée **sur ce même volume** (`up -d --build`, sans `down -v`) : `/health` **200**, job `migrations` sous `healthy_migrator` (aucune migration à appliquer, code 0), 7 API `200`, connexions sous `healthy_app` uniquement. Procédure validée. Piège constaté et traité dans le runbook : `REASSIGN OWNED BY postgres` n'est pas utilisé (plan) ; `ALTER SEQUENCE` sur une séquence liée à une colonne échoue (écart 2).
4. Pile arrêtée (`down -v`) à la fin ; copie `~/hs-old` supprimée, `~/hs-it` conservée.

### Points à confirmer au point d'arrêt 1

- Écart 7 : les tests d'intégration des services restent sous le superutilisateur du conteneur de test jusqu'à la Task 6 (et l'itération 12 pour les tables métier).
- Écart 4 : valeurs de développement par défaut dans les fichiers compose et les `appsettings.json`.
- `.gitattributes` absent : les `.sh` sont en CRLF dans la copie de travail Windows (`autocrlf=true`) et en LF dans l'index ; un `.gitattributes` imposant `*.sh text eol=lf` éviterait le piège sous Docker Desktop. Non ajouté (hors plan).
- Volume local existant de l'utilisateur (`healthy_healthy_postgres_data`) : à convertir par le runbook (ou recréer) avant de relancer la pile avec cette branche.

## Avancement Task 4 : socle des erreurs à code stable (C11, D5)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `Healthy.Shared.Domain/Common/ErrorCategory.cs` (nouveau) | `NotFound`, `Validation`, `InvalidOperation`, `Conflict`, `Duplicate`, `Internal` (ordre du plan), puis `Forbidden` (décision 5 ci-dessous) |
| `Healthy.Shared.Domain/Common/Error.cs` | `Error(Code, Message, Category)` ; fabriques conservées : `NotFound(entity, id)` → `<entité en snake_case>.not_found` (`MedicalRecord` → `medical_record.not_found`), `Conflict` → `common.conflict`, `Duplicate` → `common.duplicate`, `Validation` → `common.validation`, `InvalidOperation` → `common.invalid_operation` ; `Error.Internal(message)` → `common.internal` ; conversion implicite depuis une chaîne → `common.internal` / `Internal` ; surcharges à code explicite pour toutes les fabriques |
| `Healthy.Shared.Infrastructure/Middleware/ProblemDetailsWriter.cs` (nouveau) | Construction et écriture du problem+json de la plateforme : `type` = `https://healthy.ci/problems/<code>`, extensions `code`, `category`, `correlationId`, titre par statut, message générique des erreurs internes. Partagé par `ErrorResultExtensions`, `GlobalExceptionMiddleware`, les middlewares d'établissement (Tasks 5 et 7) |
| `Healthy.Shared.Web/ErrorResultExtensions.cs` | Statut par `Category` (jamais par `Code`), problem+json C11 ; pour `Internal`, `detail` générique, le message d'origine est conservé à part (`ConditionalWeakTable`) |
| `Healthy.Shared.Web/ProblemDetailsEnrichmentFilter.cs` (nouveau), `ApiDefaultsExtensions.cs` | Filtre de résultat (`IAlwaysRunResultFilter`) enregistré pour tous les contrôleurs : ajoute `correlationId`, **journalise le message d'origine** des erreurs internes avec l'identifiant de corrélation, donne `code` = `common.validation`, `category` = `Validation` et `type` aux erreurs de liaison de modèle (`ValidationProblemDetails`, qui gardent leur extension `errors`) |
| `Healthy.Shared.Infrastructure/Middleware/GlobalExceptionMiddleware.cs` | Format C11 : `type` `…/common.internal`, `code`, `category` `Internal`, `correlationId` ; titre et détail inchangés |
| `Healthy.Shared.Application/Common/IntegrationEventFailure.cs` | Décisions par `Category` (`IsDuplicate` : catégorie `Duplicate`, quel que soit le code ; `ToException` : `PermanentIntegrationEventException` pour la catégorie `Validation`) ; constantes `DuplicateCode` et `ValidationCode` supprimées (aucune autre utilisation) |
| `Healthy.Billing.Application/IntegrationEvents/AppointmentCancelledIntegrationEventHandler.cs` | `Category != ErrorCategory.NotFound` |
| 7 dépôts d'infrastructure | 60 `new Error("Internal", …)` → `Error.Internal(…)` (messages inchangés) |

`git grep -nE "\.Code (==|!=)" -- "*/src/*"` : aucune ligne (la comparaison de Billing et celles d'`IntegrationEventFailure` ont disparu).

### Décisions et écarts

1. **`Error.None`** porte la catégorie `Internal` (une catégorie est obligatoire ; une erreur nulle mal utilisée ne doit jamais passer pour un succès).
2. **Surcharges à code explicite** : code en premier argument (`Conflict(code, message)`, `Validation(code, message)`, `Internal(code, message)`…) ; pour `NotFound`, `NotFound(code, entity, id)` (la forme à deux arguments `NotFound(entity, id)` reste celle du code existant). Aucune n'est encore utilisée en production : elles arrivent avec les nouvelles US.
3. **Journalisation du message d'origine** : `ToObjectResult()` n'a pas accès au contexte HTTP ; une sous-classe d'`ObjectResult` aurait cassé 54 assertions `ShouldBeOfType<ObjectResult>` des tests des contrôleurs. Le message est donc conservé dans une table faible et journalisé par le filtre `ProblemDetailsEnrichmentFilter` (ajout hors liste du plan, nécessaire pour D5 et pour `correlationId`). Hors pipeline MVC (test unitaire d'un contrôleur appelé directement), rien n'est journalisé.
4. **`GlobalExceptionMiddleware` en Development** : le message d'exception et le type de l'exception étaient renvoyés en environnement Development (comportement préexistant, verrouillé par deux tests). **Décision du 03/12/2026, validée par l'utilisateur** : plus aucun message, type ni pile d'exception dans la réponse HTTP, y compris en Development ; ils ne sont que dans les journaux, avec le `correlationId`. Appliquée par la revue de fin d'itération (REV-09-007) : voir « Corrections de la revue de fin d'itération ».
5. **`category` des erreurs d'établissement** : D5 fixait six catégories, aucune n'était « accès refusé » ; l'implémentation initiale donnait à `establishment.not_member` (403) la catégorie `InvalidOperation`, que `ErrorResultExtensions` traduit en 400 (incohérence relevée au point d'arrêt 2). **Décision du 03/12/2026, validée par l'utilisateur** : septième catégorie `Forbidden` (HTTP 403), ajoutée en fin d'énumération pour ne pas changer les valeurs des autres, avec les fabriques `Error.Forbidden(message)` → `common.forbidden` et `Error.Forbidden(code, message)` ; `establishment.not_member` porte `Forbidden`, `establishment.invalid_id` (400) garde `Validation`. Correctif commencé par les tests rouges (`EstablishmentHeaderMiddlewareTests` et `EstablishmentContextMiddlewareTests` : catégorie `Forbidden` attendue ; `ErrorResultExtensionsTests` : `Forbidden` → 403 ; `ErrorTests` : fabriques ; `IntegrationEventFailureTests` : `Forbidden` n'est pas un doublon). `auth.forbidden` (Task 8) utilisera la même catégorie.
6. **Erreurs de liaison de modèle** : traitées par le filtre (ci-dessus) pour que toutes les erreurs 400 des contrôleurs aient `code` et `category` ; le plan ne les citait pas explicitement.

### Tests existants adaptés (aucun supprimé ni affaibli)

Raison commune : le champ `Code` n'est plus une catégorie ; l'intention de ces tests (la catégorie de l'erreur) est conservée en lisant `Category`.

| Adaptation | Fichiers | Justification |
| --- | --- | --- |
| `result.Error.Code.ShouldBe("NotFound")` (et `Validation`, `Conflict`, `Duplicate`, `Internal`, `InvalidOperation`) → `result.Error.Category.ShouldBe(ErrorCategory.NotFound)`, 125 assertions | 57 fichiers de tests des 7 services (domaine, application, infrastructure, 3 tests d'intégration de concurrence) ; `using Healthy.Shared.Domain.Common;` ajouté à 18 d'entre eux | Même assertion sur la catégorie ; `Error.Code` vaut désormais `patient.not_found`, `common.conflict`… |
| `NotificationRepositoryTests` : `Code.ShouldNotBe("Conflict")` → `Category.ShouldNotBe(ErrorCategory.Conflict)` | 1 fichier | Idem |
| `new Error("Internal", …)` → `Error.Internal(…)` | 7 occurrences dans 7 fichiers de tests | Constructeur à trois arguments ; même erreur (catégorie `Internal`) |
| `new Error("Unknown", "Unknown error")` → `Error.Internal("Unknown error")` | 6 fichiers de tests de contrôleurs | Les catégories sont fermées : « code inconnu → 500 » devient « erreur interne → 500 » ; la même assertion de statut 500 est conservée |
| Théories à codes transitoires (`[InlineData("NotFound")]`…) → `[InlineData(ErrorCategory.NotFound)]`, erreur `new Error("common.transient", …, category)`, méthodes renommées `…WithTransientCategory_…` | `AppointmentCancelledIntegrationEventHandlerTests`, `AppointmentCompletedIntegrationEventHandlerTests`, `PatientCreatedIntegrationEventHandlerTests` | Mêmes cas, exprimés en catégories |
| `ErrorTests`, `ErrorResultExtensionsTests`, `IntegrationEventFailureTests` | 3 fichiers de Shared | Réécrits pour le nouveau contrat ; cas conservés (statuts, doublon, validation permanente, transitoires) et cas ajoutés (codes stables, snake_case, surcharges, catégorie qui prime sur le code, `detail` générique, filtre) |
| `GlobalExceptionMiddlewareTests` | 1 fichier | Un test ajouté (code, catégorie, `type`, `correlationId`, aucune fuite du message) ; aucun existant modifié |

Tests ajoutés dans Billing : 2 (catégorie `NotFound` avec code spécifique : rien à annuler ; code « not found » avec catégorie `Internal` : exception, donc retry).

## Avancement Task 5 : contexte d'établissement (D3, D4, D11)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `Healthy.Shared.Domain/Common/IEstablishmentScoped.cs`, `IPatientScoped.cs` (nouveaux) | Marqueurs (`Guid EstablishmentId`, `Guid PatientId`) |
| `Healthy.Shared.Application/Establishments/IEstablishmentContext.cs`, `IEstablishmentContextAccessor.cs` (nouveaux) | Lecture (`Guid? EstablishmentId`, `Guid? PatientId`) et écriture (`IDisposable Use(Guid? establishmentId, Guid? patientId = null)`) ; la règle de D3 sur les connexions déjà ouvertes est documentée sur l'accessor |
| `Healthy.Shared.Infrastructure/Establishments/EstablishmentContext.cs` | Implémentation unique des deux interfaces : valeur courante dans un `AsyncLocal`, `Use` imbriquable, restauration idempotente |
| `…/IEstablishmentFilterSource.cs` | `CurrentEstablishmentId`, `CurrentPatientId`, implémentés par le `DbContext` |
| `…/EstablishmentRlsConnectionInterceptor.cs` | `ConnectionOpened` et `ConnectionOpenedAsync` : `SELECT set_config('app.establishment_id', @establishment_id, false), set_config('app.patient_id', @patient_id, false)`, chaîne vide sans contexte |
| `…/EstablishmentQueryFilterExtensions.cs` | `ApplyEstablishmentQueryFilters<TContext>(TContext context)` : un filtre par entité racine non possédée, constante typée `TContext` ; `ET`/`OU` des deux termes selon les marqueurs |
| `…/EstablishmentRlsMigrationExtensions.cs` | `EnableEstablishmentRls(table, patientColumn: null, establishmentColumn: "establishment_id", schema: null)` : `ENABLE` et `FORCE ROW LEVEL SECURITY`, politique `establishment_isolation`, `NULLIF(current_setting(…, true), '')::uuid`, `USING` et `WITH CHECK` identiques ; identifiants validés (`^[A-Za-z_][A-Za-z0-9_]*$`) et entre guillemets |
| `…/EstablishmentClaims.cs`, `EstablishmentHeaderResolver.cs`, `EstablishmentServiceCollectionExtensions.cs` (nouveaux) | Constantes (en-tête, claims `establishments` et `patient_id`), lecture du claim (JSON `[{"id":"<uuid>","roles":[…]}]`, tolère un claim par objet), règles D10 partagées par les services et la Gateway, enregistrement (`AddEstablishmentContextInfrastructure`) |
| `Healthy.Shared.Web/Establishments/EstablishmentContextMiddleware.cs`, `EstablishmentContextExtensions.cs` | Middleware de service (réponses C11), `AddEstablishmentContext()`, `UseEstablishmentContext()` |
| `DevelopmentAuthenticationHandler.cs`, `AuthenticationServiceExtensions.cs` | `Authentication:Development:Establishments` (UUID séparés par des virgules) → claim `establishments` ; un UUID invalide fait échouer le démarrage |
| `ApiDefaultsExtensions.cs` | `AddEstablishmentContext()` dans `AddSharedApiDefaults`, `UseEstablishmentContext()` juste après `UseAuthentication` dans `UseSharedApiDefaults` |
| 7 `DependencyInjection.cs` d'infrastructure | `AddEstablishmentContextInfrastructure()` et `AddDbContext<…>((sp, options) => options.UseNpgsql(…).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()))` |

### Décisions et écarts

1. **`Program.cs` des 7 API non modifiés** : `UseSharedApiDefaults` enchaîne l'authentification et `MapControllers` ; un appel dans `Program.cs` viendrait après le mappage des routes, donc trop tard. `AddEstablishmentContext()` et `UseEstablishmentContext()` sont dans `ApiDefaultsExtensions` (une seule fois pour les 7 services), le résultat voulu (« après l'authentification ») est identique.
2. **Contexte en singleton** : le plan dit « implémentation par requête, `AsyncLocal` pour `Use` » ; une seule instance dont la valeur est portée par un `AsyncLocal` sert aussi bien les requêtes (le middleware appelle `Use`) que les consommateurs et tâches planifiées, et reste isolée par flux d'exécution (test de concurrence). Elle est enregistrée dans l'infrastructure (`TryAddSingleton`) pour que les tests d'injection des services qui ne passent pas par `AddSharedApiDefaults` la trouvent.
3. **Règles de l'en-tête dans `EstablishmentHeaderResolver`** (Infrastructure), partagées avec la Gateway (Task 7) plutôt que dupliquées. Côté service, un en-tête sur requête anonyme est **ignoré** (la Gateway le supprime) ; une valeur répétée (deux en-têtes) vaut `invalid_id`.
4. **Identité de développement** : seul le claim `establishments` est ajouté (rôles d'établissement vides, itération 11) ; `patient_id` configurable (sécurité § 5) n'est pas ajouté, hors plan.
5. **Filtre EF** : `HasQueryFilter` n'accepte qu'un filtre anonyme par entité (D11). Si une entité devient `IEstablishmentScoped` **et** porte un filtre de suppression logique, `ApplyEstablishmentQueryFilters` appelé en fin d'`OnModelCreating` remplacerait ce dernier. Aucun cas aujourd'hui ; **point ouvert pour l'itération 12** (combiner les deux prédicats ou utiliser les filtres nommés d'EF Core 10).
6. **Aucun service ne change de comportement** : aucune entité n'est `IEstablishmentScoped` ; seul change l'ouverture de connexion (une requête `set_config` par ouverture, chaîne vide), constaté sous WSL (voir Validations).
7. `DisableEstablishmentRls` (retour arrière d'une migration) n'est pas fourni : hors plan.

Tests : `Healthy.Shared.Web.Tests/Establishments/EstablishmentContextMiddlewareTests.cs` (11 cas), `Healthy.Shared.Infrastructure.Tests/Establishments/` : `EstablishmentContextTests` (7), `EstablishmentRlsConnectionInterceptorTests` (5, chemins synchrone et asynchrone sur une connexion factice), `EstablishmentRlsMigrationExtensionsTests` (12 cas, SQL : `NULLIF`, `WITH CHECK`, `FORCE`, identifiants invalides), `EstablishmentQueryFilterTests` (8, filtre lu sur une constante typée `DbContext`, deux contextes d'établissements différents dans le même processus avec le fournisseur InMemory, filtre non figé sur les valeurs du premier contexte), `EstablishmentClaimsTests` (15 cas).

## Avancement Task 6 : preuve d'isolation et règles d'architecture (D11, D12)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `Healthy.Shared.Infrastructure.IntegrationTests/Establishments/IsolationTestDbContext.cs` | Table `isolation_items` (`id`, `establishment_id`, `patient_id`, `label`), filtre global, migration de test `CreateIsolationItems` qui appelle `EnableEstablishmentRls` |
| `…/IsolationHarness.cs` | Schéma migré sous `healthy_migrator`, accès sous `healthy_app` (ou superutilisateur pour constater le filtre EF seul), `DbContext` créé à l'intérieur du `Use` |
| `…/EstablishmentIsolationTests.cs` (17 tests) | CT-09-003 (LINQ, `FromSqlRaw` sans filtre EF, SQL scalaire, chemin synchrone), CT-09-004 (portée patient seule, établissement et patient), CT-09-005 (sans contexte : zéro ligne ; même connexion physique avec `No Reset On Close=true` et `Maximum Pool Size=1`, vérifiée par `pg_backend_pid()` : le contexte A ne fuit pas vers la requête suivante ; alternance A, B, aucun), CT-09-011 (filtre EF seul sous superutilisateur, RLS seule sous `healthy_app`, 20 requêtes concurrentes), refus d'écriture (insertion d'une ligne de B sous A, sans contexte, déplacement d'une ligne vers B : `42501`), `UPDATE`/`DELETE` d'une ligne de B sous A : 0 ligne, D13 figé par un test (écriture au titre d'un patient acceptée dans tout établissement) |
| `…/DatabaseRoleTests.cs` (4 tests) | CT-09-002 : `rolsuper`, `rolbypassrls`, `rolcreatedb`, `rolcreaterole` faux ; `healthy_app` ne possède aucune table, toutes appartiennent à `healthy_migrator` ; `relrowsecurity` et `relforcerowsecurity`, politique `nullif` et `WITH CHECK` ; `CREATE TABLE` refusé |
| `Healthy.Shared.Testing/Architecture/EstablishmentRules.cs` | 9.E.1 : toute classe qui expose `EstablishmentId` implémente `IEstablishmentScoped` (liste d'exceptions explicite, vide) ; 9.E.2 (D12) : aucun appel à `IgnoreQueryFilters()` hors liste d'autorisation, par lecture des instructions IL avec Mono.Cecil ; les machines à états (`async`) et les lambdas sont rattachées à la méthode d'origine |
| `Directory.Packages.props`, `Healthy.Shared.Testing.csproj` | `Mono.Cecil` 0.11.3 (déjà tiré par `NetArchTest.Rules`, version identique) en référence directe |
| `Healthy.Shared.ArchitectureTests/Faulty/FaultyEstablishmentTypes.cs`, `EstablishmentRulesTests.cs` (9 tests) | Types fautifs (entité sans marqueur, `IgnoreQueryFilters` direct, dans une méthode `async`, dans une lambda) : la règle les détecte tous les trois avec leur méthode d'origine, respecte la liste d'autorisation par type et par méthode, et passe sur les assemblies de Shared |
| 7 `ArchitectureTests.cs` de services | Deux tests ajoutés (9.E.1 sur Domain et Infrastructure, 9.E.2 sur les quatre couches) ; le projet d'architecture de Shared les porte dans `EstablishmentRulesTests` (8 projets au total) |

### Écarts

1. **Liste d'autorisation de 9.E.2 non vide pour 4 services** (plan : « vide »). Cinq méthodes de dépôts appellent déjà `IgnoreQueryFilters()` pour contourner le filtre de **suppression logique** (index unique des numéros annuels et pré-contrôles d'unicité, REV-02-004) : `PatientRepository.GetNextPatientNumberInYearAsync`, `StaffRepository.GetNextEmployeeNumberInYearAsync`, `MedicalRecordRepository.ExistsRegistrationForPatientAsync`, `InvoiceRepository.GetByAppointmentIdAsync` et `GetNextInvoiceNumberInYearAsync`. Ce ne sont pas des filtres d'établissement (aucune entité n'en porte encore) ; sans cette liste, la règle serait rouge dès l'activation. Chaque liste est nommée `SoftDeleteAllowList`, commentée dans son test ; à réexaminer à l'itération 12, quand ces entités deviendront `IEstablishmentScoped` (le contournement devra alors conserver le filtre d'établissement). Appointment, Inventory, Notification : liste vide.
2. **Point ouvert du PA1 (tests d'intégration des services sous superutilisateur)** : non nécessaire à la Task 6 (la preuve d'isolation tourne sous `healthy_app` sur son propre contexte) ; **non modifié**. À traiter à l'itération 12 avec les premières tables métier, ou plus tôt si l'utilisateur le demande.
3. 9.E.1 s'applique aux assemblies **Domain** (Shared) et **Domain + Infrastructure** (services) : sur Application, les DTO et réponses porteront légitimement un `EstablishmentId`.

## Avancement Task 7 : établissement actif à la Gateway (D10)

| Fichier | Changement |
| --- | --- |
| `Healthy.Gateway/src/Healthy.Gateway/Middleware/EstablishmentHeaderMiddleware.cs` (nouveau) | Quatre cas de D10 : en-tête absent → transmis ; présent sur requête anonyme → **supprimé** ; authentifié et non UUID (ou répété) → `400 establishment.invalid_id` ; absent du claim `establishments` (ou claim absent) → `403 establishment.not_member` ; problem+json C11 (`code`, `category`, `type`, `correlationId`) ; `UseEstablishmentHeader()` |
| `Healthy.Gateway/src/Healthy.Gateway/Program.cs` | `UseEstablishmentHeader()` juste après `UseAuthentication` |
| `Healthy.Gateway/tests/Healthy.Gateway.Tests/EstablishmentHeaderMiddlewareTests.cs` (12 cas) | CT-09-006 : neuf cas unitaires du middleware (avec `DefaultHttpContext`) et trois tests de câblage par `WebApplicationFactory<Program>` en Development avec `Authentication:Development:Establishments` (400, 403, requête membre qui atteint le proxy) |

La valeur de l'en-tête d'un membre est transmise telle quelle (non normalisée).

Écart : aucun au plan. Les réponses sans corps de la Gateway (401, 502, 504) restent à la Task 8 (D14).

## Avancement Task 8 : erreurs sans corps, Gateway et Dashboard (D14)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `Healthy.Shared.Infrastructure/Middleware/StatusCodeProblems.cs` (nouveau) | `StatusCodeProblems.TryCreate(status, correlationId, gateway, out problem)` : 401 `auth.unauthenticated` (catégorie `Unauthenticated`), 403 `auth.forbidden` (catégorie `Forbidden`), 404 `common.route_not_found` (`NotFound`), 405 `common.method_not_allowed` (`InvalidOperation`) ; avec `gateway: true`, 502 `gateway.upstream_unavailable` et 504 `gateway.upstream_timeout` (`Internal`). Construit par `ProblemDetailsWriter.Create` (réutilisé) ; `UseProblemDetailsStatusCodePages(gateway)` enveloppe `UseStatusCodePages` |
| `Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs` | `app.UseProblemDetailsStatusCodePages()` dans `UseSharedApiDefaults`, juste après le gestionnaire d'exceptions (point de branchement commun des 7 services) |
| `Healthy.Gateway/src/Healthy.Gateway/Program.cs` | `app.UseProblemDetailsStatusCodePages(gateway: true)` après `UseCorrelationId` |
| `Healthy.Dashboard/src/app/core/http/http-error.util.ts` | `codeMessage` : clé `errors.<code>` (le code `auth.unauthenticated` donne `errors.auth.unauthenticated`) ; si la clé existe, le message principal en est la traduction et les messages de champ (`errors`) suivent ; sinon comportement de l'itération 08 (message par statut, `detail`, messages de champ) |
| `Healthy.Dashboard/public/i18n/en.json`, `fr.json` | Groupes `errors.common.*` (8 clés), `errors.auth.*` (2), `errors.establishment.*` (2) |

Tests : `Healthy.Shared.Web.Tests/ApiDefaults/StatusCodeProblemDetailsTests.cs` (hôte Kestrel réel : 401 par authority factice, 403 par rôle absent, 404, 405 avec en-tête `Allow`, corps déjà présent non réécrit, statuts non pris en charge) ; `Healthy.Gateway.Tests/StatusCodeProblemDetailsTests.cs` (401, 404, **502** amont injoignable, **504** amont qui dépasse `ActivityTimeout`, problem+json d'un service non réécrit) ; Vitest `http-error.util.spec.ts` (6 cas ajoutés : code connu, langue française, code et erreurs de champ, code inconnu, clé absente dans la langue active, code non textuel).

### Décisions et écarts

1. **Emplacement** : la logique est dans `Healthy.Shared.Infrastructure` (à côté de `ProblemDetailsWriter`) et non dans `ApiDefaultsExtensions` lui-même, pour être partagée par la Gateway, qui n'utilise pas `ApiDefaults`. `ApiDefaultsExtensions` reste le point de branchement des 7 services.
2. **Règle « jamais de réécriture d'un corps existant »** : elle est celle de `UseStatusCodePages` (le gestionnaire n'est appelé que si ni `Content-Type` ni `Content-Length` ne sont renseignés) ; le problem+json d'un service, les middlewares d'établissement et les pages d'état de santé (503 avec corps) ne sont jamais touchés. Constat : une action de contrôleur qui renverrait `NotFound()` sans corps serait traduite en `common.route_not_found` ; aucune action existante ne le fait (elles passent par `ToObjectResult`).
3. **Catégorie du 401** : D5 ne prévoyait aucune catégorie « non authentifié » ; l'implémentation initiale donnait `Forbidden` à `auth.unauthenticated`, ce qui annonçait « refusé » pour un 401 (relevé au point d'arrêt 3). **Décision du 03/12/2026, validée par l'utilisateur** : huitième catégorie `Unauthenticated` (HTTP 401), ajoutée en fin d'énumération après `Forbidden`, avec les fabriques `Error.Unauthenticated(message)` → `common.unauthenticated` et `Error.Unauthenticated(code, message)` ; `ErrorResultExtensions` la traduit en 401 (titre `Unauthorized`). Correctif commencé par les tests rouges (`StatusCodeProblemDetailsTests` de Shared.Web et de la Gateway : catégorie `Unauthenticated` attendue ; `ErrorTests` : fabriques ; `ErrorResultExtensionsTests` : `Unauthenticated` → 401 ; `IntegrationEventFailureTests` : `Unauthenticated` n'est pas un doublon).
4. **502 et 504 par le statut** : YARP pose lui-même 502 et 504 (corps vide) ; la Gateway les traduit à partir du statut. Un 502 ou 504 sans corps venant d'un service amont serait traduit de la même façon (aucun service n'en produit).
5. **Statuts non traités** (hors D14, laissés tels quels) : 400, 415, 429 (limitation de débit) et 503 du disjoncteur de la Gateway (`CircuitBreakerForwarderHandler`) restent sans corps. Point ouvert : un `503 gateway.upstream_unavailable` serait cohérent, non fait car non prévu par D14.
6. **Dashboard** : les codes `gateway.*` n'ont pas de clé (le plan limite les clés à `common`, `auth`, `establishment`) ; un 502 ou 504 retombe sur le message par statut (« erreur du serveur »). Quand la clé de code existe, le `detail` anglais de l'API n'était plus ajouté (il doublonnerait le message traduit). **Corrigé par la revue (REV-09-001)** : vrai pour `auth.*`, `common.route_not_found` et les codes spécifiques, faux pour les codes génériques des fabriques (`common.validation`, `conflict`, `duplicate`, `invalid_operation`, `forbidden`, `unauthenticated`) dont le message utile est dans `detail` : celui-ci est désormais ajouté après le message traduit.

## Avancement Task 9 : enveloppe d'événements v2 (D6, D7)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `docs/events/catalogue-evenements.md` (**en premier**, Step 1) | § 3 : enveloppe v2 réelle (§ 3.2 : cinq champs, règles d'écriture et de compatibilité) ; § 4 : classification de l'événement par famille (`DataClassification`, distincte des classes par champ) ; § 6.1 marqué réalisé |
| `Healthy.Shared.IntegrationEvents/DataClassification.cs`, `EventClassificationAttribute.cs` (nouveaux) | Énumération `Public`, `Internal`, `Personal`, `Health`, sérialisée en minuscules (`JsonStringEnumConverter<T>` et `JsonStringEnumMemberName`) ; attribut obligatoire |
| `IntegrationEvent.cs` | `EventVersion` (1), `Producer` (chaîne vide), `CorrelationId`, `EstablishmentId` (nullables), `DataClassification` (`Internal` par défaut) ; méthode `WithEnvelope` |
| 16 types d'événements | `[EventClassification]` : `patient.*`, `appointment.*`, `billing.*` → `Personal` ; `medicalrecords.*` → `Health` ; `staff.*`, `inventory.*` → `Internal` (D6) |
| `Healthy.Shared.Application/Common/IOutboxWriter.cs` | Seule méthode : `EnqueueAsync<TEvent>(routingKey, integrationEvent, ct) where TEvent : IntegrationEvent` |
| `Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxWriter.cs` | Complète `Producer` (`Messaging:Producer`, à défaut assembly d'entrée sans `Healthy.` ni `.Api`, `Unknown` si absent), `CorrelationId` (`ICorrelationIdAccessor`), `EstablishmentId` (`IEstablishmentContext`) quand ils sont absents, et **toujours** `DataClassification` (attribut) ; sérialise avec `IntegrationEventJson.Options` ; la variante à chaîne devient `internal` (`InternalsVisibleTo` existant pour `Healthy.Shared.Infrastructure.Tests` et `…IntegrationTests`) |
| 16 gestionnaires producteurs (6 services) | `await outboxWriter.EnqueueAsync("<clé>", integrationEvent, cancellationToken);` (plus de sérialisation locale) |
| 6 `DependencyInjection.cs` d'infrastructure | `services.AddCorrelationId()` (l'accesseur doit se résoudre hors du pipeline de l'API) |
| `Healthy.Shared.Testing/Architecture/MessagingRules.cs` | Règle **9.M.1** `IntegrationEventsAreClassified(assemblies, requireAtLeastOneEvent)` |
| `EstablishmentRules.cs` (9.E.1) | Exclut les `IntegrationEvent` (voir décision 6) |
| 7 `ArchitectureTests.cs` de services, `SharedArchitectureTests.cs` | Appel de 9.M.1 (services : Domain, Application, Infrastructure, Api, sans exiger d'événement ; Shared : exige les 16) |

Tests ajoutés : `EfCoreOutboxWriterTests` (enveloppe complète, `EstablishmentId` du contexte, conservé s'il est renseigné, `Producer` conservé, configuré, par défaut, nom d'assembly, absence d'attribut → exception, variante à chaîne), `IntegrationEventEnvelopeCompatibilityTests` (lecture d'un ancien message pour **chaque** type d'événement, ancien message `PatientCreated`, message v2 avec champ inconnu, classification en minuscules), `EventClassificationRulesTests` (type sans attribut détecté, non-vacuité, 16 événements, classement par famille de D6, avec `Faulty/FaultyEventTypes.cs`), `EventEnvelopeV2Tests` (intégration, CT-09-008).

### Décisions et écarts

1. **`IntegrationEvent.WithEnvelope`** (non nommée par le plan) : C# n'autorise pas `with` sur un paramètre de type générique ; la méthode, qui fait `this with { … }` sur la base, produit une copie du type d'exécution et laisse l'écrivain d'outbox compléter l'enveloppe sans réflexion sur des setters `init`.
2. **`DataClassification` en minuscules** : le catalogue § 6.1 fixe `public|internal|personal|health` ; l'énumération porte `JsonStringEnumMemberName` plutôt que de modifier `IntegrationEventJson.Options`. Valeur par défaut `Internal` pour un message ancien (aucune valeur « inconnue » n'est prévue) ; `Producer` vaut la chaîne vide dans ce cas.
3. **Absence d'attribut à l'exécution** : `EnqueueAsync` lève `InvalidOperationException` (la règle 9.M.1 l'empêche en CI) au lieu d'écrire un événement non classifié.
4. **Complétion « si absent »** : `Producer`, `CorrelationId`, `EstablishmentId` sont conservés s'ils sont déjà renseignés par l'appelant ; `DataClassification` est toujours celle de l'attribut. Les gestionnaires existants ne renseignent aucun de ces champs.
5. **Nouveaux paramètres du constructeur d'`EfCoreOutboxWriter`** (`ICorrelationIdAccessor`, `IEstablishmentContext`) : `AddCorrelationId()` ajouté aux 6 `DependencyInjection.cs` d'infrastructure ; l'enregistrement dans l'API (`AddSharedApiDefaults`) reste (même implémentation, enregistrement répété sans effet).
6. **Règle 9.E.1 adaptée** : les événements d'intégration portent désormais un `EstablishmentId` d'enveloppe ; la règle (toute classe qui expose `EstablishmentId` implémente `IEstablishmentScoped`) les exclut, un événement étant un message et non une entité. Sans cela, les types fautifs de `Healthy.Shared.ArchitectureTests` (événements) auraient faussé les tests de 9.E.1.
7. **Règle 9.M.1 dans les services** : les types d'événements vivent tous dans `Healthy.Shared.IntegrationEvents` (contrôlé, avec exigence de 16 types, par les tests d'architecture de Shared) ; les projets de services passent leurs quatre assemblies sans exiger d'événement, pour détecter un événement défini localement sans attribut.
8. **Inventory (gelé, H3)** : seul l'attribut est ajouté aux deux événements, comme D6 le prévoit.
9. **Aucune migration** : le payload de l'outbox est un texte JSON ; aucune table ne change. Les messages déjà en outbox ou en file restent lisibles (valeurs par défaut).
10. **CT-09-008, « un doublon reçu reste traité comme un succès »** : couvert (a) par les tests existants des gestionnaires consommateurs (`Duplicate` traité comme un succès, par catégorie, Task 4) et (b) par le nouveau test d'intégration `EventEnvelopeV2Tests` (même `MessageId` reçu deux fois : un seul traitement, acquittement, rien en DLQ).

### Tests existants adaptés (aucun supprimé ni affaibli)

| Adaptation | Fichiers | Justification |
| --- | --- | --- |
| `CapturedEnqueue()` lit l'événement typé transmis à `EnqueueAsync<TEvent>`, en reconstitue le nom de type et le JSON (`IntegrationEventJson.Options`) ; toutes les assertions en aval (routing key, nom de type, champs du catalogue, valeurs) sont inchangées | 6 fichiers `*DomainEventHandlersTests` (Patient, Staff, Billing, Inventory, MedicalRecords, Appointment) | La méthode ne reçoit plus de chaîne JSON : le test sérialise lui-même l'événement avec les mêmes options |
| `SetupEnqueue()` ne configure plus rien | idem | Moq (mock lâche) renvoie une tâche terminée pour la méthode générique non configurée ; configurer un générique contraint avec `It.IsAnyType` n'est pas possible |
| `AssertCatalogueFieldsPresent` compte les champs de base : 2 (`eventId`, `occurredOn`) devient 7 (+ les cinq champs de l'enveloppe v2) ; la vérification « aucun champ hors catalogue » est conservée | `AppointmentDomainEventHandlersTests` | Le catalogue § 3.2 inclut maintenant ces champs dans tout événement |
| Enregistrement de `AddCorrelationId()` et `AddEstablishmentContextInfrastructure()` dans le conteneur du test | `ProducerExchangeConfigurationTests` (Patient, Appointment) | Dépendances nouvelles de `EfCoreOutboxWriter` ; le test résout toujours le gestionnaire et l'écrivain par le conteneur |
| `OutboxWriterTestSupport.CreateWriter` remplace `new EfCoreOutboxWriter(context, configuration)` | `OutboxTransactionTests`, `SmokeTests` (intégration) | Nouveau constructeur ; ces tests utilisent la variante à chaîne `internal` |

## Validations du point d'arrêt 3 (tâches 8 et 9)

Sans Docker (Windows) : `dotnet test --filter "Category!=Integration"` vert sur Shared (Domain 59, Application 60, Architecture 65, Web 57, Infrastructure 229), Gateway (36) et les sept services (Patient 144, Staff 131, Billing 163, Inventory 110, MedicalRecords 110, Appointment 250, Notification 68 ; tests d'architecture des services : 10 chacun) ; `dotnet format --verify-no-changes` propre sur les neuf solutions ; Dashboard : `npx ng test --watch=false --coverage` 277 tests verts (30 fichiers), couverture lignes 87,8 % (seuil 86), branches 79,3 % (seuil 73), `npx ng lint` propre.

Avec Docker (WSL, copie `~/hs-it`, SDK abaissé dans la copie seulement, conteneurs `healthy-*` de l'utilisateur renommés `-user-bak` puis rétablis sous leur nom d'origine, toujours arrêtés comme au départ, volume `healthy_healthy_postgres_data` intact, pile `down -v`) :

| Passe | Résultat |
| --- | --- |
| Intégration Shared | 62/62 (dont `EventEnvelopeV2Tests`) |
| Intégration Patient / Staff / Billing / Inventory / MedicalRecords / Appointment / Notification | 26 / 30 / 50 / 24 / 27 / 34 / 33, tous verts |
| Pile complète, `/health` Gateway | 200 (7 backends et Redis sains) |
| `GET` anonyme par la Gateway | 401 `application/problem+json`, `auth.unauthenticated`, `correlationId` |
| Route inexistante (authentifié) | 404 problem+json `common.route_not_found` |
| `POST` patient valide | 201 ; ligne d'outbox `patient.created` publiée portant `eventVersion` 1, `producer` `Patient`, `correlationId`, `establishmentId` null, `dataClassification` `personal` ; dossier `Registration` créé par MedicalRecords (1 ligne) |
| `patient-api` arrêté puis `GET` patients | 502 problem+json `gateway.upstream_unavailable` |

Non vérifié sur la pile : 504 (couvert par `StatusCodeProblemDetailsTests` de la Gateway) et 403/405 par la Gateway (couverts par les tests unitaires des services et de Shared).

## Validations du point d'arrêt 2 (tâches 4 à 7)

Sans Docker (Windows) : `dotnet build` et `dotnet test --filter "Category!=Integration"` verts sur Shared (Domain 58, Architecture 54, Application 59, Web 44, Infrastructure 194), Gateway et les sept services ; tests d'architecture verts sur les huit projets ; `dotnet format --verify-no-changes` propre sur toutes les solutions touchées.

Avec Docker (WSL, copie du dépôt, conteneurs de l'utilisateur renommés puis restaurés, volumes intacts, pile `down -v`) :

| Passe | Résultat |
| --- | --- |
| Intégration Shared | 61/61 (dont 21 nouveaux tests d'isolation et de rôles) après correction ci-dessous |
| Intégration Patient / Staff / Billing / Inventory / MedicalRecords / Appointment / Notification | 26 / 30 / 50 / 24 / 27 / 34 / 33, tous verts |
| Pile complète, `/health` Gateway | 200 |
| `GET` patient inconnu via la Gateway | 404 `application/problem+json`, `code` `patient.not_found`, `category` `NotFound`, `correlationId` |
| `POST` patient vide | 400 `common.validation` |
| `X-Establishment-Id: nope` | 400 `establishment.invalid_id` |
| `X-Establishment-Id` non membre | 403 `establishment.not_member` |
| Anonyme avec `X-Establishment-Id` | 401 |
| `GET` liste et `POST` patient valide (services sous `healthy_app` avec l'intercepteur) | 200 et 201 |

Incident de validation : une première passe a montré 26 échecs d'anciens tests de Shared (`53300 too many clients already`). Cause : les nouveaux tests d'isolation laissaient un pool Npgsql ouvert par base créée et saturaient les 100 connexions du conteneur partagé. Correctif : `IsolationHarness` désactive la mise en commun (`Pooling=false`), sauf pour les deux tests de pool qui la demandent explicitement (taille 1). Aucun test ancien n'a été modifié.

Non vérifié : la requête de contrôle des connexions par rôle de la passe WSL visait une base inexistante (`healthy_patient`) ; la preuve d'usage de `healthy_app` repose sur les tests d'intégration des services et le `GET`/`POST` ci-dessus.

## Avancement Task 10 : idempotence des écritures (D8)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `Healthy.Shared.Infrastructure/Caching/IIdempotencyStore.cs` (nouveau) | `TryReserveAsync(key, fingerprint, reservationTtl)` → `IdempotencyReservation` (`Reserved` avec jeton de propriété, `InProgress`, `Completed` avec la réponse, `FingerprintMismatch`) ; `CompleteAsync(key, token, response, retention)` ; `ReleaseAsync(key, token)` ; `IdempotentResponse` (statut, en-têtes, corps) |
| `…/Caching/RedisIdempotencyStore.cs` (nouveau) | Réservation par `SET key value NX PX ttl` ; valeur JSON courte (`s` état, `f` empreinte, `t` jeton, `r` réponse) ; fin et libération par scripts Lua (comparaison du jeton et de l'état `r` côté serveur : un propriétaire périmé n'écrase pas la réservation du suivant) ; nouvelle tentative si la clé expire entre le `SET` refusé et la lecture |
| `Healthy.Shared.Web/Idempotency/IdempotentAttribute.cs`, `IdempotencyFilter.cs`, `IdempotencyOptions.cs`, `InMemoryIdempotencyStore.cs`, `IdempotencyServiceCollectionExtensions.cs` (nouveaux) | Attribut (`IFilterFactory`, résolu par l'injection), filtre de ressource `IAsyncResourceFilter` (tamponne le corps de la réponse pour le conserver et le rejouer), options `Idempotency:ReservationTtlSeconds` (60) et `ResponseRetentionHours` (24), magasin mémoire verrouillé (`TimeProvider` pour l'expiration), `AddIdempotency(configuration)` (Redis si `Redis:ConnectionString`, sinon mémoire) |
| `ApiDefaultsExtensions.cs` | `services.AddIdempotency(configuration)` dans `AddSharedApiDefaults` |
| `Healthy.Shared.Testing/Containers/RedisFixture.cs` (nouveau) | Conteneur Redis (image du compose, épinglée par digest), conteneur générique de Testcontainers (aucun package ajouté) ; ajouté à `IntegrationCollection` |

Clé : `idem:<sub>:<établissement ou none>:<méthode>:<chemin><chaîne de requête>:<clé>` (sub = claim `sub`, à défaut `NameIdentifier`, à défaut `anonymous` ; établissement = `IEstablishmentContext.EstablishmentId`, `none` sans contexte ; ajouts de la revue, REV-09-005). Empreinte : SHA-256 du corps. Réponses conservées : 2xx et 4xx (statut, `Content-Type`, `Location`, corps) ; 5xx et exception non gérée libèrent la réservation. Un rejeu ajoute `Idempotency-Replayed: true`. Erreurs : `400 idempotency.key_required`, `400 idempotency.key_invalid` (non UUID ou en-tête répété), `409 idempotency.in_progress`, `422 idempotency.key_reused`, en problem+json C11 (`correlationId` ajouté par `ProblemDetailsEnrichmentFilter`).

Tests : `Healthy.Shared.Web.Tests/Idempotency/IdempotencyFilterTests.cs` (16 cas sur un hôte Kestrel réel avec une action annotée : rejeu identique, corps différent, concurrence de deux requêtes puis de dix requêtes sur la même clé — une exécution, neuf 409 —, clé absente, deux clés non UUID, isolation entre utilisateurs, expiration de la réservation et de la réponse conservée, 5xx et exception libèrent la clé, 4xx rejoué, action non annotée, `correlationId`, options lues de la configuration) ; `Healthy.Shared.Infrastructure.IntegrationTests/Idempotency/RedisIdempotencyStoreTests.cs` (8 cas sur un vrai Redis : 50 réservations simultanées = une seule `Reserved`, rejeu, empreinte différente, libération, mauvais jeton, expiration `PX`, fin par un propriétaire périmé, et le scénario du filtre — une exécution, l'autre 409, puis rejeu — branché sur Redis). Les tests ont été écrits avec le code dans la même passe (le rouge initial est l'absence de compilation : types inexistants).

### Décisions et écarts

1. **`IIdempotencyStore` dans `Healthy.Shared.Infrastructure.Caching`** (le plan le place dans `Healthy.Shared.Web/Idempotency/`) : `RedisIdempotencyStore` est dans Infrastructure comme le demande le plan, et Web dépend d'Infrastructure, pas l'inverse ; l'interface doit donc être dans Infrastructure. L'implémentation mémoire reste dans Web.
2. **Signature du magasin** : `CompleteAsync` et `ReleaseAsync` prennent le **jeton de propriété** renvoyé par la réservation (le plan ne détaille pas l'interface). Sans lui, une requête dont la réservation a expiré pourrait terminer ou libérer la clé d'une requête suivante.
3. **`422 idempotency.key_reused` : catégorie `InvalidOperation`** (décision de l'utilisateur du 03/12/2026, aucune nouvelle catégorie). Le statut 422 est fixé par D8 et écrit par le filtre (`ErrorResultExtensions` ne l'utilise pas, les statuts par catégorie restent inchangés) ; la catégorie décrit la nature de l'erreur. `key_required` et `key_invalid` : `Validation` (400) ; `in_progress` : `Conflict` (409).
4. **Corps différent pendant qu'une requête est en cours** : `422 key_reused` (l'empreinte est comparée avant l'état).
5. **Mémoire en production** : sans `Redis:ConnectionString`, le magasin mémoire est utilisé ; sûr pour une instance, insuffisant avec plusieurs réplicas (documenté dans le README et le runbook). Aucun garde-fou de démarrage n'est ajouté (hors plan).
6. **Pas d'annotation des actions existantes** (conforme au plan). `AddIdempotency` est appelé par `AddSharedApiDefaults` : les 7 API disposent du filtre dès qu'une action est annotée.
7. **Réponse rejouée : en-têtes conservés** limités à `Content-Type` et `Location` (en-têtes utiles).
8. **Intégration** : `IntegrationCollection` démarre désormais aussi Redis pour toutes les classes de la collection (un conteneur de plus) ; `Healthy.Shared.Infrastructure.IntegrationTests` référence `Healthy.Shared.Web`.

## Avancement Task 11 : couverture du contrat OpenAPI (D9)

### Livré par fichier

| Fichier | Changement |
| --- | --- |
| `Directory.Packages.props`, `Healthy.Shared.Testing.csproj` | `YamlDotNet` 18.1.0 : licence MIT (nuspec), dernière version stable au 03/12/2026, `dotnet list package --vulnerable` propre |
| `Healthy.Shared.Testing/Contracts/OpenApiContractCoverage.cs` (nouveau) | `FindOpenApiPath`, `Normalize`, `ContractRoutes(path, service)` (opérations dont `x-service` = service), `ExposedRoutes` (points de terminaison de type route, une ligne par méthode ; sans méthode, `ANY` : health checks), `ReadLegacyEndpoints`, `Verify` puis `ContractCoverageResult.ThrowIfFailed` |
| 7 × `Healthy.<Service>.Api.Tests/Contract/ContractCoverageTests.cs`, `legacy-endpoints.txt`, csproj (copie dans la sortie) | Conteneur construit comme `Program` (comme `FromServicesResolutionTests`, hôte jamais démarré, aucun Docker), `UseSharedApiDefaults`, contrôleurs de l'API ajoutés par `AddApplicationPart(typeof(Program).Assembly)` (le point d'entrée des tests n'est pas l'API). Deux tests par service : couverture complète et liste à jour ; route factice `GET /api/v1/__contract-probe` hors contrat et liste : échec attendu (CT-09-010) |
| `Healthy.Gateway.Tests/Contract/ContractCoverageTests.cs`, `legacy-endpoints.txt` | Hôte `WebApplicationFactory<Program>` ; routes du proxy YARP ignorées (métadonnée `RouteModel`) ; route factice ajoutée par un `IStartupFilter` |
| `Healthy.Shared.Web.Tests/Contracts/OpenApiContractCoverageTests.cs` (15 cas) | Normalisation, filtre `x-service`, lecture du vrai contrat, règles de `Verify` (route non couverte, ligne périmée, liste non triée, doublons, vérification vide) |

Normalisation : gabarit en minuscules, `{x}` et `{x:contrainte}` → `{}`, segment de version supprimé (`/api/v1/…` du contrat, `/api/v{version:apiVersion}/…` et `/api/…` des contrôleurs désignent la même route : une ligne par route, non par préfixe). **Précisé par la revue (REV-09-004)** : seules ces trois formes sont confondues ; une version littérale autre (`/api/v2/…`) garde son numéro et doit figurer telle quelle au contrat.

Tailles des listes figées : Patient 6, Staff 8, Appointment 9, Billing 7, Inventory 9, MedicalRecords 8, Notification 4, Gateway 4. Chacune comprend les routes de santé (`ANY /health`, `/health/live`, `/health/ready`).

### Décisions et écarts

1. **Gateway : projet `Healthy.Gateway.Tests`** (il n'existe pas de `*.Api.Tests` pour la Gateway) ; sa liste figée compte **quatre** routes propres : `ANY /health`, `/health/live`, `/health/ready` et `GET /swagger/docs/{}.json` (le plan ne cite que `/health`, mais la route des documents OpenAPI est aussi une route propre de la Gateway ; sans elle le test serait rouge). Aucune opération du contrat n'a `x-service: Gateway`. `Healthy.Gateway.Tests` référence maintenant `Healthy.Shared.Testing`.
2. **Routes de santé** : exposées sans restriction de méthode, elles portent la méthode `ANY` dans les listes ; le plan ne les mentionne pas pour les services mais elles sont exposées.
3. **Routes déjà couvertes par le contrat** : une route héritée dont la méthode et le gabarit figurent aussi au contrat (par exemple Billing `GET /api/invoices`, `GET /api/v1/invoices` au contrat) n'est **pas** dans la liste figée : la règle est « contrat ou liste ». Le contrat de cadrage décrit leur forme future ; l'écart de comportement éventuel est traité aux itérations qui remanient ces routes.
4. **Services sans opération au contrat** (Inventory, MedicalRecords) : liste figée complète ; les `x-service` `Directory`, `Compliance` et `Payment` désignent des services à venir et ne s'appliquent à aucun test actuel.
5. **Règles de `legacy-endpoints.txt`** (au-delà du plan) : lignes triées en ordre ordinal et sans doublon, vérifiées par `Verify` ; commentaires `#` et lignes vides tolérés à la lecture.
6. **Hôte de test non démarré** : les tests de routes doivent rester alignés sur `Program.cs` de chaque service (même contrainte que `FromServicesResolutionTests`). **Levé par la revue (REV-09-002)** : les 7 tests utilisent désormais l'hôte réel (`WebApplicationFactory<Program>`).

## Avancement Task 12 : documentation, campagne de recette et clôture

### Step 1 : documentation alignée sur le réalisé

| Fichier | Changement |
| --- | --- |
| `CLAUDE.md` | Commande de migration sous `healthy_migrator` (`--connection`), convention d'écriture `[Idempotent]` et Redis, convention de couverture du contrat (`ContractCoverageTests`, `legacy-endpoints.txt`) |
| `README.md` | Configuration : établissement actif (`X-Establishment-Id`, claim, `Authentication:Development:Establishments`), format d'erreurs C11, idempotence (`Idempotency-Key`, codes, options, Redis ou mémoire) ; section Tests : couverture du contrat. Les sections de base de données avaient été mises à jour à la Task 3 |
| `docs/SECURITE.md` § 5 | Établissement actif, claim `establishments`, règles de la Gateway (D10), identité de développement étendue, erreurs à code stable |
| `docs/RUNBOOKS.md` | Nouvelle section « Idempotence des écritures et couverture du contrat » (réglages, lecture et suppression d'une clé Redis, symptômes, résolution d'un `ContractCoverageTests` rouge) ; les migrations sous `healthy_migrator` et la conversion des bases existantes datent de la Task 3 |
| `docs/cadrage/HEALTHY-Architecture-Technique.md` § 2 | Deux écarts de nom précisés : `EstablishmentRlsConnectionInterceptor` (`set_config`, et non `SET`) ; `IdempotencyFilter` avec `[Idempotent]` et `IIdempotencyStore`. § 3 (`NULLIF`, `WITH CHECK`) était déjà corrigé avant la Task 5 |
| `docs/events/catalogue-evenements.md` | Inchangé à cette tâche (§ 3 et § 6.1 faits à la Task 9) |
| `docs/realisation/recette/iteration-09.md` | Statuts des cas, synthèse de campagne |
| `planning/README.md`, `docs/realisation/README.md` | Statut de l'itération 09 |

### Step 2 : campagne

Jouée le 03/12/2026 sous WSL (voir la synthèse de [recette/iteration-09.md](../recette/iteration-09.md)). CT-09-001 : joué de bout en bout sur volume neuf. CT-09-007 : volet HTTP joué par `curl` sur la pile ; **volet Dashboard non joué** (pas de navigateur). Cas automatisés : constatés en local ; leur constat en CI est celui de la PR.

Conteneurs de l'utilisateur : `healthy-postgres`, `healthy-rabbitmq` et `healthy-keycloak` (arrêtés) renommés en `-user-bak` pendant la passe puis rétablis sous leur nom d'origine, toujours arrêtés (`Exited (255)` comme au départ) ; volume `healthy_healthy_postgres_data` intact ; `redis-extranet` (autre projet de l'utilisateur, port 6379) laissé en marche, la pile utilise `REDIS_PORT=6390` ; pile `down -v` depuis `~/hs-it` seulement.

### Step 3 : état constaté

**Validations de la Task 10 à 12 (03/12/2026).**

| Passe | Résultat |
| --- | --- |
| Sans Docker (Windows), `Category!=Integration` | Shared : Domain 60, Application 61, Architecture 65, Web 88, Infrastructure 229 ; Gateway 38 ; Patient 8+64+39+10+25 (Domain, Application, Infrastructure, Architecture, Api) ; Staff 17+47+27+10+32 ; Billing 19+96+20+10+20 ; Inventory 7+46+25+10+24 ; MedicalRecords 4+57+21+10+20 ; Appointment 68+114+33+10+27 ; Notification 4+44+7+10+5. Tous verts |
| `dotnet format --verify-no-changes` | Propre sur les neuf solutions (un tri d'imports de `Staff` corrigé en cours de tâche) |
| Intégration sous WSL | Shared 70 (dont 8 Redis) ; Patient 26, Staff 30, Billing 50, Inventory 24, MedicalRecords 27, Appointment 34, Notification 33 : tous verts |
| Pile complète | `/health` 200 ; `Healthy.E2E` 23 verts ; constats HTTP de CT-09-001 et CT-09-007 |
| Dashboard | Non touché à ces tâches : dernier résultat de la passe du point d'arrêt 3 (277 tests, couverture lignes 87,8 % pour un seuil de 86, lint propre) |

Couverture : les projets de tests ajoutés (idempotence, couverture du contrat) augmentent les lignes couvertes de Shared ; le cliquet `.github/coverage-thresholds.json` n'a pas été modifié et le job `backend` de la CI le constate.

**Écarts consignés par tâche** : Task 10 (décisions 1 à 8), Task 11 (décisions 1 à 6).

### Limites restantes

1. **D13** : `WITH CHECK` identique à `USING` ; au niveau base, une écriture au titre d'un patient (`app.patient_id`) est acceptée dans tout établissement ; contrôle applicatif par `IAccessGuard` (itération 11), réexamen à l'itération 12 (première table métier). Figé par un test d'intégration.
2. **Tests d'intégration des services sous superutilisateur** (point 7 de la Task 3, repris à la Task 6) : non modifiés ; à traiter à l'itération 12 avec les premières tables métier, ou plus tôt à la demande.
3. **Liste d'autorisation de la règle 9.E.2** non vide pour Patient, Staff, MedicalRecords et Billing (cinq méthodes de suppression logique) : à réexaminer à l'itération 12 (le contournement devra conserver le filtre d'établissement).
4. **Filtre EF et suppression logique** : `HasQueryFilter` n'accepte qu'un filtre par entité ; une entité à la fois `IEstablishmentScoped` et à suppression logique devra combiner les prédicats (ou les filtres nommés d'EF Core 10) : itération 12.
5. **Statuts sans corps non couverts par D14** : 400 de liaison hors contrôleurs, 415, 429 (limitation de débit) et 503 du disjoncteur de la Gateway restent sans corps problem+json ; un `503 gateway.upstream_unavailable` serait cohérent.
6. **Dashboard** : les codes `gateway.*` n'ont pas de clé de traduction (502 et 504 retombent sur le message par statut) ; le volet visuel de CT-09-007 reste à jouer.
7. **Idempotence** : magasin mémoire sans Redis (instance unique) ; aucune action existante annotée `[Idempotent]` (elles le seront avec les créations du MVP) ; l'identité de l'utilisateur dans la clé suppose le claim `sub` ou `NameIdentifier`.
8. **Contrat** : les routes héritées sont figées dans les `legacy-endpoints.txt` (55 lignes au total, santé comprise) ; la vérification des politiques (`x-policy`) arrive à l'itération 11 ; les routes déjà couvertes par le contrat (par exemple Billing `GET /api/invoices`) n'ont pas été comparées sur leur forme.
9. **PostgreSQL** : tests en version 16, compose en 19 (REV-08-009, RLS identique) ; observation `libgssapi_krb5.so.2` dans le journal des migrations (sans effet).
10. **CI de la PR** (Step 4) : non vérifiable par l'implémenteur ; case du plan laissée ouverte.

### Décision de sortie (proposée, à valider par l'utilisateur)

Critères 1 à 7 remplis et constatés en local ; critère 8 (aucun test supprimé ou affaibli, cliquet de couverture, CI verte) : aucun test supprimé ni affaibli (adaptations justifiées aux Tasks 4, 8 et 9), CI à constater. **Proposition** : clore l'itération 09 quand (1) le volet Dashboard de CT-09-007 est joué dans un navigateur, (2) la CI de la PR est verte (`backend`, `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`), (3) la revue de fin d'itération est traitée. L'itération 10 peut alors démarrer ; l'itération 11 s'appuie sur le contexte d'établissement, le claim `establishments` et le format d'erreurs.

**Décision de l'utilisateur du 04/12/2026** : recette jouée et **acceptée pour l'ensemble des cas** (CT-09-001 à CT-09-011, volet Dashboard de CT-09-007 compris ; voir la séance du 04/12/2026 du cahier de recette). Conditions (1) et (3) levées ; reste la condition (2), CI de la PR verte, avant la clôture.

**Clôture (04/12/2026)** : CI de la PR verte, constatée par l'utilisateur (`backend`, `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`), après les correctifs des faux positifs `gitleaks` et `semgrep` (commit `c20ac68`). Les trois conditions sont levées : **itération 09 close**. Step 4 de la Task 12 coché.

## Validations du point d'arrêt 4 (tâches 10 à 12)

Voir le tableau du Step 3. Aucune validation de la Task 12 n'a modifié `global.json` du dépôt (la version du SDK de WSL, 10.0.403, est celle du fichier ; aucune adaptation dans la copie `~/hs-it`).

## Corrections de la revue de fin d'itération

Revue : `docs/realisation/revues/iteration-09-fin-revue-1.md` (REV-09-001 à REV-09-009 : 2 Majeur, 6 Mineur, 1 Remarque). Chaque correctif de code a commencé par un test rouge, constaté avant le correctif. Aucun test supprimé. Deux tests de `GlobalExceptionMiddlewareTests` ont leur assertion inversée sur décision de l'utilisateur (REV-09-007), et les appels à `OpenApiContractCoverage.Verify` des tests existants reçoivent le nouveau paramètre `legacyCeiling` (REV-09-003), sans que leur intention change.

| Constat | Statut | Ce qui a été fait |
| --- | --- | --- |
| REV-09-001 | Fait | `httpErrorDetail` ajoute le `detail` après le message traduit pour les six codes génériques (`common.validation`, `conflict`, `duplicate`, `invalid_operation`, `forbidden`, `unauthenticated`), sauf `detail` vide ; comportement inchangé pour les codes spécifiques, `auth.*`, `common.route_not_found`, `common.method_not_allowed`, `common.internal`. Vitest : `Given_GenericCodeWithBusinessDetail_When_Formatted_Then_DetailFollowsTranslatedMessage` (400 `common.validation` et 409 `common.conflict`, rouge avant), `Given_GenericCodeWithEmptyDetailAndFieldErrors_…`, `Given_SpecificCodeWithDetail_…`. Correction de la décision 6 de la Task 8 consignée dans cette Task. |
| REV-09-002 | Fait | Nouveau `Healthy.Shared.Testing/Contracts/ContractCoverageHost<TProgram>` (`WebApplicationFactory<Program>`, environnement Development, chaînes factices, tous les `IHostedService` retirés dans `ConfigureTestServices`, route factice par `IStartupFilter`) ; les 7 `ContractCoverageTests` l'utilisent (l'hôte n'est plus reconstruit à la main : le test de Staff devait recopier `AddStaffJsonOptions`, preuve de la dérive possible). Routes lues par `Services.GetRequiredService<EndpointDataSource>()` (comme la Gateway). **Contrôle par mutation** : `app.MapGet("/api/v1/__probe", …)` ajouté à `Healthy.Patient.Api/Program.cs` : l'ancien test restait **vert** (défaut démontré), le nouveau est **rouge** (`Exposed route 'GET /api/__probe' is neither in docs/api-reference/openapi.yaml …`) ; mutation retirée. Le test `Given_RouteAddedToTheRealHostOutsideContractAndLegacyList_…` ajoute une route à l'hôte réel et vérifie qu'elle est vue. |
| REV-09-003 | Fait | **Mécanisme retenu : un plafond constant par service**, `LegacyEndpointCeiling` dans chaque `ContractCoverageTests`, passé à `OpenApiContractCoverage.Verify(…, legacyCeiling)` (paramètre obligatoire : aucun service ne peut l'oublier). Plafonds égaux aux tailles actuelles : Patient 6, Staff 8, Appointment 9, Billing 7, Inventory 9, MedicalRecords 8, Notification 4, Gateway 4. Raison du choix : comparer à la liste du commit de base exigerait git dans l'exécution des tests (clone superficiel en CI) ; le plafond se vérifie partout. Limite assumée : la constante reste modifiable ; l'ajout d'une ligne seule ne passe plus, un relèvement du plafond se voit dans le diff d'un fichier `.cs` (commentaire « ne jamais le relever »). Test rouge : `Given_LegacyListLongerThanCeiling_When_Verified_Then_Fails`. Essai consigné : une ligne valide (`GET /api/patients`) ajoutée à `Healthy.Patient.Api.Tests/Contract/legacy-endpoints.txt` fait échouer le test (`legacy-endpoints.txt has 7 lines, above its ceiling of 6`) ; ligne retirée. Règle décrite dans `docs/RUNBOOKS.md`. |
| REV-09-004 | Fait | `VersionSegmentRegex` ne confond plus que `/api/…`, `/api/v{…}/…` et `/api/v1/…` ; `/api/v2/…` garde son numéro. Tests rouges : `Given_LiteralV2Route_When_ContractOnlyHasV1_Then_NotCovered` et le cas de normalisation `/api/v2/Patients/{id}` ; ajoutés verts : `Given_LiteralV2Route_When_ContractDeclaresV2_Then_Covered` et `api/v{version:apiVersion}/patients`. Les 8 `ContractCoverageTests` restent verts sans toucher aux listes figées. |
| REV-09-005 | Fait | Clé `idem:<sub>:<établissement ou none>:<méthode>:<chemin><chaîne de requête>:<clé>` (`IEstablishmentContext` injecté dans le filtre ; `AddIdempotency` enregistre le contexte d'établissement, enregistrement idempotent). Tests rouges : `Given_SameKeyAndBody_When_OtherEstablishment_Then_NotReplayed` (A, B puis A : deux exécutions, rejeu de A), `Given_SameKeyAndBody_When_OtherQueryString_Then_NotReplayed`. XML du filtre, README, runbook et Task 10 de cette note mis à jour ; le planning (D8) n'a pas été modifié. |
| REV-09-006 | Fait, option (a) | Propagation, simple et testable : `CorrelationIdContext` (porteur `AsyncLocal`, `Use` restaure la valeur précédente) posé par `IntegrationEventInvoker<TEvent>` autour du gestionnaire avec le `CorrelationId` de l'événement reçu ; `CorrelationIdAccessor` le lit en l'absence de contexte HTTP. Tests : `Given_ConsumedEventWithCorrelation_When_HandlerEnqueuesEvent_Then_SameCorrelationId` (rouge avant : `correlationId` nul), `Given_ConsumedEventWithoutCorrelation_…` (reste nul), `Given_HandlerCompleted_…_PreviousCorrelationDoesNotLeak`. Catalogue § 3.2 mis à jour. Hors périmètre : `EstablishmentId` des consommateurs (D4, déjà consigné). |
| REV-09-007 | Fait (décision de l'utilisateur) | **Décision du 03/12/2026, validée par l'utilisateur** : plus aucun message, type ni pile d'exception dans la réponse HTTP, y compris en Development (décision 4 de la Task 4 : « À confirmer » devient « Décision … validée »). Seul `GlobalExceptionMiddleware` exposait le message (`detail`) et l'extension `exception` (type et pile) : les deux sont supprimés, le message reste journalisé avec le `correlationId`. Tests rouges : `…InDevelopment_ShouldNotIncludeExceptionMessageInDetail` et `…ShouldNotIncludeExceptionInfoInResponse` (assertions inversées). `README.md` décrit désormais exactement le comportement et inscrit la **limite restante** : 415, 429 et le 503 du disjoncteur de la Gateway restent sans corps (non traités, hors D14). |
| REV-09-008 | Fait | `.gitattributes` ajouté : `*.sh text eol=lf` (pas de règle globale). `git ls-files --eol` : `docker/postgres/init.sh` `i/lf w/lf attr/text eol=lf` ; les 5 scripts `.sh` du dépôt sont `i/lf` dans l'index, donc aucune renormalisation n'est nécessaire (index non touché) ; les copies de travail CRLF (`run-migrations.sh`…) repasseront en LF au prochain `checkout`. La vérification dans un clone Windows neuf n'a pas été rejouée. |
| REV-09-009 | Fait (documentation) | Procédé documenté aux trois endroits : XML de `EnableEstablishmentRls` (remarque), `docs/RUNBOOKS.md` (section « Migration de données sur une table multi-établissements (RLS `FORCE`) ») et la limite 11 ci-dessous : `set_config('app.establishment_id', '<uuid>', true)` par établissement dans la transaction de la migration, ou rôle de maintenance `BYPASSRLS` distinct, jamais utilisé par les services. |

### Limites restantes (ajouts de la revue)

11. **Migrations de données (itération 12)** : `FORCE ROW LEVEL SECURITY` soumet `healthy_migrator` à la politique ; une reprise de données sur une table multi-établissements doit positionner `app.establishment_id` par établissement (ou utiliser un rôle de maintenance `BYPASSRLS` distinct), sinon 0 ligne est touchée sans erreur. Voir le runbook.
12. **Plafond des listes figées** : la constante de chaque service reste modifiable ; la règle « ne jamais le relever » repose sur la relecture du diff.
13. **415, 429 et 503 du disjoncteur** : sans corps problem+json (limite 5, inchangée ; inscrite dans le README).

### Validations de la correction de la revue

| Validation | Résultat |
| --- | --- |
| Windows, `--filter "Category!=Integration"` | Shared : Domain 60, Application 61, Architecture 65, Web 95, Infrastructure 232 ; Gateway 38 ; Patient 8, 64, 39, 10, 25 ; Staff 17, 47, 27, 10, 32 ; Billing 19, 96, 20, 10, 20 ; Inventory 7, 46, 25, 10, 24 ; MedicalRecords 4, 57, 21, 10, 20 ; Appointment 68, 114, 33, 10, 27 ; Notification 4, 44, 7, 10, 5 : tous verts (tests d'architecture compris) |
| `dotnet format --verify-no-changes` | 9 solutions : aucun changement |
| Dashboard | `npm test` 280 verts (couverture `ng test --coverage` verte), `npx ng lint` propre, `npm run build` OK |
| WSL, intégration (`Category=Integration`, copie `~/hs-it`) | Shared 70, Patient 26, Staff 30, Billing 50, Inventory 24, MedicalRecords 27, Appointment 34, Notification 33 : tous verts |
| WSL, pile complète (`docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`, `REDIS_PORT=6390`) | `/health` de la Gateway : 200 ; avec Postgres arrêté, `GET /api/v1/Patients` (jeton `e2e-admin`) renvoie `500 common.internal` au `detail` générique et au `correlationId`, sans message ni pile (0 occurrence de `Npgsql`, `Host=`, `Exception`, `stackTrace`), en Development |

Observation (REV-09-008) : le premier démarrage de la pile a échoué (`run-migrations.sh: set: Illegal option -`) car la copie `~/hs-it`, synchronisée par `rsync` depuis la copie de travail CRLF, contenait des scripts `.sh` en CRLF ; c'est exactement le défaut de la revue. Pour la seconde passe, les `.sh` de la copie ont été convertis en LF (simulation d'un clone avec `.gitattributes`). Un clone Windows neuf n'a pas été rejoué.

## Correctifs de la CI de la PR (`gitleaks`, `semgrep`)

| Job | Constat | Correctif |
| --- | --- | --- |
| `gitleaks` | 2 faux positifs `generic-api-key` sur des noms de couleur de la charte (`HyTerracotta950`, `HyNeutral950`) dans `Healthy.DesignSystem/dist/maui/HealthyColors.xaml` (commit `ba5a2d1`, scan de tout l'historique). | Liste d'autorisation dans `.gitleaks.toml`, restreinte (condition `AND`) aux fichiers XAML générés de `Healthy.DesignSystem/dist/maui/` et aux lignes qui sont une déclaration de couleur complète (`<Color x:Key="Hy…">#hex</Color>`, cible `line` : la correspondance de la règle ne porte que sur `Key="…"`). Reproduit puis vérifié avec gitleaks 8.30.1 (somme contrôlée, même version que la CI) sur un clone : 2 fuites avant, aucune après. |
| `semgrep` | Règle bloquante `csharp.lang.security.sqli.csharp-sqli` sur `EstablishmentRlsConnectionInterceptor` : `command.CommandText` recevait une constante construite par concaténation. Faux positif (valeurs passées en paramètres `@establishment_id` et `@patient_id`), mais bloquant. | Le texte SQL est affecté directement en littéral (constante interne `CommandText` supprimée, aucun autre usage) ; texte identique caractère pour caractère, couvert par `EstablishmentRlsConnectionInterceptorTests`. Reproduit puis vérifié avec l'image Semgrep épinglée de la CI : 1 constat avant, 0 après sur tout le dépôt (184 règles, 872 fichiers). Pas de `nosemgrep`. |

Validations : tests de Shared hors intégration verts (Domain 60, Application 61, Architecture 65, Web 95, Infrastructure 232), `dotnet format --verify-no-changes` propre.
