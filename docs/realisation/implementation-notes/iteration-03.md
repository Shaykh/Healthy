# Iteration 03 - Notes de realisation

Autorisation et tests d'API : les policies d'autorisation fonctionnent dans tous les modes, le démarrage sans IdP est interdit hors Development, et chaque API est couverte par des tests qui démarrent réellement l'application sur PostgreSQL. Plan : [planning/iteration-03-autorisation-et-tests-api.md](../../../planning/iteration-03-autorisation-et-tests-api.md).

## Decisions initiales

**Référence de base** : `302d7b1` (fusion de la PR #5 `iteration/02_idempotence_consumers` dans la branche `iteration/03_autorisation_tests_api`). Elle délimite le diff à relire. Le plan, révisé le 20/11/2026 (analyse de l'itération précédente), n'est **pas encore commité** à cette date : il figure comme modification non commitée dans le dépôt.

**Référence de base du groupe 2 (tâches 4 et 5)** : `0adac27` (commit du groupe 1, `docs(auth): add security contract and red test for development auth mode`). Le diff du groupe 2 se lit contre ce commit.

Décisions du plan (voir « Choix de cadrage » du plan ; **D6 validée le 19/11/2026, D7 validée le 20/11/2026**) :

| ID | Décision | Statut | Justification |
| --- | --- | --- | --- |
| D1 | Les policies (et la fallback policy `RequireAuthenticatedUser`) ont **une seule définition**, réelle, enregistrée dans tous les modes ; les policies permissives `RequireAssertion(_ => true)` de REV-02-003 sont supprimées | Plan | Un seul chemin de code ; les règles RBAC sont les mêmes partout |
| D2 | En `Development` sans `Authority` : schéma `DevelopmentAuthenticationHandler` qui authentifie chaque requête avec les rôles de `Authentication:Development:Roles` (défaut : `admin`) ; s'applique aussi au Gateway | Plan | Les règles RBAC restent exerçables localement |
| D3 | Hors `Development`, une `Authority` vide fait **échouer le démarrage** (`InvalidOperationException`, **déjà livré** par REV-02-003 et conservé) | Plan (livré) | 3.3 : impossible de déployer une API ouverte par erreur ; pas de réécriture d'un comportement testé |
| D4 | Tests : `TestAuthenticationHandler`, rôles dans l'en-tête `X-Test-Roles` ; absence d'en-tête = 401 | Plan | Rapide et déterministe ; un test E2E avec Keycloak réel reste à l'itération 06 |
| D5 | Les tests repository sur EF InMemory sont conservés ; les comportements dépendant du SGBD sont couverts par les tests d'API sur PostgreSQL | Plan | Coût élevé, bénéfice marginal une fois les API testées |
| D6 | Policy de `NotificationsController` : nouvelle `POL-006` **`RequireStaffMember`** = admin, doctor, nurse, receptionist, billing_staff | **Validée (19/11/2026)** | Les notifications concernent des patients : accès réservé au personnel |
| D7 | `ApiFactoryBase<TProgram, TDbContext>` **remplace** les 3 fabriques de l'itération 02, qui en deviennent des dérivées | **Validée (20/11/2026)** | Un seul chemin de démarrage de l'API en test |
| D8 | Tests d'API : « cycle de vie complet des endpoints exposés » plutôt que CRUD uniforme ; les données sans endpoint de création (Notifications) sont insérées par le `DbContext` | Plan | Ne pas modifier le contrat REST pour les besoins des tests |

## Etat constaté au démarrage (hérité de REV-02-003)

Reprise de l'analyse du plan (`AuthenticationServiceExtensions.cs`, commit `9617d20`) :

| Point | État | Effet sur ce plan |
| --- | --- | --- |
| 3.1 (policies introuvables : 500) | **Corrigé de façon permissive** : en Development sans `Authority`, les 5 policies sont enregistrées en `RequireAssertion(_ => true)` | Le test rouge initial (GET `/api/invoices` : 500) serait vert d'emblée. Le défaut restant est que **les règles RBAC ne sont pas exerçables** sans Keycloak : nouveau test rouge CT-03-007 (Task 3) |
| 3.3 (garde hors Development) | **Fait** : `InvalidOperationException` au démarrage ; `IHostEnvironment` déjà passé par `AddSharedApiDefaults` et le Gateway | D3 conservée avec l'exception existante ; pas d'`AuthenticationOptionsValidator` |
| 3.2 (`[Authorize]` nu sur `NotificationsController`) | Non traité | D6 inchangée |

Restent à livrer : D1, D2, D6. Autres constats : les projets `IntegrationTests` de Billing, MedicalRecords et Notification existent (itération 02) avec leur fabrique, en `Development` sans `Authority`, base migrée avant le démarrage de l'hôte, déjà dans le job `integration` de `ci.yml` ; seuls ces 3 services exposent `public partial class Program` ; les endpoints réels ne suivent pas tous le modèle CRUD (Task 6) ; le Gateway appelle aussi `AddKeycloakJwtAuthentication` ; le Dashboard reflète les policies dans `policies.ts` ; `Microsoft.AspNetCore.Mvc.Testing` est une référence morte dans 4 projets `*.Api.Tests` ; les réserves de l'itération 02 (démarrage en `Production` sans `Authority` vérifié seulement par tests unitaires) sont couvertes par CT-03-005.

## Baseline de tests unitaires (20/11/2026, base `302d7b1`)

`foreach … dotnet test <solution> --filter "Category!=Integration"` sur les 9 solutions (hors `healthy.slnx` et E2E), **avant** toute modification de code : **946 tests, 0 échec, 0 ignoré**.

| Solution | Total |
| --- | --- |
| Shared | 200 (51 Domain / 28 Application / 107 Infrastructure / 14 Web) |
| Appointment | 208 (68 Domain / 83 Application / 33 Infrastructure / 24 Api) |
| Billing | 101 (8 Domain / 61 Application / 15 Infrastructure / 17 Api) |
| Inventory | 87 (7 / 34 / 25 / 21) |
| MedicalRecords | 87 (4 / 45 / 21 / 17) |
| Notification | 47 (4 / 34 / 7 / 2) |
| Patient | 114 (8 / 50 / 34 / 22) |
| Staff | 91 (17 / 35 / 22 / 17) |
| Gateway | 11 |
| **Total** | **946** |

Cohérent avec les « 946 tests unitaires verts » consignés à la clôture de l'itération 02. **La baseline de référence pour cette itération est 946** ; le nombre de tests unitaires ne doit pas baisser, sauf justification écrite.

**Conditions d'exécution** : la baseline a été lancée sur une **copie du dépôt** (hors `bin`, `obj`, `.git`), à l'état exact de la base `302d7b1` (seuls le plan modifié et des documents non commités y figuraient, aucun code), parce que des processus de l'utilisateur (`dotnet run` d'Appointment, Patient et Staff) verrouillaient les DLL du dépôt et faisaient échouer la construction d'Appointment. Ces processus n'ont pas été arrêtés.

## Avancement Task 1

Livré le 20/11/2026 :

- cette note ;
- section « Iteration 03 - Autorisation et tests d'API » dans [docs/realisation/README.md](../README.md) (contrats : `docs/SECURITE.md`, README § RBAC, realm Keycloak, `AuthenticationServiceExtensions`, `Policies`) et ligne 03 « En cours » du tableau de statut ;
- statut 03 « En cours » dans [planning/README.md](../../../planning/README.md).

## Avancement Task 2

Livré le 20/11/2026 (Step 1 et Step 3 ; Step 2 : matrice validée par l'utilisateur le 20/11/2026, voir « Décisions de l'utilisateur ») :

- [docs/SECURITE.md](../../SECURITE.md) : rôles, catalogue `POL-001` à `POL-006`, matrice 7 ressources × 6 rôles + anonyme, endpoints réels par ressource, endpoints anonymes, modes d'authentification. La matrice reflète les policies actuelles du code plus `RequireStaffMember` (D6), marquée « introduite par l'itération 03 ». Le rôle `user` n'ouvre aucune ressource ;
- [cahier de recette](../recette/iteration-03.md) : CT-03-001 à CT-03-007 (état initial « à exécuter » ; état courant dans le cahier), pas-à-pas Keycloak de CT-03-006 ;
- [matrice de traçabilité](../recette/matrice-tracabilite.md) : section itération 03 (3.1, 3.2, 3.3, 5.B.2, 5.B.3).

### Ecarts et constats de la Task 2

1. **Rôles du realm** : les 6 rôles de `realm-healthy.json` (`user`, `admin`, `doctor`, `nurse`, `receptionist`, `billing_staff`) correspondent exactement à `Roles.cs` : aucun écart. Le realm ne contient aucun utilisateur ni rôle composite (`"users": []`) : CT-03-006 impose de créer l'utilisateur de recette.
2. **README § RBAC** : les 6 lignes de policies du README correspondent au code. Notifications n'y figure pas (le contrôleur n'a que `[Authorize]`) ; mise à jour prévue à la Task 7, Step 3.
3. **`POL-001` (`RequireAdmin`) et `POL-002` (`RequireDoctorOrNurse`)** ne sont utilisées par aucun contrôleur. Elles sont documentées comme « disponibles ». `POL-002` exclut `admin`.
4. **`/health` de la Gateway** : `MapHealthChecks("/health", …)` dans `Healthy.Gateway/src/Healthy.Gateway/Program.cs` ne porte pas `AllowAnonymous`, contrairement aux 7 API (`ApiDefaultsExtensions`). Avec Keycloak, la fallback policy s'y applique donc, alors que le README annonce `/health` anonyme. Non corrigé (hors Task 3) ; consigné dans `SECURITE.md` § 4 pour la Task 4, Step 5.
5. **Politique de repli actuelle** : elle n'est enregistrée que dans la branche Keycloak (hors Development sans `Authority`, voir le code). La D1 la généralise.

## Avancement Task 3

Livré le 20/11/2026 : `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/AuthorizationModeTests.cs` (`[Trait("Category", "Integration")]`, `[Collection("Integration")]`), avec :

- `Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` (CT-03-001) ;
- `Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403` (CT-03-007), avec `Authentication:Development:Roles=receptionist` passé par `factory.WithWebHostBuilder(b => b.UseSetting(...))`.

