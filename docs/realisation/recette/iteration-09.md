# Cahier de recette - Iteration 09 : Socle back-end de la plateforme

Périmètre : rôles PostgreSQL séparés, format d'erreurs à code stable (services, Gateway, Dashboard), contexte d'établissement et isolation prouvée (filtre EF Core et Row-Level Security), établissement actif validé à la Gateway, enveloppe d'événements v2, idempotence des écritures, couverture du contrat OpenAPI. Plan : [planning/iteration-09-socle-back-end-plateforme.md](../../../planning/iteration-09-socle-back-end-plateforme.md) ; note : [implementation-notes/iteration-09.md](../implementation-notes/iteration-09.md).

Statut de la campagne : **à jouer** (rédigée à la Task 2 de l'itération ; les cas automatisés sont constatés en CI, les cas manuels sont joués à la Task 12). Les noms de classes de test cités viennent du plan ; ceux des méthodes sont complétés à la livraison de chaque tâche.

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
| CT-09-001 | Les 7 API démarrent et fonctionnent sous `healthy_app` (pile complète) ; les migrations passent sous `healthy_migrator` | Critère 1, D2 | 3 | Auto (e2e) + Manuel (pile locale fraîche) | Job `e2e` de la CI (`Healthy.E2E`) ; pas-à-pas ci-dessous | À jouer |
| CT-09-002 | `healthy_app` n'est ni superutilisateur, ni `BYPASSRLS`, ni propriétaire d'une table | Critère 1, D2 | 6 | Auto (intégration) | `DatabaseRoleTests` (Healthy.Shared.Infrastructure.IntegrationTests) | À jouer |
| CT-09-003 | Isolation : une lecture sous l'établissement A ne renvoie aucune ligne de B, y compris en SQL brut | Critère 2, D3, D11 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | À jouer |
| CT-09-004 | Accès patient : une lecture « portée patient » ne renvoie que les lignes du patient, dans tous les établissements | Critère 2, D11, D13 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | À jouer |
| CT-09-005 | Pool de connexions : le contexte d'une requête ne fuit pas vers la suivante ; sans contexte, zéro ligne et aucune erreur | Critère 2, D3 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | À jouer |
| CT-09-006 | Gateway : 400, 403 et suppression de l'en-tête `X-Establishment-Id` selon D10 | Critère 3, D10 | 7 | Auto (Gateway.Tests) | `EstablishmentHeaderMiddlewareTests` (Healthy.Gateway.Tests) | À jouer |
| CT-09-007 | Erreurs : problem+json avec `code` stable et `category`, sur une erreur métier, de validation, interne (sans fuite du message), une exception et une réponse sans corps (401, 404, 502 à la Gateway) | Critère 4, D5, D14 | 4, 8 | Auto (Web.Tests, API, Gateway.Tests) + Manuel (Dashboard) | `ErrorTests`, `ErrorResultExtensionsTests`, tests des réponses sans corps ; pas-à-pas Dashboard ci-dessous | À jouer |
| CT-09-008 | Enveloppe : un événement publié porte `EventVersion`, `Producer`, `CorrelationId`, `EstablishmentId`, `DataClassification` ; un consommateur existant le lit sans changement ; un doublon reçu reste traité comme un succès | Critère 5, D6, D7 | 9 | Auto (intégration) | `EfCoreOutboxWriterTests` et tests d'intégration de publication et de consommation | À jouer |
| CT-09-009 | Idempotence : rejouer la même requête renvoie la même réponse sans second effet ; corps différent : 422 ; concurrence : 409 ; 5xx : la clé est libérée | Critère 6, D8 | 10 | Auto (Web.Tests) | `IdempotencyFilterTests` (et test Redis d'intégration pour la concurrence) | À jouer |
| CT-09-010 | Une route ajoutée hors contrat et hors liste figée fait échouer le test de couverture | Critère 7, D9 | 11 | Auto (Api.Tests) | `ContractCoverageTests` (7 services et Gateway) | À jouer |
| CT-09-011 | Filtre EF : deux `DbContext` successifs dans le même processus, sous deux établissements différents, voient chacun leurs seules lignes | Critère 2, D11 | 6 | Auto (intégration) | `EstablishmentIsolationTests` | À jouer |

## Détail

### CT-09-001 : les API sous `healthy_app`, les migrations sous `healthy_migrator`

**Automatisé.** Le job `e2e` de la CI démarre la pile complète (`docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`), attend `GET /health` de la Gateway puis joue `Healthy.E2E` : il échoue si le job de migrations ou une API ne parvient pas à se connecter avec son rôle.

**Manuel (pile locale fraîche).** Terminal WSL, depuis le dépôt (ou sa copie `~/hs-it`) :

1. Repartir d'un volume neuf : `docker compose -f docker-compose.yml -f docker-compose.full.yml down -v`.
2. Démarrer la pile : `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`. **Attendu** : le conteneur `migrations` se termine avec le code 0 (`docker compose ... ps -a`), les autres sont `healthy`.
3. `curl -i http://localhost:5160/health`. **Attendu** : `200`.
4. Journal des migrations : `docker compose -f docker-compose.yml -f docker-compose.full.yml logs migrations`. **Attendu** : sept lignes `Applying migrations for <Service>`, puis `All migrations applied`, aucune erreur de droits.
5. Rôles : `docker exec healthy-postgres psql -U postgres -d postgres -c "SELECT rolname, rolsuper, rolbypassrls, rolcreatedb FROM pg_roles WHERE rolname LIKE 'healthy_%';"`. **Attendu** : `healthy_app` et `healthy_migrator`, tous deux à `f` pour les trois attributs.
6. Propriétaire des tables : `docker exec healthy-postgres psql -U postgres -d HealthyPatient -c "SELECT tablename, tableowner FROM pg_tables WHERE schemaname = 'public';"`. **Attendu** : toutes les tables, `__EFMigrationsHistory` comprise, appartiennent à `healthy_migrator`. Répéter pour une autre base.
7. Connexions des services : `docker exec healthy-postgres psql -U postgres -d postgres -c "SELECT datname, usename, count(*) FROM pg_stat_activity WHERE datname LIKE 'Healthy%' GROUP BY 1, 2 ORDER BY 1;"`. **Attendu** : les connexions des bases de service sont ouvertes par `healthy_app` (et `healthy_migrator` pendant les migrations seulement), jamais par `postgres`.
8. Créer un patient par la Gateway (voir [environnement-recette-locale.md](environnement-recette-locale.md) pour le jeton ou le mode développement) puis relire la liste. **Attendu** : `201` puis `200` : l'API écrit et lit sous `healthy_app`.
9. Arrêter : `docker compose -f docker-compose.yml -f docker-compose.full.yml down -v`.

### CT-09-002 : attributs du rôle applicatif

**Automatisé** (Task 6) : `DatabaseRoleTests` interroge `pg_roles` et `pg_class` sur un conteneur de test sous `healthy_app`. **Attendu** : `rolsuper` et `rolbypassrls` faux, aucune table possédée par `healthy_app`. Commande : `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category=Integration"` (WSL).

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

À compléter à la Task 12 : date de la séance, résultat par cas, anomalies (`AN-09-nn`), décision de sortie.
