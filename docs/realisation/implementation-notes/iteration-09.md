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
| Tasks 4 à 12 | Non commencées |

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