Aucun code de production n'est modifié. `ApiFactoryBase` et `TestAuthenticationHandler` ne sont pas créés (Task 5).

### Mise en oeuvre

Le test réutilise `BillingApiFactory` (environnement `Development`, pas d'`Authority`, `RateLimiting:Disabled`, consommateur RabbitMQ démarré), les fixtures `PostgreSqlFixture` et `RabbitMqFixture` de `Healthy.Shared.Testing`, une base neuve créée par `CreateDatabaseAsync("billing_authz_it")` et migrée par `PostgreSqlFixture.MigrateAsync<BillingDbContext>` **avant** le démarrage de l'hôte, et un exchange unique de `MessagingTestNames.Create()` (jamais `healthy.exchange`). `BillingScenario` n'est pas utilisé : il n'expose pas de client HTTP et sa fabrique est privée ; une petite classe imbriquée (`ApiHost`) assure le démarrage et la libération de la fabrique. Écart mineur : les files fixes du service (`billing.appointment.*`) ne sont pas purgées à la fin ; `BillingScenario.StartAsync` les purge au début de chaque scénario, et l'exchange du test est unique.

### Sorties (WSL, 20/11/2026)

`wsl bash -lc 'rsync -a --delete --exclude bin --exclude obj … ~/hs-it/'` puis `dotnet test tests/Healthy.Billing.IntegrationTests --filter "FullyQualifiedName~AuthorizationModeTests"` :

- CT-03-001 `Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200` : **vert** (test de non-régression : 3.1 est déjà corrigé par REV-02-003, de façon permissive) ;
- CT-03-007 `Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403` : **rouge**, comme attendu :

```text
Failed Healthy.Billing.IntegrationTests.Api.AuthorizationModeTests.Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403 [2 s]
  Error Message:
   Shouldly.ShouldAssertException : response.StatusCode
    should be
HttpStatusCode.Forbidden
    but was
HttpStatusCode.OK

Additional Info:
    {"items":[],"page":1,"pageSize":20,"totalCount":0,"totalPages":0,"hasNextPage":false,"hasPreviousPage":false}
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, Duration: 2 s - Healthy.Billing.IntegrationTests.dll (net10.0)
```

Statut 200 au lieu de 403 : les policies permissives `RequireAssertion(_ => true)` acceptent tout et le paramètre `Authentication:Development:Roles` n'est pas encore lu. C'est le rouge qui justifie D1 et D2 (Task 4).

Ensemble du projet `Healthy.Billing.IntegrationTests` (`--filter "Category=Integration"`) : **7 tests, 6 verts, 1 rouge (CT-03-007)** ; les 5 tests de l'itération 02 (`AppointmentCompletedIdempotencyTests`, `CreateInvoiceConcurrencyTests`) restent verts : aucune régression.

## Points à valider par l'utilisateur au point d'arrêt 1

Voir le compte rendu de la livraison : matrice de `docs/SECURITE.md` (cellules, rôle `user`, `RequireStaffMember`), écart `/health` de la Gateway, absence d'utilisateur dans le realm.

Validée par l'utilisateur le 20/11/2026 : la matrice de `docs/SECURITE.md` (voir « Décisions de l'utilisateur » ci-dessous). Poussée de la branche (REV-03-006) : décidée le 20/11/2026, voir ci-dessous.

## Décisions de l'utilisateur (20/11/2026)

- **Matrice validée** : la matrice de `docs/SECURITE.md` est validée telle quelle (Task 2, Step 2 cochée dans le plan). `SECURITE.md` porte le statut « validée le 20/11/2026 ».
- **`/health` de la Gateway** : il sera corrigé à la Task 4, Step 5 (rendu anonyme, avec un test du Gateway). **Écart au périmètre** : le plan exclut « l'autorisation à la Gateway » ; cette correction ponctuelle (`AllowAnonymous` sur `/health`) est une exception décidée par l'utilisateur, sans autre autorisation à la Gateway.
- **Poussée de la branche (REV-03-006)** : commit local du groupe 1, **pas de push** tant que la Task 4 n'a pas rendu CT-03-007 vert ; le test n'est jamais marqué `Skip`.
- **Points mineurs de la revue 2** (REV-03-007 à REV-03-010) : corrigés directement par l'orchestrateur, sans troisième tour de revue.

## Traitement de la revue 1 (groupe 1)

Revue : [iteration-03-g1-revue-1.md](../revues/iteration-03-g1-revue-1.md), 6 points retenus. Documents uniquement : aucun code de production ni de test modifié.

