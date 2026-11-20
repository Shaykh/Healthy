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
