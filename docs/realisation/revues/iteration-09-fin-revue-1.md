# Iteration 09 - Fin d'itération (taches 1 a 12) - Revue 1

**Base** : `71698c2` (révision du plan, exclue) ; périmètre : `git diff 71698c2..5c9842a`, soit les 6 commits `e1c4ec4` (Tasks 1 à 3), `005aa7d` (Tasks 4 à 7), `d50a0e4` (Task 8), `b7831b4` (Task 9), `60015c3` (Tasks 10 et 11), `5c9842a` (Task 12) ; arbre de travail propre, aucun fichier non suivi · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (2 Majeur, aucun Bloquant)

> Revue réalisée le 03/12/2026 sur la branche `iteration/09_socle_plateforme`. C'est la revue unique de fin d'itération.
>
> - **Références** : plan `planning/iteration-09-socle-back-end-plateforme.md` (D1 à D14, Tasks 1 à 12, critères d'acceptation 1 à 8) ; note `docs/realisation/implementation-notes/iteration-09.md` ; cahier `docs/realisation/recette/iteration-09.md` ; `CLAUDE.md` ; `docs/cadrage/HEALTHY-Architecture-Technique.md` (§ 2 et 3) ; `docs/cadrage/HEALTHY-Securite.md` ; `docs/api-reference/openapi.yaml` ; `docs/events/catalogue-evenements.md` (§ 3 et 6.1).
> - **Décisions validées par l'utilisateur, non remises en cause** : catégories `Forbidden` (403) et `Unauthenticated` (401) ajoutées en fin de `ErrorCategory` ; `422 idempotency.key_reused` en catégorie `InvalidOperation` ; `IIdempotencyStore` dans `Healthy.Shared.Infrastructure/Caching`. Leur application est vérifiée (voir « Points vérifiés sans remarque »).
> - **Hors défaut** : le volet Dashboard de CT-09-007 (navigateur) et le constat de la CI de la PR (Task 12 Step 4) relèvent de l'utilisateur ; ils ne sont pas comptés comme des défauts.
> - **Numérotation** : `REV-09-001` et suivants. Gravités : Bloquant, Majeur, Mineur, Remarque (sans correction de code exigée). **Préexistant** : défaut déjà présent sur `71698c2`.

## Synthese

**Socle livré et conforme dans l'ensemble.** Les douze tâches sont réalisées et la note consigne chaque écart (découpage `init.sh` / `init-database.sql`, contexte en singleton à `AsyncLocal`, branchement dans `ApiDefaultsExtensions` plutôt que dans les `Program.cs`, liste d'autorisation non vide de 9.E.2 pour la suppression logique, `IIdempotencyStore` dans Infrastructure). Les points sensibles signalés ont été contrôlés dans le code :

- **Étanchéité RLS** : politique `USING` et `WITH CHECK` identiques avec `NULLIF(current_setting(…, true), '')::uuid`, `ENABLE` et `FORCE` ; identifiants validés avant concaténation. L'intercepteur pose les deux variables à **chaque** ouverture (synchrone et asynchrone), paramétrées, chaîne vide sans contexte. Les trois accès ADO.NET bruts des services (`PatientRepository`, `StaffRepository`, `InvoiceRepository`) ouvrent la connexion par `Database.OpenConnectionAsync()`, donc par EF, et passent par l'intercepteur. Aucun `AddDbContextPool` : le filtre EF lit l'instance du `DbContext` (D11). Les tests d'intégration couvrent le SQL brut, la connexion physique réutilisée sans `DISCARD ALL` (`No Reset On Close=true`, `pg_backend_pid()` identique), deux `DbContext` successifs et le refus d'écriture hors établissement.
- **Revérification par les services** : `EstablishmentContextMiddleware` applique les règles de `EstablishmentHeaderResolver`, communes avec la Gateway, juste après `UseAuthentication` dans `UseSharedApiDefaults`, donc dans les 7 API.
- **Messages internes** : `ToObjectResult` remplace le `detail` des erreurs `Internal` par un message générique ; le message d'origine est journalisé par `ProblemDetailsEnrichmentFilter`. Les 60 `Error.Internal($"…{ex.Message}")` des dépôts ne sortent donc plus. Seule réserve : le comportement en Development (REV-09-007).
- **Idempotence** : réservation atomique (`SET NX PX`, verrou en mémoire), jeton de propriété vérifié côté serveur par script Lua pour la fin et la libération, 5xx et exception libèrent. Concurrence testée en mémoire (2 et 10 requêtes) et sur Redis (50 réservations).
- **Enveloppe v2** : `EventTypeName` inchangé (`FullName`), `EventId` conservé par `WithEnvelope`, ancien message lu pour chacun des 16 types, doublon traité comme un succès (catégorie `Duplicate`). `git grep` ne trouve plus aucune décision prise sur `Error.Code` dans `src/`.