- **REV-03-001 (majeur)** : décision consignée, sans code. `ApiFactoryBase` (Task 5, Step 1) exposera `protected virtual bool UseTestAuthentication => true`. Les fabriques dérivées gardent `true` ; `AuthorizationModeTests` passera par une fabrique Billing qui la met à `false`, pour continuer à exercer le schéma `Development` réel (D2). Après la Task 5 : aucun en-tête `X-Test-Roles` dans `AuthorizationModeTests`, CT-03-001 et CT-03-007 verts sous WSL, et un test témoin (policies permissives remises temporairement, CT-03-007 redevient rouge) à consigner ici. `ApiFactoryBase` et la fabrique ne sont pas créés dans ce groupe (Task 5).
- **REV-03-002** : `SECURITE.md` § 3 et § 5 complétés. Format de `Authentication:Development:Roles` : chaîne séparée par des virgules, espaces ignorés, défaut `admin` si absente ou vide ; variable d'environnement `Authentication__Development__Roles`. La colonne « Anonyme » ne s'applique pas au mode Development (toute requête y est authentifiée). CT-03-007 (`receptionist`, valeur simple) reste compatible. Les tests unitaires du format (un rôle, plusieurs rôles avec espaces, clé absente ou vide → `admin`) sont inscrits à la Task 4, Step 4 (REV-03-009).
- **REV-03-003** : `SECURITE.md` corrigé selon le constat :
  - § 2 : `/health` des API, `/health` de la Gateway (après la Task 4, Step 5) et Swagger des API échappent à la politique de repli ;
  - § 3 : la Gateway authentifie (politique de repli) mais n'applique pas le RBAC, vérifié par les API ;
  - § 4 : Swagger des API (Development, anonyme, middleware avant l'authentification) et Swagger et `/swagger/docs/{clusterId}.json` de la Gateway (soumis à la politique de repli) ajoutés ; `/health` de la Gateway annoncé anonyme à la Task 4, Step 5 (décision de l'utilisateur du 20/11/2026, voir l'écart au périmètre ci-dessus) ;
  - l'exposition anonyme de Swagger des API (Development uniquement) est constatée et décrite, non modifiée.
- **REV-03-004** : cahier de recette : statut de campagne « en cours », CT-03-001 « Vert (20/11/2026, non-régression) », CT-03-007 « Rouge attendu (20/11/2026), correctif Task 4 ». Matrice de traçabilité : `NotificationsAuthorizationTests` (convention `<Ressource>AuthorizationTests`).
- **REV-03-005** : `planning/README.md`, ligne 03 : dépendances « 00, 01, 02 ». Diagramme mermaid (`I02 --> I03`) et note de parallélisation alignés ensuite (REV-03-008).
- **REV-03-006** : décision de l'utilisateur (20/11/2026) : commit local du groupe 1, pas de push tant que la Task 4 n'a pas rendu CT-03-007 vert (sinon le job `integration` de la CI est rouge). Le test ne sera **jamais** marqué `Skip`, ce qui masquerait le rouge.

## Traitement de la revue 2 (groupe 1)

Revue : [iteration-03-g1-revue-2.md](../revues/iteration-03-g1-revue-2.md), 4 points mineurs, corrigés par l'orchestrateur sur décision de l'utilisateur (pas de troisième tour) :

- **REV-03-007** : statuts « matrice à valider » mis à jour dans `docs/realisation/README.md` et dans cette note.
- **REV-03-008** : `planning/README.md` : `I02 --> I03` dans le diagramme ; seule 04 reste parallélisable avec 01-02.
- **REV-03-009** : tests du format de `Authentication:Development:Roles` ajoutés à la Task 4, Step 4 du plan.
- **REV-03-010** : `SECURITE.md` § 4 : Swagger UI du Gateway (Development uniquement) et `/swagger/docs/{clusterId}.json` (tous environnements) distingués ; 401 seulement avec Keycloak.

## Avancement Task 4

Livré le 20/11/2026 (groupe 2, base `0adac27`).

- **D1** : `AuthenticationServiceExtensions.AddHealthyAuthorizationPolicies()` enregistre la politique de repli `RequireAuthenticatedUser` et les 6 policies réelles (`RequireAdmin`, `RequireDoctorOrNurse`, `RequireBillingStaff`, `RequireReceptionistOrAbove`, `RequireMedicalRecords`, `RequireStaffMember`) ; elle est appelée dans les deux branches. Les policies permissives `RequireAssertion(_ => true)` sont supprimées. `Policies.RequireStaffMember` ajoutée.
- **D2** : `Authentication/DevelopmentAuthenticationHandler.cs` (+ `DevelopmentAuthenticationOptions`), schéma `Development`, schéma par défaut en Development sans `Authority`. Rôles lus dans `Authentication:Development:Roles` (chaîne séparée par des virgules, espaces et éléments vides ignorés, `admin` si absente, vide ou sans rôle) ; claims `ClaimTypes.Role` et nom `development-user`. La lecture se fait à la résolution des options (donc après les `UseSetting` des fabriques de test). La garde hors Development (D3) est inchangée (tests existants inchangés).
- **D6** : `[Authorize(Policy = Policies.RequireStaffMember)]` sur `NotificationsController`. Dashboard : `RequireStaffMember` ajoutée à `policies.ts` (`Policies` et `POLICY_REQUIRED_ROLES`). **Aucune route de notifications n'existe dans le Dashboard** (`app.routes.ts` : patients, staff) : aucune garde créée, comme convenu.
- **Gateway** (Step 5) : `MapHealthChecks("/health", …)` porte `.AllowAnonymous()` (écart au périmètre décidé par l'utilisateur le 20/11/2026, voir « Décisions de l'utilisateur ») ; `public partial class Program;` ajouté (commentaire XML en français) ; `Microsoft.AspNetCore.Mvc.Testing` 10.0.6 (même version que les autres projets) ajouté à `Healthy.Gateway.Tests`. Nouveaux tests `Authentication/GatewayAuthenticationTests` : avec une `Authority` factice (`http://keycloak.invalid/…`), `GET /health` ne renvoie ni 401 ni 403 ; Development sans `Authority` : le Gateway démarre et `/health` répond sans 401 ni 500 ; Production sans `Authority` : `InvalidOperationException`. Témoin : sans `.AllowAnonymous()`, le test « Authority configurée » devient rouge (vérifié, puis rétabli).

### Tests unitaires du Step 4 (rouge puis vert)

Tests écrits **avant** l'implémentation, dans `AuthenticationServiceExtensionsTests` (seule la constante `Policies.RequireStaffMember` existait, pour que le fichier compile). Avant implémentation : **36 tests dans la classe, 28 rouges, 8 verts**. Messages typiques : « No authenticationScheme was specified, and there was no DefaultAuthenticateScheme found », « No policy found: RequireStaffMember », « fallback should not be null ». Après implémentation : 36 verts.

Ajoutés : identité de développement et refus de l'anonyme ; politique de repli en Development ; une ligne par rôle de la matrice (`admin`, `doctor`, `nurse`, `receptionist`, `billing_staff`, `user`) sur les 6 policies ; `RequireStaffMember` en mode Keycloak ; format de `Authentication:Development:Roles` (un rôle, plusieurs avec espaces, éléments vides, absent, vide, espaces seuls, virgule seule) ; clé absente ; schéma `Bearer` conservé quand une `Authority` est fournie en Development.

**Adaptation justifiée (règle 5 de CLAUDE.md)** : `Given_NoAuthorityInDevelopment_When_EvaluatingPolicies_Then_AnonymousUserIsAllowed` n'est pas supprimé mais renommé et réécrit en `Given_NoAuthorityInDevelopment_When_EvaluatingPolicies_Then_AnonymousUserIsDeniedAndDevelopmentIdentityIsUsed`. Son assertion (un anonyme est autorisé par les 5 policies) décrivait les policies permissives de REV-02-003, supprimées par D1. Le test vérifie désormais l'inverse (anonyme refusé) et que l'identité de développement (rôle configuré) est évaluée par les policies réelles.

### Validations (Step 6)

- `Healthy.Shared` : 223 tests unitaires verts (51 Domain, 28 Application, 130 Infrastructure, 14 Web) ; `Healthy.Gateway` : 14 verts (11 + 3).
- WSL : CT-03-001 et CT-03-007 **verts** ; `Healthy.Shared.Infrastructure.IntegrationTests` : 38 verts.
- **Témoin REV-03-001** : sur la copie WSL, `RequireBillingStaff` remise temporairement en `RequireAssertion(_ => true)` : CT-03-007 redevient **rouge** (200 au lieu de 403), les deux autres tests de `AuthorizationModeTests` restent verts ; copie resynchronisée ensuite (le dépôt n'a jamais contenu la modification).
- **Total des 9 solutions : 972 tests unitaires, 0 échec** (baseline 946 : +26 = +23 Shared.Infrastructure, +3 Gateway ; aucun test supprimé). Détail : Shared 223, Appointment 208, Billing 101, Inventory 87, MedicalRecords 87, Notification 47, Patient 114, Staff 91, Gateway 14.
- **Conditions d'exécution** : les processus `dotnet run` de l'utilisateur (Appointment, Patient, Staff) verrouillent les DLL des API sous Windows (MSB3021) ; ils n'ont pas été arrêtés. Les solutions Shared, Billing, Gateway, Inventory, MedicalRecords et Notification ont tourné sous Windows ; **Appointment, Patient et Staff sous WSL** (copie `~/hs-it` synchronisée avec le dépôt), mêmes filtres, mêmes totaux que la baseline (208, 114, 91).
- **Dashboard** : `node_modules` absent du dépôt ; exécuté sur une **copie** (`npm ci` dans le dossier temporaire de session, dépôt non touché) : `npm run build` OK (avertissement de budget du bundle initial, 1.17 MB pour 1.10 MB, sans lien avec ce changement) et `ng test --watch=false --browsers=ChromeHeadless` : 2 tests verts. Aucun test existant ne couvre `policies.ts`.

## Avancement Task 5

Livré le 20/11/2026 (groupe 2).

- `Healthy.Shared.Testing` : références ajoutées `Microsoft.AspNetCore.Mvc.Testing` **10.0.6** (même version que les projets IntegrationTests existants) et `ProjectReference` vers `Healthy.Shared.Infrastructure` (types des hosted services, framework ASP.NET Core). Fichiers `Web/TestAuthenticationHandler.cs`, `Web/ApiFactoryBase.cs`, `Web/HttpClientExtensions.cs`.
- **`TestAuthenticationHandler`** (schéma `Test`, en-tête `X-Test-Roles`) : sans en-tête `NoResult` (401 par le challenge) ; avec l'en-tête, utilisateur authentifié avec les rôles (virgules, espaces ignorés). `HttpClientExtensions.WithRoles(params string[])` positionne l'en-tête ; **précision** : elle lève `ArgumentException` sans rôle, car un en-tête vide n'est pas transmis de façon fiable (constaté : 401 au lieu de 403). Un utilisateur authentifié sans droit se représente par `Roles.User`.
- **`ApiFactoryBase<TProgram, TDbContext>`** :
  - **Migration** : méthode publique `MigrateDatabaseAsync()` (idempotente, `Lazy<Task>`, `PostgreSqlFixture.MigrateAsync<TDbContext>`) **et** appel automatique dans `CreateHost`, juste avant la création du premier hôte. Justification : la fabrique est la seule à connaître le moment du démarrage (le consommateur démarre avec l'hôte) ; `CreateHost` étant synchrone, l'appel est bloquant (acceptable en test) ; les scénarios qui migrent eux-mêmes par `PostgreSqlFixture.MigrateAsync` avant de créer la fabrique (`BillingScenario`, etc.) restent inchangés, la seconde migration étant sans effet. Le `DbContext` est construit par `Activator.CreateInstance(typeof(TDbContext), options)` (les DbContext des services ont un constructeur à options seules).
  - **Authentification** : propriété `protected virtual bool UseTestAuthentication => true` ; en `ConfigureTestServices`, `AddAuthentication(options => Default{,Authenticate,Challenge,Forbid}Scheme = "Test")` plus `AddScheme<…, TestAuthenticationHandler>`, appliqué après le bloc de l'application. Propriété `HostEnvironmentName` (défaut `Development`) surchargeable (CT-03-005).
  - **Hosted services** : vérification dans le code : `AddOutboxProcessor` et `AddIntegrationEventConsumer` (dont la purge `ProcessedMessagePurgeHostedService`) enregistrent leurs services **sans condition** sur `ConnectionStrings:RabbitMQ`. La fabrique les retire donc (descripteurs `IHostedService` dont `ImplementationType` est l'un des trois) quand aucune chaîne RabbitMQ n'est passée à la fabrique (le paramètre du constructeur décide seul ; voir « Traitement de la revue 1 (groupe 2) »). Test : `Given_NoBrokerConnectionString_When_Starting_Then_MessagingHostedServicesAreRemoved`.
  - Injecte `ConnectionStrings:DefaultConnection`, `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` quand fournis (exchange unique de `MessagingTestNames` ; défaut 1.9 : l'itération 01 est passée), `RateLimiting:Disabled=true`.
- **Step 2** : `BillingApiFactory`, `MedicalRecordsApiFactory`, `NotificationApiFactory` dérivent de `ApiFactoryBase` (constructeur et usages inchangés ; `BillingApiFactory` n'est plus scellée). Tests de consommateurs inchangés. WSL : Billing.IntegrationTests **17 verts** (21 après la revue 1 du groupe 2), MedicalRecords.IntegrationTests **4 verts**, Notification.IntegrationTests **10 verts**.
- **Step 3** : `BillingRealAuthenticationApiFactory` (`UseTestAuthentication => false`, environnement paramétrable) ; `AuthorizationModeTests` l'utilise (aucun `X-Test-Roles`) et gagne CT-03-005 `Given_ProductionWithoutAuthority_When_Starting_Then_Throws` (le démarrage lève `InvalidOperationException` dont le message cite `Authentication:Authority`). CT-03-001, CT-03-005 et CT-03-007 **verts** sous WSL.
- **Tests du kit** : `Healthy.Billing.IntegrationTests/Api/TestAuthenticationKitTests.cs` (401 sans en-tête ; 200 / 403 selon les rôles, multi-rôles, dernier `WithRoles` gagnant ; `WithRoles()` sans rôle lève ; retrait des hosted services). **Placement** : aucun projet de tests existant n'embarque une API réelle sans en créer un ; Billing.IntegrationTests est utilisé, comme prévu.

### Ecarts et constats

1. `WithRoles()` sans rôle lève une exception (voir ci-dessus).
2. Fins de ligne : fichiers modifiés conservés en CRLF, nouveaux fichiers écrits en CRLF.

## Traitement de la revue 1 (groupe 2)

Revue `docs/realisation/revues/iteration-03-g2-revue-1.md` (5 points mineurs, tous corrigés le 20/11/2026).

- **REV-03-011** : `ApiFactoryBase` décide du retrait des hosted services de messagerie sur le **seul** paramètre `rabbitConnectionString` (null ou vide : retrait) ; la lecture du descripteur `IConfiguration` (inopérante, `ImplementationInstance` valant `null`) est supprimée. XML de la classe et ligne « Hosted services » de la note alignés. Contre-épreuve ajoutée : `Given_BrokerConnectionString_When_Starting_Then_MessagingHostedServicesArePresent` (avec courtier et exchange uniques, les trois services sont présents ; faisable, car les tests de consommateurs démarrent déjà un consommateur réel sur le même courtier de test). Test vert d'emblée (le comportement réel était déjà correct ; seuls le code mort et la documentation étaient erronés).
- **REV-03-012** : le constructeur valide `exchange` (champ initialisé par `ValidateExchange`) : si `rabbitConnectionString` est renseignée, un `exchange` vide ou égal à `healthy.exchange` lève une `ArgumentException`. Test `Given_BrokerWithoutUniqueExchange_When_CreatingFactory_Then_Throws` (2 cas). **Rouge constaté avant implémentation : 2 échecs sur 2 cas**, puis vert.
- **REV-03-013** : `AuthenticationServiceExtensions.cs` : paramètre `environment` corrigé (plus de « mode permissif »), deux `<summary>` traduits en français, ligne vide ajoutée avant `AddHealthyAuthorizationPolicies`.
- **REV-03-014** : `docs/SECURITE.md` lignes 3, 35, 42 et 99 reformulées pour l'état livré (`RequireStaffMember` appliquée, policies permissives supprimées).
- **REV-03-015** : test `Given_AuthorityConfigured_When_UsingTestScheme_Then_RolesHeaderDrivesAuthorization` (Authority factice `http://keycloak.invalid/realms/healthy`, `RequireHttpsMetadata=false`) : sans en-tête 401, `billing_staff` 200, `receptionist` 403 sur `/api/invoices`. Vert d'emblée (propriété déjà vraie, désormais démontrée). Témoin de rouge rejoué par le relecteur (revue 2) sur une copie jetable : remplacement de schéma neutralisé, le test échoue (`billing_staff` : 401 au lieu de 200), la branche JWT Bearer s'exécute ; le kit est donc indispensable. Le témoin initialement proposé (retrait de `DefaultAuthenticateScheme`/`DefaultChallengeScheme`) n'aurait pas fait rougir le test, `DefaultScheme = Test` servant de repli.

Écart : aucun au document de revue.

**Validations après correction** : Shared 223, Gateway 14 (Windows) ; intégration WSL : Billing **21** (17 + 4 tests du kit), MedicalRecords 4, Notification 10.

**Échec ponctuel d'un test de concurrence (itération 02).** `CreateInvoiceConcurrencyTests.Given_ConcurrentCreationsForSameAppointment_When_Creating_Then_SingleInvoiceNoExceptionAndLosersGetDuplicate` a échoué une fois (premier passage Billing, exécuté en même temps que les tests Windows), puis est passé au vert sans modification. Le relecteur l'a relancé 5 fois seul et 3 fois en 3 processus parallèles : 8 sur 8 verts. Cause non imputable au groupe 2 (le test passe par MediatR sans HTTP ni authentification ; la seconde migration de `CreateHost` est vide et précède l'hôte). Hypothèse : sensibilité préexistante à la charge (connexions PostgreSQL). **Limite restante** : à surveiller en CI.

## Traitement de la revue 2 (groupe 2)

Revue : [iteration-03-g2-revue-2.md](../revues/iteration-03-g2-revue-2.md), 2 points mineurs corrigés par l'orchestrateur (pas de troisième tour) :

- **REV-03-016** : compteur Billing (21), échec ponctuel du test de concurrence et témoin de REV-03-015 consignés ci-dessus.
- **REV-03-017** : ligne vide ajoutée avant la classe imbriquée de `TestAuthenticationKitTests.cs`.

## Avancement Task 6 (partie A : Billing, Patient, Staff, Inventory)

Base du groupe 3 : `d74be17` (groupes 1 et 2 commités). Partie A de la Task 6 réalisée le 20/11/2026 ; MedicalRecords, Appointment et Notification font l'objet de la partie B. Les Steps 1 à 4 du plan restent donc non cochés (partie A seulement) ; l'étape 5 n'est pas traitée.

**Approche commune.**
- Pour les tests d'API, chaque projet utilise une fabrique dérivée de `ApiFactoryBase` **sans courtier** (`rabbitConnectionString` vide, exchange vide) : l'outbox, le consommateur et la purge sont retirés de l'hôte. Le cycle de vie peut écrire dans l'outbox sans publication, ce qui est acceptable.
- Un hôte jetable `<S>ApiHost.StartAsync(postgres, roles)` (dans `Infrastructure/`) crée une base neuve, démarre l'API et renvoie un client `WithRoles(...)` (anonyme si aucun rôle). Une base et un hôte par test : simple et isolé, au prix de quelques secondes par test.
- Kit de test (`Healthy.Shared.Testing`) et fixtures **inchangés**.
- Chaque `<Ressource>AuthorizationTests` contient deux `[Theory]` de 6 rôles (GET liste, POST) et deux `[Fact]` anonymes (401), soit 14 tests ; les statuts attendus viennent de la matrice de `docs/SECURITE.md` (POL-003 pour Invoices, POL-004 pour les trois autres).
- Chaque `<Ressource>ApiTests` contient le scénario de cycle de vie, un `[Theory]` sur les bornes de pagination (`pageSize` 1 et 100 acceptés ; 0 et 101 rejetés ; `page=0` rejeté), un 404 sur `id` inconnu en `application/problem+json` et un 400 sur requête invalide.
- Pour Patient, Staff et Inventory : projet `Healthy.<S>.IntegrationTests` créé sur le modèle de Billing (mêmes paquets et versions, références vers l'API du service et `Healthy.Shared.Testing`, collection `Integration`), ajouté au `.slnx` du service ; `public partial class Program;` ajouté (commentaire XML en français) à `Program.cs` de l'API ; une étape par projet ajoutée au job `integration` de `.github/workflows/ci.yml` (modèle Billing, `--logger "trx;LogFileName=<S>.IntegrationTests.trx"`). Le commentaire « Future integration projects » est conservé tant que la partie B (Appointment, MedicalRecords, Notification) n'est pas faite : Step 4 non coché.
- Fins de ligne : nouveaux fichiers en CRLF ; les `.slnx` des trois services étaient en LF dans le dépôt et le restent.

### Billing (23 tests ajoutés, 44 au total dans le projet)

`InvoicesApiTests` (9) et `InvoicesAuthorizationTests` (14). Fabrique sans courtier : `BillingNoBrokerApiFactory` (`BillingApiFactory` existe déjà avec courtier pour les tests de consommateurs et du kit).
- **Écart 1 (plan : recherche)** : `GET /api/invoices` n'expose **pas** de recherche textuelle, mais les filtres `patientId` et `status` ; le test de liste exerce ces filtres.
- **Écart 2 (défaut de production, test rouge connu)** : `DeleteInvoiceCommandHandler` n'appelle jamais `IUnitOfWork.SaveChangesAsync` (`repository.DeleteAsync` ne fait que marquer l'entité) : `DELETE` répond **204 mais la suppression logique n'est pas persistée** ; la lecture suivante renvoie 200. Le test `Given_DeletedInvoice_When_GetById_Then_404ProblemJson` exprime le comportement attendu par le plan et **est rouge**. Le scénario de cycle de vie s'arrête au 204 pour rester vert. Code de production non modifié.
- Pagination : le validateur de `GetInvoicesQuery` borne `page >= 1` et `pageSize` de 1 à 100 ; hors bornes : 400 `application/problem+json`.
- WSL : **43 verts, 1 rouge** (le test ci-dessus). Tests unitaires de la solution Billing verts (8, 61, 17, 15).

### Patient (24 tests ajoutés)

`PatientsApiTests` (10) et `PatientsAuthorizationTests` (14). Cycle de vie : POST 201 + `Location`, GET 200, liste paginée avec `search` (insensible à la casse, sur nom, prénom, numéro, e-mail), PUT 200, PATCH `last-activity` 200, DELETE 204, GET 404 `problem+json` : **vert**. Mise à jour : 200 avec corps (pas 204).
- **Écart (défaut de production, test rouge connu)** : `UpdateLastActivityDateCommandHandler` n'appelle jamais `SaveChangesAsync` (`repository.UpdateAsync` ne fait que `Update` sur le contexte) : le PATCH répond 200 avec la nouvelle date mais **elle n'est pas enregistrée**. Test `Given_PatchedLastActivity_When_GetPatient_Then_DateIsPersisted` rouge.
- WSL : **23 verts, 1 rouge**. Tests unitaires de la solution Patient verts (8, 50, 34, 22).

### Staff (22 tests ajoutés)

`StaffApiTests` (8) et `StaffAuthorizationTests` (14). Liste : `search`, `staffType`, `role`.
- **Blocage (défaut de production)** : les migrations `20260217170000_AddServiceAndSpecialties`, `20260217180000_AddSchedule` et `20260217190000_DepartmentRepresentsService` n'ont **ni fichier `.Designer.cs` ni attributs `[DbContext]` / `[Migration]`** : EF Core ne les découvre pas et `Migrate()` ne les applique pas. Le schéma réel n'a donc pas les colonnes du modèle (`column s.Schedule does not exist`, SQLSTATE 42703) : toute création ou lecture de membre du personnel échoue en 500 (une base créée par `dotnet ef database update` serait dans le même état). Les tests ne sont donc pas exécutables au vert sans corriger la production, ce qui est hors du périmètre confié.
- **Contre-épreuve** : sur une copie jetable sous WSL (hors dépôt), avec les deux attributs ajoutés à ces 3 migrations, les **22 tests passent** ; les tests sont donc corrects et la cause est bien celle-ci. Rien n'a été modifié dans le dépôt.
- Résultat sous WSL sur le dépôt tel quel : **10 verts, 12 rouges** (verts : les cas 403 et 401 de la matrice, qui échouent avant d'atteindre la base, et le 400 de validation ; rouges : tout ce qui lit ou écrit la table `Staff`). Tests unitaires de la solution Staff verts (17, 35, 22, 17).

### Inventory (24 tests ajoutés)

`ItemsApiTests` (10) et `ItemsAuthorizationTests` (14). Liste : `search` et `category`. Cycle de vie : POST 201 + `Location`, GET 200, liste, PUT 200, PATCH `quantity` 200 (corps avec la quantité ajustée et `isLowStock`), DELETE 204, GET 404 `problem+json` : **vert**.
- **Écart (défaut de production, test rouge connu)** : `AdjustItemQuantityCommandHandler` n'appelle jamais `SaveChangesAsync` : le PATCH répond 200 avec la quantité ajustée, **non enregistrée**. Test `Given_AdjustedQuantity_When_GetItem_Then_QuantityIsPersisted` rouge.
- WSL : **23 verts, 1 rouge**.

### Constats transverses

1. Les quatre services valident la pagination (400 `problem+json` hors bornes) : aucun écart au plan.
2. Les trois défauts de non-persistance ont la même cause : un gestionnaire de commande qui s'appuie sur le repository sans appeler l'unit of work. À corriger (test rouge d'abord, déjà écrit) avant clôture de la Task 6 ; à arbitrer par l'utilisateur.
3. `CreateInvoiceConcurrencyTests` (itération 02) a de nouveau échoué une fois sur le premier passage Billing, puis est passé au vert à chaque relance (3 relances isolées et le passage complet suivant) : même sensibilité à la charge que celle consignée à la revue 1 du groupe 2.
4. Le support de test passe par l'API réelle sans courtier : aucune publication d'événement n'est exercée par ces tests (couverte par les tests de consommateurs).

## Avancement Task 6 (partie B : D9, MedicalRecords, Appointment, Notification)

Partie B réalisée le 20/11/2026, sur la base du groupe 3 (`d74be17`, rien de commité). Steps 2 à 6 du plan cochés ; **Step 1 laissé non coché** : le cycle de vie d'Appointments n'est pas entièrement vert (création, report et notes en défaut de production) et celui de MedicalRecords s'arrête à la suppression (défaut de production). Ces défauts sont **hors D9** : tests rouges isolés, code de production non modifié, décision de l'utilisateur attendue.

### D9 : corrections (Step 6)

**Les 3 gestionnaires** : `IUnitOfWork` injecté et `SaveChangesAsync` appelé après le repository, comme `UpdateInvoiceCommandHandler`, `UpdatePatientCommandHandler`, etc. Chaque correctif est précédé d'un test unitaire écrit **avant** (rouge constaté, puis vert) ; le test rouge est écrit pour compiler contre l'ancien constructeur (le gestionnaire est construit par réflexion, avec le repository et l'unit of work simulés), puis ramené à une construction directe une fois le constructeur modifié.

| Gestionnaire | Test unitaire (`*.Application.Tests`) | Rouge constaté avant correction |
| --- | --- | --- |
| `DeleteInvoiceCommandHandler` (Billing) | `GivenExistingInvoice_WhenHandling_ThenSaveChangesIsCalled` | échec : `Expected invocation on the mock once, but was 0 times` (`SaveChangesAsync`) |
| `UpdateLastActivityDateCommandHandler` (Patient) | `GivenExistingPatient_WhenHandling_ThenSaveChangesIsCalled` | même échec |
| `AdjustItemQuantityCommandHandler` (Inventory) | `GivenValidDelta_WhenHandling_ThenSaveChangesIsCalled` | même échec |

Les tests unitaires existants de ces trois gestionnaires ont seulement été adaptés au nouveau constructeur (aucun supprimé, aucune assertion affaiblie). Après correction, les tests d'API rouges de la partie A passent au vert : `Given_PatchedLastActivity_When_GetPatient_Then_DateIsPersisted` (Patient 24/24), `Given_AdjustedQuantity_When_GetItem_Then_QuantityIsPersisted` (Inventory 24/24) et `Given_DeletedInvoice_When_GetById_Then_404ProblemJson` (Billing). Les commentaires « test rouge connu » de ces trois tests deviennent « non-régression D9 ». Dans `DeleteInvoiceCommandHandler`, un échec du repository est renvoyé avant l'enregistrement.

**Cycle de vie Billing** : la vérification « lecture après suppression : 404 en `application/problem+json` » est rétablie dans le scénario ; le test isolé `Given_DeletedInvoice_When_GetById_Then_404ProblemJson` est **conservé** (devenu redondant, non supprimé).

**Migrations Staff** : `[DbContext(typeof(StaffDbContext))]` et `[Migration("<id>")]` ajoutés (avec les deux `using` nécessaires) aux trois migrations `20260217170000_AddServiceAndSpecialties`, `20260217180000_AddSchedule` et `20260217190000_DepartmentRepresentsService`. Vérifications : les **22 tests Staff passent sous WSL sur base neuve** (12 rouges sur 22 avant : partie A) ; `dotnet ef migrations has-pending-model-changes` (outil `dotnet ef` 10.0.12 disponible sous Windows) : « No changes have been made to the model since the last migration ». Procédure pour une base existante : [docs/RUNBOOKS.md](../../RUNBOOKS.md), section « Itération 03 : migrations Staff jamais découvertes par EF Core ».

### Recensement : gestionnaires de commande qui ne persistent pas (hors D9, non corrigés)

Méthode : pour les 7 services, tous les `*Handler.cs` de l'application (commandes, gestionnaires d'événements d'intégration et de domaine) ; critère : appel de repository qui modifie l'état (`AddAsync`, `UpdateAsync`, `DeleteAsync`, `AddWithCodeGenerationAsync`) sans `SaveChangesAsync` **ni directement ni par le repository**. Dans Patient, Staff, Inventory, Billing, MedicalRecords et Appointment, aucun repository n'enregistre lui-même (recherche de `SaveChanges` dans `Persistence/Repositories` : aucun résultat) ; Notification enregistre dans le repository. Les gestionnaires d'événements d'intégration de Billing et MedicalRecords passent par MediatR vers des commandes qui enregistrent.

| Service | Gestionnaire | Preuve |
| --- | --- | --- |
| Appointment | `UpdateAppointmentNotesCommandHandler` | `Commands/UpdateAppointmentNotes/UpdateAppointmentNotesCommandHandler.cs:25` (`repository.UpdateAsync`, aucun `IUnitOfWork`) ; `Persistence/Repositories/AppointmentRepository.cs:134-139` (`UpdateAsync` ne fait que `_context.Appointments.Update`). Test rouge : `Given_CreatedAppointment_When_UpdateNotes_Then_NotesArePersisted` |
| MedicalRecords | `DeleteMedicalRecordCommandHandler` | `Commands/DeleteMedicalRecord/DeleteMedicalRecordCommandHandler.cs:16` (`repository.DeleteAsync`, aucun `IUnitOfWork`) ; `Persistence/Repositories/MedicalRecordRepository.cs:120-130` (`DeleteAsync` : `record.Delete()` puis `Update`, sans sauvegarde). Test rouge : `Given_DeletedRecord_When_GetById_Then_404ProblemJson` |

Écartés avec preuve : Notification `MarkNotificationAsReadCommandHandler.cs:22` et les 8 gestionnaires d'événements d'intégration (`repository.AddAsync`) : `NotificationRepository.cs:107` et `:127` appellent `SaveChangesAsync` (mécanisme équivalent). Patient, Staff, Inventory, Billing : plus aucun cas après D9.

### Défaut de production supplémentaire (hors D9, signalé, non corrigé) : création et report de rendez-vous

`AppointmentRepository.HasOverlappingAppointmentAsync` (`AppointmentRepository.cs:122`, `a.Status.Value != "Cancelled" && …`) filtre sur `Status.Value`, propriété d'un objet valeur converti en chaîne par `HasConversion` : **EF Core ne sait pas traduire l'expression**. `POST /api/appointments` et `PUT /api/appointments/{id}/reschedule` répondent donc **500** sur PostgreSQL (`Error checking for overlapping appointments: The LINQ expression … could not be translated`). Les tests unitaires et d'infrastructure existants ne l'avaient pas détecté. Tests rouges isolés : `Given_ValidRequest_When_CreateAppointment_Then_201Created`, `Given_OverlappingSlotForSameStaff_When_CreateAppointment_Then_409ProblemJson`, `Given_CreatedAppointment_When_Reschedule_Then_200WithNewSlot`.

### MedicalRecords (23 tests ajoutés, 27 au total dans le projet)

`MedicalRecordsApiTests` (9) et `MedicalRecordsAuthorizationTests` (14, POL-005 : admin, doctor, nurse accordés ; receptionist, billing_staff, user refusés ; anonyme 401). Fabrique sans courtier `MedicalRecordsNoBrokerApiFactory` + `MedicalRecordsApiHost` (la fabrique avec courtier `MedicalRecordsApiFactory` est conservée pour les tests de consommateurs). Lecture testée : `GET /patient/{patientId}` (pas de liste) ; écriture : POST.
- Cycle de vie vert : POST 201 + `Location`, GET par `id`, GET par patient (pagination et filtre `recordType`), PUT 200 (relecture), DELETE 204.
- **Test rouge connu** (défaut hors D9, voir le recensement) : lecture après suppression, 200 au lieu de 404.
- Pagination : `pageSize` 1 et 100 acceptés ; 0, 101 et `page=0` rejetés (400 `problem+json`). 404 sur `id` inconnu, 400 sur titre vide.

### Appointment (25 tests ajoutés, projet créé)

Projet `Healthy.Appointment/tests/Healthy.Appointment.IntegrationTests/` (modèle de la partie A), `public partial class Program;` ajouté à `Program.cs`, projet ajouté à `Healthy.Appointment.slnx` et au job `integration` de `ci.yml` (Step 4). `AppointmentsAuthorizationTests` (14) et `AppointmentsApiTests` (11).
- **Dépendances** : la création d'un rendez-vous **ne dépend d'aucun autre service** (aucun `HttpClient` ni appel vers Patient ou Staff dans l'application et l'infrastructure ; `PatientId` et `StaffId` sont de simples identifiants) : aucun substitut n'a été nécessaire.
- **Écart au plan** : l'API n'ayant ni liste ni suppression, la lecture de la matrice est `GET /patient/{id}`. À cause du défaut de création (500), les rendez-vous des scénarios sont **insérés par le `DbContext`** (`AppointmentApiHost.SeedAppointmentAsync`) ; le test de droits en écriture vérifie, pour les rôles autorisés, « ni 401 ni 403 » au lieu de 201 (403 pour les autres), faute de pouvoir observer un 201 ; le 201 est l'objet du test rouge de création.
- Verts : lectures par `id`, `patient/{id}`, `staff/{id}` et `date-range` ; `confirm` puis `complete` ; `cancel` (motif relu) ; `confirm` puis `no-show` ; transitions invalides (`complete` sur un rendez-vous planifié, `confirm` sur un rendez-vous annulé) : 400 `problem+json` ; 404 sur `id` inconnu ; 400 sur date passée.
- **4 tests rouges connus** (défauts hors D9) : création (500), chevauchement (500 au lieu de 409), report (500), notes non persistées.

### Notification (23 tests ajoutés, 33 au total dans le projet)

`NotificationsApiTests` (9) et `NotificationsAuthorizationTests` (14, POL-006 : les cinq rôles du personnel acceptés, `user` refusé, anonyme 401). Fabrique sans courtier `NotificationNoBrokerApiFactory` + `NotificationApiHost.SeedAsync` : données insérées par le `DbContext` (D8). Lecture testée : `GET /api/notifications?targetId=…` ; écriture : `PATCH /{id}/read` (204 pour les rôles autorisés).
- Scénario : lecture par `id` (non lue), liste paginée (la plus récente d'abord, `totalCount`), filtre `type`, PATCH `read`, relecture (`readAt` renseigné), filtre `unreadOnly`.
- `targetId` est **obligatoire** pour la liste (400 sans lui) : précision au plan (« liste paginée »), sans conséquence ; 404 `problem+json` sur `id` inconnu (GET et PATCH) ; pagination bornée comme les autres services.

### Step 4 (CI) et Step 5

- `ci.yml` : étape Appointment ajoutée au job `integration` ; le commentaire « Future integration projects » est **supprimé** (les 7 projets `IntegrationTests` sont désormais exécutés).
- Step 5 : `Microsoft.AspNetCore.Mvc.Testing` retiré des projets `*.Api.Tests` d'Appointment, Inventory, MedicalRecords et Patient après vérification par recherche qu'aucun usage (`WebApplicationFactory`, `Mvc.Testing`, `CreateClient`, `TestHost`) n'existe dans ces projets.

### Validations de la partie B

- **Unitaires (9 solutions, sous WSL)** : **975, 0 échec** (972 + 3 tests D9). Shared 223, Appointment 208, Billing 102, Inventory 88, MedicalRecords 87, Notification 47, Patient 115, Staff 91, Gateway 14.
- **Intégration (WSL, base neuve par test, les 7 projets)** :

| Service | Total | Verts | Rouges |
| --- | --- | --- | --- |
| Billing | 44 | 44 | 0 (`CreateInvoiceConcurrencyTests` a échoué au premier passage, voir ci-dessous, puis vert) |
| Patient | 24 | 24 | 0 |
| Staff | 22 | 22 | 0 |
| Inventory | 24 | 24 | 0 |
| MedicalRecords | 27 | 26 | 1 (suppression non persistée) |
| Appointment | 25 | 21 | 4 (création, chevauchement, report, notes) |
| Notification | 33 | 33 | 0 |
| **Total** | **199** | **194** | **5 (tests rouges connus, défauts hors D9)** |

- **Test de concurrence Billing (itération 02)** : `CreateInvoiceConcurrencyTests.Given_ConcurrentCreationsForSameAppointment_…` a de nouveau échoué une fois au premier passage complet suivant une construction à froid, puis passé au vert 3 fois isolé et dans le passage complet suivant (44/44). Même sensibilité à la charge que celle consignée à la revue 1 du groupe 2 ; troisième occurrence, **à surveiller en CI** (ce test n'a pas été modifié).
- Les 5 tests rouges attendent une décision de l'utilisateur : ils échoueront en CI tant que les défauts de production ne sont pas corrigés (à arbitrer : correction dans l'itération ou réserve).


## Avancement Task 6, Step 7 (D9 étendue)

Réalisé le 20/11/2026, sur la base du groupe 3 (`d74be17`, rien de commité). Décision D9 étendue (validée le 20/11/2026). Step 7 et Step 1 de la Task 6 cochés : tous les cycles de vie sont verts.

### Défaut 1 : `UpdateAppointmentNotesCommandHandler` (Appointment) et `DeleteMedicalRecordCommandHandler` (MedicalRecords)

- **Rouge constaté** : `GivenValidAppointment_WhenUpdatingNotes_ThenSaveChangesIsCalled` et `GivenExistingRecord_WhenHandling_ThenSaveChangesIsCalled` (`*.Application.Tests`). Écrits d'abord pour compiler contre l'ancien constructeur (gestionnaire construit par `Activator.CreateInstance` avec l'unit of work simulé, comme au Step 6) : `MissingMethodException : Constructor … not found`. Tests d'API rouges de la partie B : notes non persistées et lecture après suppression en 200.
- **Correctif** : `IUnitOfWork` injecté, `SaveChangesAsync` appelé après le repository (comme les gestionnaires voisins). `DeleteMedicalRecordCommandHandler` renvoie l'échec du repository avant l'enregistrement. Tests existants adaptés au nouveau constructeur (mock `IUnitOfWork`), aucun supprimé ni affaibli ; les deux tests rouges ramenés à la construction directe.
- **Vert** : tests unitaires (Appointment Application 84, MedicalRecords Application 46) ; `Given_CreatedAppointment_When_UpdateNotes_Then_NotesArePersisted` et `Given_DeletedRecord_When_GetById_Then_404ProblemJson`. Le cycle de vie MedicalRecords vérifie désormais le 404 en `application/problem+json` après la suppression (le test isolé est conservé).

### Défaut 2 : `AppointmentRepository.HasOverlappingAppointmentAsync` (filtre sur `Status.Value`)

- **Test écrit d'abord** : `AppointmentRepositoryPostgreSqlTests` (`Healthy.Appointment.IntegrationTests/Infrastructure`, PostgreSQL sous Testcontainers, base migrée neuve par test, `[Trait("Category","Integration")]`, `[Collection("Integration")]`). Cas : `Scheduled` et `Confirmed` sur le même créneau comptent comme chevauchement ; `Cancelled` et `NoShow` non ; autre membre du personnel, créneau adjacent (fin = début) et exclusion par identifiant : pas de chevauchement.
- **Rouge constaté** : 7 tests sur 7 en échec, `The LINQ expression … .Where(a => a.Status.Value != "Cancelled" && a.Status.Value != "NoShow") could not be translated`. Le fournisseur InMemory des tests d'infrastructure existants évalue côté client, d'où l'absence de détection.
- **Choix du correctif** : `a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow`. Les instances statiques `Cancelled` et `NoShow` existent (`AppointmentStatus`, `record` scellé, constructeur privé, un singleton par valeur) ; EF Core paramètre la constante et lui applique le `ValueConverter` de la propriété `Status`, la comparaison se traduit donc en SQL sur la colonne chaîne (vérifié par les tests PostgreSQL : verts). Les conditions `StaffId.Value` et `AppointmentTime.StartTime/EndTime` étaient déjà traduites (types détenus par `OwnsOne`, pas des propriétés converties) ; le message d'erreur ne mettait en cause que le filtre `Status` ; les tests de chevauchement, d'adjacence et d'exclusion le confirment.
- **Vert** : les 7 tests de repository, puis les tests d'API `Given_ValidRequest_When_CreateAppointment_Then_201Created`, `Given_OverlappingSlotForSameStaff_When_CreateAppointment_Then_409ProblemJson` et `Given_CreatedAppointment_When_Reschedule_Then_200WithNewSlot`.

### Défaut 3 (découvert en passant les tests d'API au vert, même chemin) : bornes d'année en `DateTimeKind.Unspecified`

La création par l'API répondait toujours 500 après le correctif 2 : `Error adding appointment with code generation: Cannot write DateTime with Kind=Unspecified to PostgreSQL type 'timestamp with time zone'`. `AddWithCodeGenerationAsync` et `GetAppointmentCountByStaffAndYearAsync` construisaient les bornes de l'année par `new DateTime(year, 1, 1)` (nature `Unspecified`), refusée par Npgsql pour un `timestamptz`. Ce défaut n'est pas listé dans la décision D9 étendue, mais il bloque le critère de sortie (création en 201) ; **correction minimale ajoutée, à signaler à l'utilisateur** : bornes en `DateTimeKind.Utc`.
- **Rouge constaté d'abord** : `Given_ExistingAppointmentInYear_When_AddingWithCodeGeneration_Then_CodeNumberIsNextInYear` et `Given_AppointmentsInYear_When_CountingByStaffAndYear_Then_ReturnsCount` (même fichier de tests) en échec avec le message ci-dessus ; **vert** après correctif (2 tests, soit 9 au total dans la classe).

### Tests d'API Appointment

- Les scénarios qui contournaient la création (`SeedAppointmentAsync`) passent par `POST /api/appointments` (helper `CreateViaApiAsync` : cycle de vie, chevauchement 409, report, notes, annulation, no-show, transitions invalides). Aucun scénario n'exige un état inatteignable par l'API : `SeedAppointmentAsync` et ses `using` devenus inutiles ont été retirés d'`AppointmentApiHost` (écart : le plan permettait de le garder). Les tests `Given_SeededAppointment_…` sont renommés `Given_CreatedAppointment_…` (revue 1 du groupe 3, REV-03-023) ; les commentaires « test rouge connu » deviennent « non-régression D9 étendue ».
- Matrice des droits : le POST asserte de nouveau **201** pour admin, doctor, nurse et receptionist (403 pour billing_staff et user) ; le test est renommé `Given_Role_When_PostAppointment_Then_StatusMatchesMatrix`.

### Recensement : requêtes LINQ sur `.Value` d'une propriété convertie par `HasConversion` (non corrigées)

Méthode : les propriétés converties sont celles qui utilisent `HasConversion` dans les configurations EF des 7 services (hors migrations), puis recherche, dans tous les dépôts et le code d'infrastructure, des expressions de requête qui les utilisent.
- Propriétés converties : `Appointment.Status` (chaîne, `AppointmentConfiguration.cs:70`), `Invoice.Status` (enum vers `int`, `InvoiceConfiguration.cs:29`), `Staff.StaffType` (enum vers `int`, `StaffConfiguration.cs:38`), `Staff.SpecialtiesData` et `Staff.ScheduleData` (JSON, `StaffConfiguration.cs:53` et `:63`).
- **Cas du motif défectueux restant : aucun.** Le seul cas était `AppointmentRepository.cs:122` (corrigé, désormais `:123`).
- Cas examinés et écartés : `InvoiceRepository.cs:90` et `:120` (`i.Status == status.Value`) et `StaffRepository.cs:73` et `:111` (`s.StaffType == staffType.Value`) : le `.Value` porte sur un paramètre `Nullable<enum>` (évalué côté client), la propriété convertie est comparée directement, donc traduisible (tests d'API de liste Billing et Staff verts). `SpecialtiesData` et `ScheduleData` ne sont filtrés dans aucune requête. `PatientId.Value` et `StaffId.Value` d'Appointment (`AppointmentRepository.cs:39, 56, 93, 111, 175`) portent sur des types détenus (`OwnsOne`), traduits correctement (confirmé par le message d'erreur et les tests). Les autres `.Value` de dépôts (`Id != x.Value`) portent sur des `Guid?`.
- Défaut voisin recherché (`new DateTime(` non UTC dans les requêtes) : seuls les deux emplacements d'Appointment corrigés (défaut 3).

### Validations

- **Intégration (WSL, les 7 projets, `--filter "Category=Integration"`)** : Billing 44, Patient 24, Staff 22, Inventory 24, MedicalRecords 27, Appointment 34 (25 + 9), Notification 33 : **208 tests, 208 verts, 0 rouge** (199 + 9). `CreateInvoiceConcurrencyTests` n'a pas échoué à ce passage.
- **Unitaires (9 solutions, `--filter "Category!=Integration"`, WSL)** : Shared 223, Appointment 209, Billing 102, Inventory 88, MedicalRecords 88, Notification 47, Patient 115, Staff 91, Gateway 14 : **977 tests, 0 échec** (975 + 2 tests D9 étendue ; aucun supprimé).
- Code de production touché : `UpdateAppointmentNotesCommandHandler`, `DeleteMedicalRecordCommandHandler` et `AppointmentRepository`.

## Avancement Task 7 (Steps 1, 3 et 4)

Réalisé le 20/11/2026 sur la base du groupe 3 (`d74be17`, rien de commité). Le **Step 2 (CT-03-006, recette manuelle avec Keycloak) n'est pas joué** : il revient à l'utilisateur.

### Step 1 : validation finale (WSL, copie `~/hs-it` resynchronisée avec `rsync -a --delete --exclude bin --exclude obj`)

- **Unitaires** (9 solutions, `--filter "Category!=Integration"`) : Shared 223, Appointment 209, Billing 102, Inventory 88, MedicalRecords 88, Notification 47, Patient 115, Staff 91, Gateway 14 : **977 tests, 0 échec** (identique au dernier total de la Task 6).
- **Intégration** (8 projets, `--filter "Category=Integration"`) : Billing 44, Patient 24, Staff 22, Inventory 24, MedicalRecords 27, Appointment 34, Notification 33 : **208 tests, 208 verts** ; `Healthy.Shared.Infrastructure.IntegrationTests` : **38 tests, 38 verts**. `CreateInvoiceConcurrencyTests` n'a pas échoué à ce passage.
- Conditions d'exécution : tout sous WSL (les `dotnet run` de l'utilisateur verrouillent les DLL d'Appointment, Patient et Staff sous Windows ; aucun processus arrêté).

### Step 3 : README (en anglais, comme le reste du fichier)

- Section « Authorization (RBAC) » : rôles issus du jeton ou, en Development sans `Authority`, de `Authentication:Development:Roles` ; renvoi vers `docs/SECURITE.md` ; ligne Notifications (`/api/notifications`, `RequireStaffMember`, 5 rôles du personnel) ; rôle `user` sans accès aux ressources.
- Mode Development (§ « Quick start » et § « Enable auth in production ») : plus « authentication off » mais une identité de développement (rôles `Authentication:Development:Roles`, `admin` par défaut), mêmes policies ; hors Development, échec du démarrage sans `Authority`.
- Gateway : `/health` anonyme. Section Tests : mention des projets `Healthy.<Service>.IntegrationTests` des 7 services (Docker requis).
- La traduction complète reste prévue à l'itération 08 (8.3.7 « mode auth désactivée » est revalidé sur le fond par ce Step ; le statut du plan de travail n'a pas été modifié).

### Step 4 : statuts et traçabilité

`docs/PLAN_DE_TRAVAIL.md` (3.1, 3.2, 3.3 « ✅ » ; 5.B.2 et 5.B.3 « ✅ tests verts en local (itération 03), CI à constater » ; chantier 3 « 🟡 » dans la table de synthèse ; critères d'acceptation du chantier 3 cochés pour ce que les tests prouvent, **CT-03-006 laissé non coché** ; note sous 5.B.3 sur les défauts de production corrigés), matrice de traçabilité et cahier de recette (CT-03-001 à 005 et 007 verts, **CT-03-006 « à jouer »**), `planning/README.md` et `docs/realisation/README.md` (statut « 🟡 tests verts ; recette manuelle CT-03-006 à jouer »).

### Écart signalé à l'utilisateur : bornes d'année UTC

`AppointmentRepository` (`AddWithCodeGenerationAsync` et `GetAppointmentCountByStaffAndYearAsync`) construisait les bornes de l'année en `DateTimeKind.Unspecified`, refusées par Npgsql pour un `timestamptz` (création de rendez-vous en 500). **Ce défaut n'était pas dans la liste de la décision D9 étendue** : il a été corrigé au Step 7 de la Task 6 (bornes en UTC, voir « Défaut 3 »), parce qu'il bloquait les tests d'API de création. Il est présenté ici comme un écart à D9 étendue, à valider par l'utilisateur à la relecture.

## État constaté à la clôture de l'implémentation

| Point | État |
| --- | --- |
| 3.1 (policies dans tous les modes, identité de développement) | Livré (D1, D2) ; CT-03-001 et CT-03-007 verts |
| 3.2 (`NotificationsController`) | Livré (D6, `RequireStaffMember`) ; matrice couverte, CT-03-003 et CT-03-004 verts |
| 3.3 (garde hors Development) | Livré (REV-02-003, conservé) ; CT-03-005 vert via la fabrique d'API |
| 5.B.2 (cycle de vie des endpoints sur PostgreSQL) | Livré pour les 7 services ; tests verts en local, CI à constater |
| 5.B.3 (matrice 200 / 401 / 403) | Livré pour les 7 services ; tests verts en local, CI à constater |
| Gateway | `/health` anonyme (Task 4, Step 5, écart au périmètre consigné) |
| CI | Les 4 nouveaux projets d'intégration sont dans le job `integration` de `ci.yml` ; **résultat non constaté** (aucune PR ouverte) |
| CT-03-006 | **À jouer** (Keycloak réel) ; joué OK le 01/12/2026 (voir « Rattrapage de CT-03-006 » ci-dessous) |

Défauts de production corrigés par cette itération (D9, D9 étendue) : `SaveChangesAsync` manquant dans 5 gestionnaires (Billing, Patient, Inventory, Appointment, MedicalRecords), 3 migrations Staff sans attributs, filtre `Status.Value` non traduisible et bornes d'année `Unspecified` dans `AppointmentRepository`.

## Limites restantes

- **CT-03-006 à jouer** (levée le 01/12/2026 : joué OK) : seul cas manuel ; la validation d'un jeton Keycloak réel et le parcours Dashboard ne sont prouvés par aucun test automatisé (les tests d'API injectent une identité de test, D4).
- **`CreateInvoiceConcurrencyTests`** (itération 02) : échecs ponctuels à froid, constatés 3 fois au cours de l'itération ; à surveiller en CI. Il n'a pas échoué lors de la validation finale.
- **Bornes UTC d'Appointment** : défaut hors liste corrigé au Step 7 de la Task 6, présenté comme écart à la décision D9 étendue (voir ci-dessus).
- **Swagger des API anonyme en Development** : `UseSwagger` et `UseSwaggerUI` sont placés avant l'authentification (`docs/SECURITE.md` § 4) ; sans conséquence tant qu'il est limité à Development, à revoir si ce n'est plus le cas.
- **`RequireStaffMember` non utilisée par le Dashboard** : la policy miroir existe dans `policies.ts`, mais aucune route du Dashboard ne l'emploie.
- **Migrations Staff** : l'ajout de `[DbContext]` et `[Migration]` change ce que `Migrate()` applique ; l'effet sur les bases existantes est décrit dans `docs/RUNBOOKS.md` (à lire avant de déployer sur une base déjà modifiée à la main).
- **Tests repository EF InMemory conservés (D5)** : ils évaluent les requêtes côté client et n'avaient pas détecté le défaut `Status.Value` ; les comportements dépendant du SGBD sont couverts par les tests PostgreSQL (`AppointmentRepositoryPostgreSqlTests`, tests d'API), pas par une migration générale des tests repository.
- **CI** : non constatée à ce jour ; aucune PR ouverte.
- Gestionnaires de commande sans persistance : recensement du Step 6 soldé (les deux derniers cas corrigés au Step 7), aucun cas restant.

## Traitement de la revue 1 (groupe 3)

Revue : `docs/realisation/revues/iteration-03-g3-revue-1.md` (REV-03-018 à REV-03-023, tous retenus).

- **REV-03-018 (majeur)** : après chaque mise à jour des cycles de vie, relecture de la ressource par `GET` : `PUT` d'Invoices (`amount` = 200), Patients (`firstName`), Staff (`firstName` et `department`), Items (`name` et `quantity` = 60) et report d'Appointments (`startTime`). Les notes d'Appointments et le `PUT` de MedicalRecords relisaient déjà. Toutes les relectures sont **vertes** : aucun nouveau défaut de production. Mutations rejouées sur une copie jetable WSL (supprimée ensuite) : sans `SaveChangesAsync` dans `UpdateInvoiceCommandHandler`, `InvoicesApiTests` donne **1 rouge sur 9** (le cycle de vie) ; sans `SaveChangesAsync` dans `RescheduleAppointmentCommandHandler`, `Given_CreatedAppointment_When_Reschedule_Then_200WithNewSlot` est rouge. Le défaut est donc désormais détecté.
- **REV-03-019 (majeur)** : le paragraphe « Défauts de production révélés et corrigés… » de `docs/PLAN_DE_TRAVAIL.md` est déplacé après la ligne 5.B.8 ; le tableau 5.B (5.B.1 à 5.B.8) est de nouveau continu. Contenu inchangé, fins de ligne CRLF conservées.
- **REV-03-020** : test `GivenRepositoryDeleteFails_WhenHandling_ThenReturnsFailureAndDoesNotSave` ajouté dans `DeleteInvoiceCommandHandlerTests` et `DeleteMedicalRecordCommandHandlerTests` (échec renvoyé, `SaveChangesAsync` jamais appelé). Billing Application 63 (solution : 103), MedicalRecords Application 47 (solution : 89).
- **REV-03-021** : `ICollectionFixture<RabbitMqFixture>` retiré des `IntegrationCollection` de Patient, Staff, Inventory et Appointment, commentaire XML corrigé (PostgreSQL seul, API sans courtier). Aucun test de ces projets n'utilise `RabbitMqFixture` ni `MessagingTestNames` : rien à conserver. Les 4 projets restent verts (24, 22, 24, 34).
- **REV-03-022** : statut 5.B.1 de `PLAN_DE_TRAVAIL.md` passé à « tests verts en local (… migrations EF des 7 services appliquées par `ApiFactoryBase`), CI à constater » ; condition 1 de la décision de sortie : « Tâches 1 à 7 réalisées (Step 2 de la Task 7 à jouer), revue du groupe 3 en cours », état « En cours » (à mettre à jour à la clôture de la revue).
- **REV-03-023** : tests `Given_SeededAppointment_When_RunningLifecycle_…`, `…_When_Reschedule_…` et `…_When_UpdateNotes_…` renommés `Given_CreatedAppointment_…` (noms cités dans la note et la matrice mis à jour) ; classe `AppointmentRepositoryOverlapTests` renommée `AppointmentRepositoryPostgreSqlTests` (fichier renommé, XML élargi à la numérotation annuelle) ; phrase du README sur Swagger alignée sur `docs/SECURITE.md` § 4. Le cahier de recette ne citait aucun de ces noms ; la matrice de traçabilité est mise à jour.

**Totaux (WSL, `rsync -a --delete --exclude bin --exclude obj`)** : intégration **208 verts** (Billing 44, Patient 24, Staff 22, Inventory 24, MedicalRecords 27, Appointment 34, Notification 33), 0 échec ; unitaires Billing 103 et MedicalRecords 89, 0 échec (les autres solutions ne sont pas touchées par ce traitement). Aucun écart au document.

## Traitement de la revue 2 (groupe 3)

Revue : [iteration-03-g3-revue-2.md](../revues/iteration-03-g3-revue-2.md). Les 6 points du tour 1 sont confirmés corrigés (mutations rejouées sur `UpdatePatientCommandHandler` et `UpdateItemCommandHandler` : cycles de vie rouges). Deux points mineurs de la note, corrigés par l'orchestrateur (pas de troisième tour) :

- **REV-03-024** : ancien nom `Given_SeededAppointment_…` rétabli dans la phrase de renommage (Task 6, Step 7).
- **REV-03-025** : totaux et décision de sortie mis à jour.

**Totaux de la contre-revue (WSL)** : unitaires des 9 solutions **979, 0 échec** (Shared 223, Appointment 209, Billing 103, Inventory 88, MedicalRecords 89, Notification 47, Patient 115, Staff 91, Gateway 14 ; 977 + 2 tests REV-03-020) ; intégration **208 verts** sur les 7 services (Shared.Infrastructure.IntegrationTests : 38 verts à la Task 7, non touché depuis).

## Correctif hors plan : course de création de facture (test intermittent)

Constat en recette locale (23/11/2026) : `CreateInvoiceConcurrencyTests.Given_ConcurrentCreationsForSameAppointment_When_Creating_Then_SingleInvoiceNoExceptionAndLosersGetDuplicate` est rouge par intermittence (1 sur 44 dans `Healthy.Billing.IntegrationTests`) : un perdant reçoit autre chose que `Duplicate`.

Cause : dans `CreateInvoiceCommandHandler`, un perdant peut lire le prochain numéro de facture avant que le gagnant n'enregistre, puis voir ce numéro pris au pré-contrôle `ExistsByInvoiceNumberAsync`. Le gestionnaire renvoyait alors `Conflict` sans rejouer le pré-contrôle par clé métier. Le `catch` de `UniqueConstraintViolationException` le rejouait déjà ; ce chemin-là ne le faisait pas. Le défaut date de l'itération 02 (D9) : il est révélé par le minutage, pas introduit par l'itération 03.

Correctif :

- test rouge d'abord : `GivenInvoiceNumberTakenByWinnerForSameAppointment_WhenHandling_ThenReturnsDuplicate` dans `CreateInvoiceCommandHandlerTests` (rouge : `Conflict` au lieu de `Duplicate`) ;
- quand le numéro est déjà pris, le gestionnaire rejoue `AppointmentAlreadyInvoicedAsync` : `Duplicate` si le rendez-vous est déjà facturé, sinon `Conflict` comme avant (`GivenInvoiceNumberAlreadyExists_WhenHandling_ThenReturnsConflict` reste vert).

Validations : unitaires Billing **104 verts** (Application 64) ; intégration Billing sous WSL **44 verts**, puis le test de concurrence rejoué 5 fois, toujours vert.

## Cahier de recette : pas-à-pas de CT-03-006 réécrit

Constat (23/11/2026) : le pas-à-pas de CT-03-006 ne suffisait pas pour exécuter le cas. Il ne mentionnait ni la mise à jour des bases, ni le profil `https` des services (sans lui, la Gateway renvoie 502), ni la persistance des variables `Authentication__*` dans le terminal (après la recette, la Gateway relancée dans ce terminal renvoyait 401 à toute requête). Il renvoyait aussi vers une page « Medical Records » que le Dashboard n'a pas.

Le cahier sépare désormais les prérequis des cas automatisés de ceux du cas manuel. CT-03-006 est découpé en 11 étapes, chacune avec ses commandes, son résultat attendu et un tableau de dépannage. Le refus d'accès aux dossiers médicaux se vérifie par un appel direct à l'API avec le jeton de l'utilisateur.

La même adaptation est appliquée aux cahiers des itérations 01 et 02. La préparation commune des cas manuels est regroupée dans `docs/realisation/recette/environnement-recette-locale.md` : infrastructure, migrations, certificat, démarrage d'un service, mode Keycloak, outils de contrôle et remise en état. Les pas-à-pas de CT-01-003, CT-01-006, CT-01-009 et CT-02-007 sont réécrits pour se jouer en mode développement : depuis l'itération 03, ce mode applique les vraies politiques avec une identité `admin`, sans jeton. Les résultats et réserves déjà consignés pour ces campagnes ne sont pas modifiés. Le cahier de l'itération 03 garde sa préparation détaillée et ne renvoie pas encore au document commun.

**Risque ouvert, non vérifié** : la Gateway valide l'audience `healthy-api` (`Authentication:Audience` dans son `appsettings.json`), alors que le realm `healthy` ne définit aucun mapper d'audience pour le client `healthy-api`. Par défaut, Keycloak ne met pas cette audience dans le jeton : CT-03-006 risque d'obtenir 401 avec un jeton valide. À constater lors de l'exécution du cas (le cahier indique comment relever `aud`).

## Écart hors plan : port hôte de Redis configurable

Constat en recette locale (23/11/2026) : `docker compose up -d` échoue pour `healthy-redis` (« Bind for 0.0.0.0:6379 failed: port is already allocated ») parce que le port 6379 de l'hôte Docker WSL est pris par le conteneur `redis-extranet`, qui appartient à un autre projet. C'est le même conflit que celui relevé dans la recette de l'itération 01.

Décision : le port publié par Redis devient configurable dans `docker-compose.yml`, avec `"${REDIS_PORT:-6379}:6379"`. Sans `REDIS_PORT`, le comportement est inchangé. Pour faire cohabiter les deux projets, mettre `REDIS_PORT=6380` dans `.env`, et `Redis:ConnectionString=localhost:6380` pour les services qui utilisent Redis (aucun par défaut). La variable est documentée dans `.env.example`, et la section *Port conflicts* du README est complétée. Aucun code ni aucun test n'est modifié.

## Décision de sortie

| # | Condition | État |
| --- | --- | --- |
| 1 | Tâches 1 à 7 réalisées (Step 2 de la Task 7 à jouer), revues des groupes 1 à 3 soldées (`iteration-03-g3-revue-2.md`) | Fait |
| 2 | Matrice de `docs/SECURITE.md` validée | Fait (20/11/2026) |
| 3 | Tests unitaires et d'intégration verts | Fait en local (979 unitaires, 208 + 38 intégration, 0 échec) ; CI non constatée |
| 4 | Statuts, README, matrice et cahier de recette à jour | Fait (Task 7, Steps 3 et 4) |
| 5 | CT-03-006 joué (Keycloak réel) | Fait : OK le 01/12/2026 |
| 6 | PR vers `develop` et CI verte | Fait : PR #6 fusionnée dans `develop` ; CI verte sur les PR suivantes, qui exécutent les 7 projets d'intégration de l'itération (PR #7 de l'itération 04 ; PR de l'itération 08, constat de l'utilisateur du 01/12/2026) |

**Décision : clôture après CT-03-006 joué et CI verte sur la PR.** Conditions remplies : **itération 03 close le 01/12/2026**.

## Rattrapage de CT-03-006 (01/12/2026)

CT-03-006 n'avait jamais été joué (constat 4 de la décision D15 de l'itération 08). L'utilisateur l'a joué le 01/12/2026, pendant la séance de recette de l'itération 08, avec les adaptations dues aux itérations suivantes (section « Rattrapage : CT-03-006 » de `recette/iteration-08.md`) : pas de variable `Authentication__Audience` (audience `healthy-api` lue dans l'`appsettings.json` des API et de la Gateway depuis AN-07-09), origines web du client Keycloak `healthy-api` corrigées (AN-07-08), volume PostgreSQL recréé (D16 de l'itération 08).

**Résultat : OK.** Les quatre statuts attendus sont obtenus : 401 sans jeton, 200 sur Patients dans le Dashboard, 200 sur Patients avec le jeton, 403 sur les dossiers médicaux. Le « risque ouvert, non vérifié » de la section « Cahier de recette : pas-à-pas de CT-03-006 réécrit » (401 avec un jeton valide, faute d'audience `healthy-api`) ne s'est pas produit : le jeton du realm porte l'audience attendue depuis les correctifs de l'itération 06 (realm de développement, AN-08 de l'itération 05).
