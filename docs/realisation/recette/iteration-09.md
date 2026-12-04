# Cahier de recette - Iteration 09 : Socle back-end de la plateforme

Périmètre : rôles PostgreSQL séparés, format d'erreurs à code stable (services, Gateway, Dashboard), contexte d'établissement et isolation prouvée (filtre EF Core et Row-Level Security), établissement actif validé à la Gateway, enveloppe d'événements v2, idempotence des écritures, couverture du contrat OpenAPI. Plan : [planning/iteration-09-socle-back-end-plateforme.md](../../../planning/iteration-09-socle-back-end-plateforme.md) ; note : [implementation-notes/iteration-09.md](../implementation-notes/iteration-09.md).

Statut de la campagne : **jouée le 03/12/2026** (voir la synthèse en fin de document) ; décision de sortie à valider par l'utilisateur. Les cas automatisés ont été constatés en local (Windows sans Docker, WSL avec Docker) ; leur constat en CI reste à faire sur la PR.

## Principe

- CT-09-001 (pile locale fraîche) et le volet Dashboard de CT-09-007 sont **manuels**. Tous les autres cas sont **automatisés** : leur résultat est constaté par la CI de la PR (jobs `backend`, `integration`, `e2e`) ; les tests d'intégration se rejouent en local sous WSL (voir [environnement-recette-locale.md](environnement-recette-locale.md)).
- Chaque cas cite l'exigence (critère d'acceptation du plan, décision `D<n>`) et la tâche qui le livre.
- Un cas est « OK » si les résultats attendus sont obtenus. Statuts : À jouer, OK, KO, Non joué (avec justification).

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) ; points propres à cette itération.

1. **Volume PostgreSQL neuf.** L'initialisation des rôles (`docker/postgres/init.sh`) ne s'exécute qu'à la création du volume. Un volume créé avant l'itération 09 doit être recréé (`docker compose -f docker-compose.yml -f docker-compose.full.yml down -v`, **efface les données locales**) ou converti par la procédure « Séparation des rôles PostgreSQL » de [docs/RUNBOOKS.md](../../RUNBOOKS.md).
2. **Mots de passe de développement** : `.env` copié depuis `.env.example` (`HEALTHY_DB_APP_PASSWORD`, `HEALTHY_DB_MIGRATOR_PASSWORD`) ; sans `.env`, les valeurs par défaut des fichiers compose sont identiques.
3. **Tests d'intégration** (CT-09-002 à 005, 008, 011) : Docker, donc sous WSL, depuis une copie du dépôt hors de `/mnt/c` :

   ```bash
   rsync -a --delete --exclude bin --exclude obj --exclude node_modules /mnt/c/Cheick/healthy/ ~/hs-it/
   cd ~/hs-it/Healthy.Shared && dotnet test Healthy.Shared.slnx --filter "Category=Integration"
   ```

4. **Tests sans Docker** (Windows) : `dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"` pour Shared, Gateway et les 7 services.

## Cas de test