**Constats.**

- Deux écarts majeurs :
  - le Dashboard ne montre plus le message métier des erreurs existantes, toutes de code générique (REV-09-001) ;
  - le test de couverture du contrat reconstruit l'hôte au lieu d'utiliser `Program`, et ne verrait pas une route mappée dans `Program.cs` (REV-09-002).
- Des réserves mineures :
  - la liste figée peut croître sans échec (REV-09-003) ;
  - la normalisation confond les versions d'API (REV-09-004) ;
  - la clé d'idempotence ignore l'établissement actif (REV-09-005) ;
  - le `CorrelationId` se perd dans les événements produits par un consommateur (REV-09-006) ;
  - le README promet plus que le code sur le format des erreurs (REV-09-007) ;
  - `init.sh` est exposé aux fins de ligne CRLF d'un clone Windows (REV-09-008).
- Une remarque pour l'itération 12 : `FORCE ROW LEVEL SECURITY` s'applique aussi à `healthy_migrator` (REV-09-009).

**Validations rejouées par le relecteur** (Windows sans Docker, puis WSL pour l'intégration) :

- `dotnet test --filter "Category!=Integration"` : Shared (Domain 60, Application 61, Architecture 65, Infrastructure 229, Web 88), Gateway 38 et les 7 services : tous verts (détail dans « Points vérifiés sans remarque ») ;
- intégration de Shared sous WSL (copie `~/hs-rev09`, Testcontainers) : 70 verts.

**Critères d'acceptation.**

| Critère | État |
| --- | --- |
| 1. Services sous `healthy_app`, migrations sous `healthy_migrator` | Rempli (`DatabaseRoleTests`, CT-09-001 joué sous WSL, 7 `appsettings.json` et `docker-compose.full.yml`) |
| 2. Aucune lecture ni écriture ne traverse la frontière, SQL brut, pool, `DbContext` successifs | Rempli sur le contexte de test (`EstablishmentIsolationTests`, 17 tests). Remarque REV-09-009 pour les migrations de données |
| 3. Gateway D10, revérification par les services | Rempli (`EstablishmentHeaderMiddlewareTests`, `EstablishmentContextMiddlewareTests`) |
| 4. Format C11 partout, aucun message interne, Dashboard fonctionnel | Partiel : C11 rempli pour les statuts de D14 ; message d'exception renvoyé en Development (REV-09-007) ; message métier perdu dans le Dashboard (REV-09-001) |
| 5. Enveloppe v2, classification, compatibilité, doublons | Rempli (`EfCoreOutboxWriterTests`, `IntegrationEventEnvelopeCompatibilityTests`, `EventEnvelopeV2Tests`, règle 9.M.1). Réserve REV-09-006 |
| 6. Idempotence D8 sous concurrence | Rempli (`IdempotencyFilterTests`, `RedisIdempotencyStoreTests`). Réserve REV-09-005 |
| 7. Route hors contrat et hors liste : CI rouge | Partiel : vrai pour les contrôleurs, faux pour une route mappée dans `Program.cs` (REV-09-002) ; liste figée extensible (REV-09-003) |
| 8. Aucun test supprimé ou affaibli, cliquet, CI verte | Rempli pour les tests (adaptations justifiées dans la note, Tasks 4, 8 et 9, revérifiées) ; CI à constater par l'utilisateur |

**Décompte** : 0 Bloquant, 2 Majeur, 6 Mineur, 1 Remarque.

## Points

### REV-09-001 — Le Dashboard remplace le message métier des erreurs existantes par un libellé générique

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Dashboard/src/app/core/http/http-error.util.ts:66-70` ;
- `Healthy.Dashboard/public/i18n/fr.json:231-250` et `en.json` (clés `errors.common.validation`, `conflict`, `duplicate`, `invalid_operation`) ;
- `Healthy.Shared/src/Healthy.Shared.Domain/Common/Error.cs:29-62` (les fabriques sans code explicite produisent `common.*`) ;
- `Healthy.Shared/src/Healthy.Shared.Application/Cqrs/Decorators/ValidationCommandHandlerDecorator.cs:39-40`.

**Reference** : critère d'acceptation 4 (« le Dashboard reste fonctionnel ») ; plan, Task 8 ; D8 de l'itération 08 (le `detail` de l'API suit le message traduit) ; note, Task 8, décision 6
**Constat** : toutes les erreurs métier existantes passent par les fabriques sans code explicite. Elles portent donc `common.validation`, `common.conflict`, `common.duplicate` ou `common.invalid_operation`, et le message utile est dans `detail`. Ces quatre codes ont une clé `errors.common.*`. Dès que la clé existe, `httpErrorDetail` renvoie `[byCode, ...fieldErrorMessages(errors)]` et abandonne `detail`.

Scénarios concrets :

- Un formulaire de patient refusé par FluentValidation dans le pipeline CQRS renvoie un 400 `common.validation`. Son `detail` combine les messages (`'First Name' must not be empty.; …`) et il n'a pas d'extension `errors`. Avant : « Les données envoyées sont invalides. 'First Name' must not be empty. » ; après : « Les données envoyées sont invalides. » seul. L'utilisateur ne sait plus quel champ corriger.
- Un rendez-vous en chevauchement (409 `common.conflict`) ou l'annulation d'un rendez-vous terminé (400 `common.invalid_operation`) n'affichent plus leur raison.

La note justifie l'abandon du `detail` par le risque de doublon. C'est vrai pour `auth.*` et `common.route_not_found`, faux pour les codes génériques, qui ne disent rien de la cause. Le test `Given_ProblemWithCodeAndFieldErrors_…` ne couvre que le cas où `errors` est présent.

**Correction attendue** :

- Dans `httpErrorDetail`, quand le code est l'un des codes génériques des fabriques (`common.validation`, `common.conflict`, `common.duplicate`, `common.invalid_operation`, `common.forbidden`, `common.unauthenticated`), ajouter `detail` après le message traduit (sauf s'il est vide), puis les messages de champ.
- Garder le comportement actuel pour les codes spécifiques, `auth.*`, `common.route_not_found`, `common.method_not_allowed` et `common.internal`.
- Ajouter le test Vitest `Given_GenericCodeWithBusinessDetail_When_Formatted_Then_DetailFollowsTranslatedMessage` (400 `common.validation`, `detail: "'First Name' must not be empty."`, sans `errors`), avec un second cas en 409 `common.conflict`.
- Consigner la correction de la décision 6 de la Task 8 dans la note.

**Verification** : le nouveau test est vert et rouge sur le code actuel ; `npx ng test --watch=false --coverage` et `npx ng lint` restent verts, couverture au-dessus du cliquet ; volet Dashboard de CT-09-007 : un 400 de validation affiche le message du champ.
**Decision** : A corriger

### REV-09-002 — La couverture du contrat reconstruit l'hôte au lieu d'utiliser `Program` : une route mappée dans `Program.cs` échappe au test

**Gravite** : Majeur
**Emplacement** : `Healthy.Patient/tests/Healthy.Patient.Api.Tests/Contract/ContractCoverageTests.cs:25-44`, même construction dans les 6 autres `*.Api.Tests/Contract/ContractCoverageTests.cs` ; note, Task 11, décision 6
**Reference** : objectif du plan (« ne peuvent plus exposer une route absente du contrat OpenAPI ») ; D9 ; critère d'acceptation 7 ; `CLAUDE.md`, « Contrat d'abord … un test vérifie la couverture »
**Constat** : `BuildApp` recopie le contenu de `Program.cs` (`AddSharedApiDefaults`, `AddApplicationServices`, `AddInfrastructureServices`, `AddApiHealthChecks`, `UseSharedApiDefaults`) et ajoute les contrôleurs par `AddApplicationPart(typeof(Program).Assembly)`. Toute action de contrôleur est donc vue. En revanche, une route ajoutée dans `Program.cs` n'apparaît jamais dans `ExposedRoutes` et le test reste vert. Cela vaut pour `app.MapPost(...)`, pour un `MapGroup`, ou pour un appel d'extension propre au service. Scénario plausible : la notification de paiement d'un agrégateur (itérations 16 et 17) ajoutée en API minimale dans `Program.cs` de Payment sortirait sans contrat. La note reconnaît la contrainte (« les tests doivent rester alignés sur `Program.cs` »), mais aucun mécanisme ne détecte la divergence. Le test de la Gateway, lui, passe par `WebApplicationFactory<Program>` et n'a pas ce défaut.
**Correction attendue** :

- Construire l'hôte par `WebApplicationFactory<Program>`, comme `Healthy.Gateway.Tests/Contract/ContractCoverageTests.cs`. Utiliser l'environnement Development et les chaînes factices déjà employées, et retirer les `IHostedService` (processeur d'outbox, consommateurs RabbitMQ, purge) dans `ConfigureTestServices` pour ne rien démarrer qui exige Docker.
- Lire les routes par `factory.Services.GetServices<EndpointDataSource>()` (surcharge `ExposedRoutes(IEnumerable<EndpointDataSource>)` déjà prévue).
- Garder la route factice par un `IStartupFilter`, comme à la Gateway.
- Si un service ne peut pas être hébergé ainsi, consigner la raison et ajouter une règle d'architecture qui interdit `Map*` hors `UseSharedApiDefaults` (analyse Mono.Cecil des appels à `EndpointRouteBuilderExtensions.Map*` dans l'assembly Api, sur le modèle de 9.E.2).

**Verification** :

- Contrôle par mutation consigné dans la note : un `app.MapGet("/api/v1/__probe", …)` ajouté temporairement dans `Healthy.Patient.Api/Program.cs` fait échouer `Given_ExposedRoutes_When_ComparedToContractAndLegacyList_…`.
- `dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ContractCoverage"` vert pour les 7 services, sans Docker.

**Decision** : A corriger

### REV-09-003 — La liste figée peut croître : « ne peut que décroître » n'est pas vérifié

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Contracts/OpenApiContractCoverage.cs:126-144` ; les 8 `Contract/legacy-endpoints.txt`
**Reference** : D9 (« liste qui ne peut que décroître ») ; plan, Task 11 Step 2 ; `CLAUDE.md`, « Couverture du contrat »
**Constat** : `Verify` contrôle que chaque ligne est encore exposée, triée et sans doublon. Rien n'empêche d'**ajouter** une ligne. Un développeur qui expose `POST /api/patients/{}/merge` et ajoute la ligne à `legacy-endpoints.txt` obtient un test vert, sans passer par le contrat. Le contournement ne se voit qu'à la relecture du diff du fichier texte.
**Correction attendue** :

- Figer un plafond par service dans le test, par exemple `private const int LegacyEndpointCeiling = 6;` pour Patient, et l'assertion `legacy.Count.ShouldBeLessThanOrEqualTo(LegacyEndpointCeiling)`, avec un commentaire qui interdit de relever le plafond.
- Ou un plafond global dans `Healthy.Shared.Web.Tests` sur la somme des 8 listes (55 lignes).
- Décrire la règle dans `docs/RUNBOOKS.md` (section de résolution d'un `ContractCoverageTests` rouge).

**Verification** : ajouter temporairement une ligne valide à `Healthy.Patient.Api.Tests/Contract/legacy-endpoints.txt` fait échouer le test ; essai consigné dans la note.
**Decision** : A corriger

### REV-09-004 — La normalisation supprime le numéro de version : une route `/api/v2/…` est tenue pour couverte par l'opération `/api/v1/…`

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/tests/Healthy.Shared.Testing/Contracts/OpenApiContractCoverage.cs:49` et `149-150` (`^/api/v(\d+|\{\})/` remplacé par `/api/`)
**Reference** : D9 ; note, Task 11 (« Normalisation ») et limite 8
**Constat** : le segment de version est supprimé pour rapprocher `api/[controller]`, `api/v{version:apiVersion}/…` et le `/api/v1/…` du contrat. Effet de bord : un contrôleur `[ApiVersion("2.0")]` routé en dur `api/v2/patients` est normalisé en `GET /api/patients` et passe pour couvert par l'opération `v1` du contrat, alors que la v2 n'y figure pas. Le contrat de cadrage étant en `v1`, la première version 2 d'une route sortirait sans contrat.
**Correction attendue** : ne confondre que les formes **sans numéro** (`/api/…` et `/api/v{…}/…`) avec `/api/v1/…`. Une route qui porte un numéro littéral (`/api/v2/…`) garde son numéro et doit apparaître telle quelle au contrat. Ajouter à `OpenApiContractCoverageTests` le cas `Given_LiteralV2Route_When_ContractOnlyHasV1_Then_NotCovered`.
**Verification** : le nouveau cas est vert ; les 8 `ContractCoverageTests` restent verts sans modifier les listes figées.
**Decision** : A corriger

### REV-09-005 — La clé d'idempotence ignore l'établissement actif et la chaîne de requête

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Web/Idempotency/IdempotencyFilter.cs:54-55` et `141-148`
**Reference** : D8 ; DAT § 3 (établissement actif par `X-Establishment-Id`) ; `CLAUDE.md`, « Établissement actif » et « Écritures »
**Constat** : la clé est `idem:<sub>:<méthode>:<chemin>:<clé>` et l'empreinte ne porte que sur le corps. Ni l'en-tête `X-Establishment-Id` ni la chaîne de requête n'y entrent. Scénario : un utilisateur membre des établissements A et B crée un rendez-vous dans A, puis rejoue la même requête (même corps, même clé, par exemple un client qui réutilise la clé du formulaire) avec `X-Establishment-Id: B`. Il reçoit le `201` de A, avec la ressource de A, sans création dans B et sans `422`. Même effet pour deux requêtes qui ne diffèrent que par la chaîne de requête. Aucune action n'est encore annotée : le défaut n'a pas d'effet aujourd'hui, mais il précède les créations du MVP, toutes au titre d'un établissement.
**Correction attendue** :

- Inclure l'établissement actif (`IEstablishmentContext.EstablishmentId`, ou `none`) dans la clé : `idem:<sub>:<établissement>:<méthode>:<chemin>:<clé>`. Inclure `Request.QueryString` dans l'empreinte ou dans la clé.
- Mettre à jour le XML du filtre, le README, le runbook (lecture d'une clé Redis) et D8 dans la note.
- Ajouter à `IdempotencyFilterTests` `Given_SameKeyAndBody_When_OtherEstablishment_Then_NotReplayed`.

**Verification** : le nouveau test est vert et rouge sur le code actuel ; `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~Idempotency"` vert (le test Redis sous WSL).
**Decision** : A corriger

### REV-09-006 — Le `CorrelationId` de l'enveloppe est perdu pour les événements produits par un consommateur

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Outbox/EfCoreOutboxWriter.cs:46` ; `Healthy.Shared/src/Healthy.Shared.Infrastructure/CorrelationId/CorrelationIdAccessor.cs:13-19` (lecture du seul `HttpContext`) ; `docs/events/catalogue-evenements.md:133`
**Reference** : D7 (`CorrelationId` de l'enveloppe) ; catalogue § 3.2
**Constat** : `CorrelationIdAccessor` ne lit que `HttpContext.Items`. Dans un consommateur RabbitMQ, il n'y a pas de contexte HTTP : un événement produit en réaction à un autre porte `correlationId: null`, alors que l'événement reçu en avait un. Par exemple, un dossier créé par MedicalRecords sur `patient.created` produit un `medicalrecord.created` sans corrélation. La chaîne requête → `patient.created` → `medicalrecord.created` n'est plus reliable par cet identifiant. Le catalogue ne prévoit l'absence que pour un « consommateur sans identifiant ». Le même manque existe pour `EstablishmentId` (D4 renvoie le positionnement du contexte par les consommateurs à plus tard), ce qui est consigné ; la corrélation, elle, ne l'est pas.
**Correction attendue** : au choix, consigné dans la note.

- (a) Le consommateur pose la corrélation de l'événement reçu dans un porteur `AsyncLocal` lu par `CorrelationIdAccessor` en l'absence de contexte HTTP, avec un test `Given_ConsumedEventWithCorrelation_When_HandlerEnqueuesEvent_Then_SameCorrelationId`.
- (b) Inscrire la limite dans la note (« Limites restantes ») et dans le catalogue § 3.2 (« `null` pour un événement produit par un consommateur, jusqu'à l'itération X »), avec l'itération qui la lève.

**Verification** : (a) test vert ; ou (b) texte présent dans la note et dans le catalogue.
**Decision** : A corriger

### REV-09-007 — Le README promet qu'aucun message interne n'est renvoyé, alors que la pile complète tourne en Development

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Middleware/GlobalExceptionMiddleware.cs:54-65` (message et pile de l'exception en Development) ;
- `docker-compose.full.yml:11` (`ASPNETCORE_ENVIRONMENT: Development`, pile de recette et job `e2e`) ;
- `README.md:314` ;
- note, Task 4, décision 4 (« À confirmer »).

**Reference** : critère d'acceptation 4 ; D5 (« les messages d'exception internes ne doivent pas sortir de l'API ») ; `CLAUDE.md`, façon de travailler, règle 4
**Constat** :

- Le README affirme que « toute erreur HTTP … est un `application/problem+json` » et que « le message d'une erreur interne n'est jamais renvoyé ». Or, en Development, une exception non gérée renvoie `exception.Message` dans `detail`, plus le type et la pile, et la pile complète tourne en Development. Une exception Npgsql, par exemple, expose alors noms de tables et de contraintes. Le comportement est préexistant et verrouillé par deux tests ; la note le soumet à confirmation, mais aucune décision n'est consignée.
- Les 415, 429 et le 503 du disjoncteur restent sans corps (limite 5 de la note), contrairement au « toute erreur HTTP » du README.

**Correction attendue** :

- Faire trancher la décision 4 par l'utilisateur et la consigner dans la note.
- Si le comportement est conservé, corriger `README.md:314` : « hors environnement Development, où le message et la pile de l'exception sont ajoutés pour le diagnostic local » ; et pour les statuts : « 401, 403, 404 de routage, 405 ; 502 et 504 à la Gateway ; 415, 429 et le 503 du disjoncteur restent sans corps ».

**Verification** : la note porte la décision ; le README décrit le comportement constaté.
**Decision** : A corriger

### REV-09-008 — `init.sh` est livré sans `.gitattributes` : un clone Windows le reçoit en CRLF et l'initialisation de PostgreSQL échoue

**Gravite** : Mineur
**Emplacement** : `docker/postgres/init.sh` (index en LF, copie de travail en LF seulement parce qu'il a été créé après l'extraction) ; `.gitattributes` absent ; `docker-compose.yml` (montage dans `/docker-entrypoint-initdb.d`) ; note, Task 3, « Points à confirmer au point d'arrêt 1 »
**Reference** : D2 ; `CLAUDE.md`, Particularités (fins de ligne) ; risque « environnements locaux cassés par le changement de rôles »
**Constat** : `git ls-files --eol docker/` donne `i/lf w/lf` pour `init.sh`, mais `w/crlf` pour `run-migrations.sh` et les autres. Avec `core.autocrlf=true` (réglage de ce poste), un clone neuf extrait `init.sh` en CRLF. Docker Desktop monte ce fichier dans le conteneur, où `/bin/sh` lit `set -e\r` et échoue au premier démarrage : aucun rôle, aucune base, et la pile ne démarre pas. Avant l'itération, seul `init.sql` était monté, et un SQL tolère le CRLF. Le point a été soulevé au point d'arrêt 1, sans suite consignée. `run-migrations.sh` est exposé de la même façon, mais il est préexistant.
**Correction attendue** : ajouter `.gitattributes` avec `*.sh text eol=lf` (et `docker/**/*.sql text eol=lf` si l'on veut l'uniformité), renormaliser (`git add --renormalize .`) et consigner dans la note.
**Verification** : dans un clone neuf sous Windows (`core.autocrlf=true`), `git ls-files --eol docker/postgres/init.sh docker/migrations/run-migrations.sh` donne `w/lf` ; `docker compose up -d` sur volume neuf crée les deux rôles.
**Decision** : A corriger

### REV-09-009 — `FORCE ROW LEVEL SECURITY` soumet aussi `healthy_migrator` à la politique : une migration de données ne verra aucune ligne

**Gravite** : Remarque
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Establishments/EstablishmentRlsMigrationExtensions.cs:48` (`FORCE`) et XML ligne 15 ; `docs/RUNBOOKS.md` (aucune mention)
**Reference** : D2, D13 ; DAT § 3 ; risque « Superutilisateur restant … »
**Constat** : `FORCE` est voulu : le propriétaire ne contourne pas la RLS. Conséquence non documentée : `healthy_migrator`, propriétaire non superutilisateur et sans `BYPASSRLS`, exécute les migrations sans `app.establishment_id`. Un `UPDATE` de reprise de données sur une table multi-établissements, écrit dans une migration de l'itération 12 ou suivante, touche **0 ligne sans erreur**, et un `INSERT` de données de référence est refusé (`42501`). Aucune table n'est concernée aujourd'hui.
**Correction attendue** : documenter, dans le XML d'`EnableEstablishmentRls`, dans `docs/RUNBOOKS.md` et dans les limites de la note (pour l'itération 12), le procédé retenu pour les reprises de données. Par exemple : `SELECT set_config('app.establishment_id', …, true)` par établissement dans la transaction de migration, ou un rôle de maintenance `BYPASSRLS` distinct, jamais utilisé par les services.
**Verification** : le texte est présent aux trois endroits.
**Decision** : A corriger (documentation)

## Points verifies sans remarque

**Rôles PostgreSQL (Tasks 1 à 3).**

- `init.sh` refuse un mot de passe absent (`${VAR:?}`) et passe les mots de passe en variables psql.
- `init.sql` : `NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE`.
- `init-database.sql` : base et schéma possédés par `healthy_migrator`, `GRANT CONNECT` et `USAGE`, privilèges par défaut sur les tables et les séquences.
- `run-migrations.sh` : `healthy_migrator`, mot de passe obligatoire.
- Les 7 `appsettings.json` et `docker-compose.full.yml` utilisent `healthy_app`.
- `PostgreSqlFixture` crée les deux rôles.
- Le runbook n'utilise pas `REASSIGN OWNED BY postgres` et exclut à raison les séquences liées.
- Les écarts 1 à 8 de la Task 3 sont consignés.

**Erreurs C11 (Tasks 4 et 8).**

- `Error(Code, Message, Category)`, fabriques conservées, `NotFound` en snake_case, conversion implicite vers `common.internal`.
- Statut par `Category` dans `ToObjectResult`, `Forbidden` 403 et `Unauthenticated` 401 en fin d'énumération (décision validée appliquée).
- `IntegrationEventFailure` et `AppointmentCancelledIntegrationEventHandler` décident par `Category`.
- `git grep -nE "\.Code (==|!=)|Code (is|switch)" -- "*/src/*.cs"` : aucune décision sur le code.
- `ProblemDetailsEnrichmentFilter` (`IAlwaysRunResultFilter`) ajoute `correlationId`, y compris aux résultats posés par le filtre d'idempotence, et donne `code` et `category` aux `ValidationProblemDetails`.
- `UseStatusCodePages` ne réécrit jamais un corps existant.
- Gateway : 401, 404, 502 et 504 testés (`StatusCodeProblemDetailsTests`).
- Les 125 assertions passées de `Code` à `Category` gardent leur intention (échantillon relu dans Patient, Appointment, Billing).
- Les théories à codes transitoires sont réexprimées en catégories ; aucune n'est supprimée.

**Contexte d'établissement et Gateway (Tasks 5 à 7).**

- `EstablishmentContext` à `AsyncLocal`, `Use` imbriquable et restauration idempotente.
- Intercepteur enregistré dans les 7 `DependencyInjection.cs` par `AddDbContext((sp, options) => … AddInterceptors(...))`.
- Filtre EF : constante typée `TContext`, entités racines non possédées.
- Lecture du claim `establishments` tolérante aux deux formes JWT, valeur illisible sans appartenance.
- Gateway : en-tête supprimé pour une requête anonyme, 400 et 403 C11.
- `Authentication:Development:Establishments` : un UUID invalide fait échouer le démarrage.
- 9.E.1 et 9.E.2 actives dans les 8 projets d'architecture ; détection prouvée sur des types fautifs (appel direct, `async`, lambda) ; liste d'autorisation de suppression logique justifiée (écart 1 de la Task 6, limite 3).

**Enveloppe v2 (Task 9).**

- `IOutboxWriter` n'expose que `EnqueueAsync<TEvent>`, la variante à chaîne est `internal`.
- 16 gestionnaires producteurs migrés, routing keys inchangées.
- Classification D6 vérifiée par `EventClassificationRulesTests` ; attribut manquant : règle 9.M.1 rouge et exception à l'exécution.
- Énumération sérialisée en minuscules par attribut, sans toucher `IntegrationEventJson.Options`.
- Les assertions des tests de gestionnaires portent désormais sur l'événement typé, et le contrôle « aucun champ hors catalogue » est conservé (7 champs de base).

**Idempotence (Task 10).**

- Codes et catégories : `key_required` et `key_invalid` en `Validation` (400), `in_progress` en `Conflict` (409), `key_reused` en `InvalidOperation` (422, décision validée appliquée).
- Le jeton de propriété protège la fin et la libération contre un propriétaire périmé (mémoire : comparaison sous verrou ; Redis : script Lua sur `t` et `s`).
- Un échec du magasin à la fin ne perd pas la réponse.
- `IIdempotencyStore` dans `Infrastructure/Caching` (décision validée appliquée).
- Tests : rejeu, corps différent, 2 puis 10 requêtes simultanées, clé absente ou invalide, isolation entre utilisateurs, expirations, 5xx et exception ; Redis : 50 réservations simultanées et propriétaire périmé.

**Couverture du contrat (Task 11).**

- `YamlDotNet` 18.1.0 (MIT) et `Mono.Cecil` épinglés dans `Directory.Packages.props`.
- Vérification non vide (`RoutesChecked == 0` échoue), liste triée et sans doublon.
- Route factice `GET /api/v1/__contract-probe` rouge dans les 8 projets (CT-09-010).
- Gateway : routes du proxy YARP exclues par `RouteModel`.

**Documentation (Task 12).**

- `CLAUDE.md` : migration sous `healthy_migrator`, `[Idempotent]`, couverture du contrat.
- `docs/SECURITE.md` § 5, DAT § 2 (noms réels), catalogue § 3.2 et § 6.1.
- Recette CT-09-001 à 011 avec statuts.
- Note complète (écarts par tâche, limites, décision de sortie proposée).

**Langue.** Diff des commentaires ajoutés (`///`, `//`, `#`, `--`) : aucun commentaire anglais trouvé par recherche de mots anglais courants. Messages de log et d'exception en anglais.

**Validations rejouées par le relecteur** (Windows, sans Docker, `dotnet test --filter "Category!=Integration"`) :

| Solution | Résultat |
| --- | --- |
| Shared | Domain 60, Application 61, Architecture 65, Infrastructure 229, Web 88 : verts |
| Gateway | 38 verts |
| Patient | 8, 64, 39, 10, 25 : verts |
| Staff | 17, 47, 27, 10, 32 : verts |
| Billing | 19, 96, 20, 10, 20 : verts |
| Inventory | 7, 46, 25, 10, 24 : verts |
| MedicalRecords | 4, 57, 21, 10, 20 : verts |
| Appointment | 68, 114, 33, 10, 27 : verts |
| Notification | 4, 44, 7, 10, 5 : verts |

Intégration de Shared sous WSL (copie `~/hs-rev09`, Testcontainers, sans toucher aux conteneurs de l'utilisateur) : **70 verts**, 0 échec (dont `EstablishmentIsolationTests`, `DatabaseRoleTests`, `EventEnvelopeV2Tests` et les 8 tests Redis). Intégration des 7 services non rejouée : aucun fichier de leurs tests d'intégration ne change hors adaptations mécaniques (voir la note, points d'arrêt 2 à 4).
