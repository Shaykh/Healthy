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
| Tasks 8 à 12 | Non commencées |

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
4. **`GlobalExceptionMiddleware` en Development** : le message d'exception et le type de l'exception restent renvoyés en environnement Development (comportement existant, verrouillé par deux tests que je n'ai pas modifiés) ; en Production le détail est générique. Le critère 4 (« aucun message d'exception interne n'est renvoyé ») est donc tenu hors Development. À confirmer.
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