| CT | Cas | Exigence | Tâche | Type | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- |
| CT-09-001 | Les 7 API démarrent et fonctionnent sous `healthy_app` (pile complète) ; les migrations passent sous `healthy_migrator` | Critère 1, D2 | 3 | Auto (e2e) + Manuel (pile locale fraîche) | Job `e2e` de la CI (`Healthy.E2E`) ; pas-à-pas ci-dessous | OK le 03/12/2026 (manuel joué sous WSL ; e2e : 23 tests verts sous WSL, job de la CI à constater) |
| CT-09-002 | `healthy_app` n'est ni superutilisateur, ni `BYPASSRLS`, ni propriétaire d'une table | Critère 1, D2 | 6 | Auto (intégration) | `DatabaseRoleTests` (Healthy.Shared.Infrastructure.IntegrationTests) | OK le 03/12/2026 (intégration sous WSL : Shared 70/70 ; CI à constater) |
| CT-09-003 | Isolation : une lecture sous l'établissement A ne renvoie aucune ligne de B, y compris en SQL brut | Critère 2, D3, D11 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | OK le 03/12/2026 (intégration sous WSL : Shared 70/70 ; CI à constater) |
| CT-09-004 | Accès patient : une lecture « portée patient » ne renvoie que les lignes du patient, dans tous les établissements | Critère 2, D11, D13 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | OK le 03/12/2026 (intégration sous WSL : Shared 70/70 ; CI à constater) |
| CT-09-005 | Pool de connexions : le contexte d'une requête ne fuit pas vers la suivante ; sans contexte, zéro ligne et aucune erreur | Critère 2, D3 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | OK le 03/12/2026 (intégration sous WSL : Shared 70/70 ; CI à constater) |
| CT-09-006 | Gateway : 400, 403 et suppression de l'en-tête `X-Establishment-Id` selon D10 | Critère 3, D10 | 7 | Auto (Gateway.Tests) | `EstablishmentHeaderMiddlewareTests` (Healthy.Gateway.Tests) | OK le 03/12/2026 (Gateway.Tests 38 verts ; constaté aussi sur la pile : 400 et 403) |
| CT-09-007 | Erreurs : problem+json avec `code` stable et `category`, sur une erreur métier, de validation, interne (sans fuite du message), une exception et une réponse sans corps (401, 404, 502 à la Gateway) | Critère 4, D5, D14 | 4, 8 | Auto (Web.Tests, API, Gateway.Tests) + Manuel (Dashboard) | `ErrorTests`, `ErrorResultExtensionsTests`, tests des réponses sans corps ; pas-à-pas Dashboard ci-dessous | Partiel le 03/12/2026 : automatisé OK, constats HTTP sur la pile OK ; volet Dashboard (navigateur) à jouer par l'utilisateur |
| CT-09-008 | Enveloppe : un événement publié porte `EventVersion`, `Producer`, `CorrelationId`, `EstablishmentId`, `DataClassification` ; un consommateur existant le lit sans changement ; un doublon reçu reste traité comme un succès | Critère 5, D6, D7 | 9 | Auto (intégration) | `EfCoreOutboxWriterTests` et tests d'intégration de publication et de consommation | OK le 03/12/2026 (EventEnvelopeV2Tests sous WSL ; CI à constater) |
| CT-09-009 | Idempotence : rejouer la même requête renvoie la même réponse sans second effet ; corps différent : 422 ; concurrence : 409 ; 5xx : la clé est libérée | Critère 6, D8 | 10 | Auto (Web.Tests) | `IdempotencyFilterTests` (et test Redis d'intégration pour la concurrence) | OK le 03/12/2026 (16 tests Web.Tests ; 8 tests Redis sous WSL ; CI à constater) |
| CT-09-010 | Une route ajoutée hors contrat et hors liste figée fait échouer le test de couverture | Critère 7, D9 | 11 | Auto (Api.Tests) | `ContractCoverageTests` (7 services et Gateway) | OK le 03/12/2026 (8 projets, 2 tests chacun ; CI à constater) |
| CT-09-011 | Filtre EF : deux `DbContext` successifs dans le même processus, sous deux établissements différents, voient chacun leurs seules lignes | Critère 2, D11 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | OK le 03/12/2026 (intégration sous WSL ; CI à constater) |

## Détail

### CT-09-001 : les API sous `healthy_app`, les migrations sous `healthy_migrator`

**Automatisé.** Le job `e2e` de la CI démarre la pile complète (`docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`), attend `GET /health` de la Gateway puis joue `Healthy.E2E` : il échoue si le job de migrations ou une API ne parvient pas à se connecter avec son rôle.

**Manuel (pile locale fraîche).** Terminal WSL, depuis le dépôt (ou sa copie `~/hs-it`) :

1. Repartir d'un volume neuf : `docker compose -f docker-compose.yml -f docker-compose.full.yml down -v`.
2. Démarrer la pile : `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`. **Attendu** : le conteneur `migrations` se termine avec le code 0 (`docker compose ... ps -a`), les autres sont `healthy`.
3. `curl -i http://localhost:5160/health`. **Attendu** : `200`.
4. Journal des migrations : `docker compose -f docker-compose.yml -f docker-compose.full.yml logs migrations`. **Attendu** : sept lignes `Applying migrations for <Service>`, puis `All migrations applied`, aucune erreur de droits. Sur un volume neuf, deux messages sont attendus et sans effet pour chaque service : `Cannot load library libgssapi_krb5.so.2` (Npgsql renonce à l'authentification Kerberos, absente de l'image, et se connecte par mot de passe) et `Failed executing DbCommand … FROM "__EFMigrationsHistory"` (EF Core lit la table d'historique avant de la créer).
5. Rôles : `docker exec healthy-postgres psql -U postgres -d postgres -c "SELECT rolname, rolsuper, rolbypassrls, rolcreatedb FROM pg_roles WHERE rolname LIKE 'healthy_%';"`. **Attendu** : `healthy_app` et `healthy_migrator`, tous deux à `f` pour les trois attributs.
6. Propriétaire des tables : `docker exec healthy-postgres psql -U postgres -d HealthyPatient -c "SELECT tablename, tableowner FROM pg_tables WHERE schemaname = 'public';"`. **Attendu** : toutes les tables, `__EFMigrationsHistory` comprise, appartiennent à `healthy_migrator`. Répéter pour une autre base.
7. Connexions des services : `docker exec healthy-postgres psql -U postgres -d postgres -c "SELECT datname, usename, count(*) FROM pg_stat_activity WHERE datname LIKE 'Healthy%' GROUP BY 1, 2 ORDER BY 1;"`. **Attendu** : les connexions des bases de service sont ouvertes par `healthy_app` (et `healthy_migrator` pendant les migrations seulement), jamais par `postgres`.
8. Créer un patient par la Gateway puis relire la liste. La pile complète fonctionne en mode Keycloak : le jeton s'obtient avec l'utilisateur de développement `e2e-admin` du realm `healthy` (rôle `admin`, mot de passe `e2e-dev-password`, voir `docker/keycloak/realm-healthy.json`). Dans le même terminal WSL :

   ```bash
   TOKEN=$(curl -s -X POST http://localhost:8080/realms/healthy/protocol/openid-connect/token \
     -d client_id=healthy-api -d grant_type=password -d username=e2e-admin -d password=e2e-dev-password \
     | sed -n 's/.*"access_token":"\([^"]*\)".*/\1/p')
   echo "${#TOKEN}"    # longueur du jeton : non nulle
   curl -i -X POST http://localhost:5160/api/v1/patients \
     -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
     -d '{"firstName":"Recette","lastName":"CT09001","dateOfBirth":"1990-01-15","email":"ct09001@example.com","phoneNumber":"+15550000000"}'
   curl -i http://localhost:5160/api/v1/patients -H "Authorization: Bearer $TOKEN"
   ```

   **Attendu** : `201 Created` (en-tête `Location` et corps du patient créé) puis `200 OK` avec le patient dans la liste : l'API écrit et lit sous `healthy_app`. Le jeton expire après quelques minutes : en cas de `401`, relancer la première commande.
9. Arrêter : `docker compose -f docker-compose.yml -f docker-compose.full.yml down -v`.

### Rejouer les cas automatisés hors CI

Les cas CT-09-002 à CT-09-011 sont prouvés par des tests automatisés, joués par la CI. Pour les rejouer en recette, le script [iteration-09-tests-automatises.sh](iteration-09-tests-automatises.sh) lance, cas par cas, les seuls tests concernés et affiche un bilan `OK` / `KO` par cas. Deux passes, depuis la racine du dépôt :

1. **Sans Docker** (Git Bash sous Windows : .NET et Dashboard ; CT-09-006, 007, 008, 009, 010) :

   ```bash
   bash docs/realisation/recette/iteration-09-tests-automatises.sh sans-docker
   ```

2. **Intégration** (terminal WSL, Docker démarré ; CT-09-002, 003 à 005 et 011, 008, 009) : sur une copie du dépôt hors de `/mnt/c`, sans `bin` ni `obj`, pour ne pas partager les sorties de build avec Windows. Les conteneurs de test sont créés et supprimés par Testcontainers ; la pile `docker compose` n'est pas nécessaire.

   ```bash
   rsync -a --delete --exclude bin --exclude obj --exclude node_modules /mnt/c/Cheick/healthy/ ~/hs-it/ && cd ~/hs-it
   bash docs/realisation/recette/iteration-09-tests-automatises.sh integration
   ```

**Attendu** : `Cas en échec : 0` à la fin de chaque passe. Chaque ligne du bilan rappelle le cas, la commande `dotnet test` jouée et le nombre de tests ; une commande peut être relancée seule pour examiner un échec. Constaté le 04/12/2026 : 26 lignes `OK` sans Docker, 4 lignes `OK` en intégration (CT-09-002 : 4 tests, CT-09-003 à 005 et 011 : 17, CT-09-008 : 1, CT-09-009 : 8).

### CT-09-002 : attributs du rôle applicatif

**Automatisé** (Task 6) : `DatabaseRoleTests` interroge `pg_roles` et `pg_class` sur un conteneur de test sous `healthy_app`. **Attendu** : `rolsuper` et `rolbypassrls` faux, aucune table possédée par `healthy_app`. Commande seule (WSL) : `dotnet test Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests --filter "Category=Integration&FullyQualifiedName~DatabaseRoleTests"`.

### CT-09-003 à 005 et 011 : isolation par établissement

**Automatisé** (Task 6) : `EstablishmentIsolationTests` sur la table de test `isolation_items`, schéma créé sous `healthy_migrator`, requêtes sous `healthy_app`.

- CT-09-003 : sous l'établissement A, une lecture LINQ et une lecture `FromSqlRaw` sans filtre ne renvoient aucune ligne de B ; l'insertion d'une ligne de B sous le contexte A (sans patient) est refusée par la politique.
- CT-09-004 : une lecture portée patient renvoie les seules lignes du patient, dans tous les établissements.
- CT-09-005 : deux requêtes successives sur la même connexion poolée, la seconde sans contexte : zéro ligne, aucune exception.
- CT-09-011 : deux `DbContext` successifs, établissements A puis B, voient chacun leurs lignes (filtre EF seul, puis RLS seule).

### CT-09-006 : établissement actif à la Gateway

**Automatisé** (Task 7) : `EstablishmentHeaderMiddlewareTests`. **Attendu** : en-tête absent transmis tel quel ; présent sur une requête anonyme, supprimé ; présent, authentifié, non UUID : `400 establishment.invalid_id` ; absent du claim `establishments` : `403 establishment.not_member`.

### CT-09-007 : format d'erreurs

**Automatisé** (Tasks 4 et 8) : problem+json avec `code` stable, `category`, `type` (`https://healthy.ci/problems/<code>`), `correlationId` ; `detail` générique pour la catégorie `Internal` (le message d'origine est journalisé, pas renvoyé) ; réponses sans corps 401, 403, 404 de routage, 405 et, à la Gateway, 502 et 504. Tests : `StatusCodeProblemDetailsTests` (Shared.Web.Tests : 401, 403, 404, 405, corps existant non réécrit, statuts non pris en charge ; Gateway.Tests : 401, 404, 502 amont injoignable, 504 amont trop lent, problem+json d'un service non réécrit) ; Dashboard : `http-error.util.spec.ts` (clé `errors.<code>`, repli par statut).

**Manuel (Dashboard, Task 12).** Pile complète démarrée (CT-09-001), Dashboard sur `http://localhost:4300`, compte `e2e-admin` :

1. Provoquer une erreur métier (par exemple ouvrir un patient inexistant) : le message affiché est celui de la clé `errors.<code>` quand elle existe, sinon le message par statut HTTP de l'itération 08.
2. Arrêter un service amont (`docker compose ... stop patient-api`) puis ouvrir la liste des patients : message `502` traduit, sans détail technique. Relancer le service.
3. Basculer français et anglais : les messages suivent la langue.
4. Contrôler dans l'onglet Réseau que le corps d'une erreur porte `code` et `category`, et qu'aucune erreur interne ne contient de message d'exception.

### CT-09-008 : enveloppe d'événements v2

**Automatisé** (Task 9) : la publication d'un événement par `IOutboxWriter.EnqueueAsync<TEvent>` renseigne `EventVersion`, `Producer`, `CorrelationId`, `EstablishmentId` (repris du contexte s'il est absent) et `DataClassification` (attribut obligatoire, règle d'architecture) ; un consommateur existant lit l'ancien et le nouveau format ; un doublon est toujours traité comme un succès (décision par `ErrorCategory.Duplicate`). Tests : `EfCoreOutboxWriterTests` et `IntegrationEventEnvelopeCompatibilityTests` (Infrastructure.Tests), `EventClassificationRulesTests` et règle 9.M.1 des projets `*.ArchitectureTests`, `EventEnvelopeV2Tests` (Infrastructure.IntegrationTests : PostgreSQL et RabbitMQ réels, enveloppe lue par l'hôte consommateur, même `MessageId` reçu deux fois = un seul traitement, rien en DLQ) ; doublon métier : tests `…IntegrationEventHandlerTests` (`Duplicate` traité comme un succès).

### CT-09-009 : idempotence

**Automatisé** (Task 10) : `IdempotencyFilterTests` sur un serveur de test avec une action annotée `[Idempotent]` : rejeu identique (même réponse, un seul effet), corps différent (`422 idempotency.key_reused`), concurrence de deux requêtes simultanées (une exécution, l'autre `409 idempotency.in_progress`), clé absente (`400 idempotency.key_required`), clé non UUID (`400 idempotency.key_invalid`), isolation entre utilisateurs, expiration, 5xx et exception libèrent la clé ; même scénario de concurrence contre Redis (intégration).

### CT-09-010 : couverture du contrat OpenAPI

**Automatisé** (Task 11) : `ContractCoverageTests` de chaque service : toute route exposée figure dans `docs/api-reference/openapi.yaml` (filtre `x-service`) ou dans `legacy-endpoints.txt` ; une route factice ajoutée dans un hôte de test fait échouer le test ; une ligne de la liste figée qui n'est plus exposée le fait échouer aussi (la liste ne fait que décroître).

## Matrice critères d'acceptation et cas

| Critère du plan | Cas |
| --- | --- |
| 1. Services sous `healthy_app`, migrations sous `healthy_migrator` | CT-09-001, CT-09-002 |
| 2. Isolation entre établissements (SQL brut, pool, `DbContext` successifs) | CT-09-003, 004, 005, 011 |
| 3. Gateway D10, services qui revérifient | CT-09-006 |
| 4. Erreurs C11 partout, aucune fuite de message interne, Dashboard fonctionnel | CT-09-007 |
| 5. Enveloppe v2, classification, consommateurs, doublons | CT-09-008 |
| 6. Idempotence D8 sous concurrence | CT-09-009 |
| 7. Route hors contrat et hors liste figée fait échouer la CI | CT-09-010 |
| 8. Aucun test supprimé ou affaibli, couverture, CI verte | Constat de fin d'itération (Task 12) |

## Synthèse de campagne

**Séance du 03/12/2026** (poste Windows, Docker sous WSL, copie `~/hs-it`, pile complète sur volume neuf, mode Keycloak, compte `e2e-admin`). Joués par l'implémenteur ; à rejouer ou valider par l'utilisateur.

| Cas | Résultat | Constat |
| --- | --- | --- |
| CT-09-001 (manuel) | OK | Volume neuf ; `migrations` terminé (sept « Applying migrations for … » puis « All migrations applied ») ; `/health` de la Gateway 200 ; `healthy_app` et `healthy_migrator` à `f` pour `rolsuper`, `rolbypassrls`, `rolcreatedb` ; toutes les tables de `HealthyPatient` et de `HealthyBilling` (`__EFMigrationsHistory` comprise) appartiennent à `healthy_migrator` ; les sept bases n'ont de connexion ouverte que par `healthy_app` ; `POST` patient 201 puis `GET` liste 200 ; `down -v` fait. Observation : chaque migration journalise `Error: libgssapi_krb5.so.2: cannot open shared object file` (recherche de la bibliothèque Kerberos par le client PostgreSQL, absente de l'image) sans effet : les migrations sont appliquées |
| CT-09-007 (manuel, volet HTTP) | OK | Sur la pile : 404 métier `patient.not_found` (`Not Found`, `category` `NotFound`), 400 `common.validation`, 401 anonyme `auth.unauthenticated` (`Unauthenticated`), 404 de routage `common.route_not_found`, 400 `establishment.invalid_id`, 403 `establishment.not_member`, 502 `gateway.upstream_unavailable` avec `patient-api` arrêté ; tous `application/problem+json` avec `type`, `code`, `category`, `correlationId` |
| CT-09-007 (manuel, volet Dashboard) | **Non joué** | Pas de navigateur disponible pour l'implémenteur : le contrôle visuel des messages `errors.<code>` (français et anglais) reste à jouer par l'utilisateur sur `http://localhost:4300` ; `GET /` du Dashboard n'a pas répondu sur le port 4300 pendant la séance (000, conteneur peut-être encore en démarrage) et n'a pas été réessayé. Équivalent automatisé : `http-error.util.spec.ts` (Vitest, 277 tests verts) |
| CT-09-002 à 005, 008, 009 (Redis), 011 | OK | Intégration sous WSL : `Healthy.Shared.Infrastructure.IntegrationTests` 70 tests verts (dont 8 tests Redis) |
| CT-09-006, CT-09-009 (filtre), CT-09-010 | OK | Sans Docker : `Healthy.Gateway.Tests` 38, `IdempotencyFilterTests` 16, `ContractCoverageTests` 2 par service (7 services et Gateway) |
| Non-régression | OK | Intégration des 7 services sous WSL (Patient 26, Staff 30, Billing 50, Inventory 24, MedicalRecords 27, Appointment 34, Notification 33) ; `Healthy.E2E` 23 tests verts sur la pile |

**Non constaté** : 405 par un appel direct (un `DELETE /health` est accepté par l'endpoint de santé ; le 405 est couvert par `StatusCodeProblemDetailsTests`), 504 (couvert par les tests de la Gateway), jobs de la CI (`backend`, `integration`, `frontend`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`).

**Anomalies** : aucune (`AN-09-nn` : néant). Observation Kerberos ci-dessus, non bloquante.

**Décision de sortie proposée** (à valider par l'utilisateur) : recette **acceptée sous réserve** de (1) le volet Dashboard de CT-09-007 joué dans un navigateur, (2) la CI de la PR verte, (3) la revue de fin d'itération. Voir la note de réalisation, « Limites restantes ».

**Séance du 04/12/2026** (utilisateur ; poste Windows, Docker sous WSL, pile complète sur volume neuf, mode Keycloak, compte `e2e-admin`) : **tous les cas OK**.

| Cas | Résultat | Constat |
| --- | --- | --- |
| CT-09-001 (manuel) | OK | Rejoué après la réextraction des scripts `.sh` en LF (REV-09-008 : `run-migrations.sh` en CRLF faisait échouer le conteneur `migrations` avec le code 2) ; messages Kerberos et `__EFMigrationsHistory` attendus sur un volume neuf ; création d'un patient par la Gateway `201` puis liste `200` |
| CT-09-007 (manuel, volets HTTP et Dashboard) | OK | Volet Dashboard joué dans un navigateur : réserve (1) levée |
| CT-09-002 à 011 (automatisés) | OK | Rejoués par [iteration-09-tests-automatises.sh](iteration-09-tests-automatises.sh) : passe sans Docker et passe d'intégration, `Cas en échec : 0` |

**Anomalies** : aucune. **Décision de sortie (utilisateur, 04/12/2026)** : recette **acceptée**. Réserves (1) et (3) levées (volet Dashboard joué ; revue de fin d'itération traitée, commit `b73f517`) ; la clôture de l'itération reste soumise à la CI de la PR verte (Step 4 de la Task 12).
