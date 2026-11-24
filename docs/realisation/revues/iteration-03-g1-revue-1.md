# Iteration 03 - Groupe 1 (taches 1 a 3) - Revue 1

**Base** : `302d7b1` (diff `git diff 302d7b1` et fichiers non suivis ; rien n'est commité depuis la base) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises

> Revue réalisée le 20/11/2026 sur la branche `iteration/03_autorisation_tests_api`. Périmètre : tâches 1 à 3 du plan `planning/iteration-03-autorisation-et-tests-api.md`, dans sa révision du 20/11/2026 (validée par l'utilisateur, non remise en cause ici). Les constats sont numérotés à partir de REV-03-001.

## Synthese

Les trois tâches du groupe sont réalisées et l'état reste cohérent :

- **Task 1** : la note `iteration-03.md` donne la base, D1 à D8, la révision du 20/11/2026, l'état hérité de REV-02-003 et une baseline de 946 tests. Les sections et les statuts sont à jour dans `docs/realisation/README.md` et `planning/README.md`.
- **Task 2** : `docs/SECURITE.md` est conforme au code sur l'essentiel :
  - rôles identiques au realm et à `Roles.cs` ;
  - `POL-001` à `POL-005` identiques aux rôles de `AuthenticationServiceExtensions.cs:92-96` ;
  - matrice exacte pour les 6 contrôleurs existants ; Notifications décrite comme cible D6 et signalée comme telle ;
  - endpoints par ressource exacts : 41 actions relevées dans les 7 contrôleurs, aucune autorisation au niveau des actions.

  Le cahier de recette et la matrice de traçabilité sont créés. Le Step 2 (validation de la matrice) n'est pas coché, à juste titre : c'est le point d'arrêt 1.
- **Task 3** : `AuthorizationModeTests` respecte les conventions de test d'intégration : trait, collection, base neuve migrée avant l'hôte, exchange unique, nommage `Given_When_Then`, XML en français. Le relecteur obtient les résultats annoncés : CT-03-001 **vert**, CT-03-007 **rouge** (200 au lieu de 403) pour la raison attendue. Aucun code de production n'est modifié.

**Point majeur** :

- **REV-03-001** : les deux tests reposent sur `BillingApiFactory`. Or le plan (Task 5) fait dériver cette fabrique de `ApiFactoryBase`, qui impose `TestAuthenticationHandler` comme schéma par défaut. Après la Task 5, CT-03-001 et CT-03-007 n'exerceraient plus le mode Development qu'ils doivent prouver : ils recevraient 401 faute d'en-tête `X-Test-Roles`.

**Points mineurs** (REV-03-002 à REV-03-006) :

- format de `Authentication:Development:Roles` non spécifié dans le contrat ;
- description de la Gateway et de Swagger inexacte dans `SECURITE.md` ;
- statuts du cahier de recette en retard sur les exécutions ;
- dépendances de l'itération 03 non reportées dans `planning/README.md` ;
- job `integration` rouge si ce groupe est poussé avant la Task 4.

**Conditions de passage du point d'arrêt 1** :

- trancher REV-03-001 dans le plan et la note, avant la Task 5 ;
- corriger REV-03-002 à REV-03-005, ou les écarter avec justification ;
- décider REV-03-006 ;
- faire valider la matrice (Task 2, Step 2).

### Validations exécutées par le relecteur (20/11/2026)

| Commande | Résultat |
| --- | --- |
| `git status --short` | 4 fichiers modifiés (`docs/realisation/README.md`, `matrice-tracabilite.md`, `planning/README.md`, plan 03) et 4 éléments non suivis (`Api/`, `SECURITE.md`, note et cahier 03). Aucun fichier `src/` touché |
| `wsl … rsync … ~/hs-it/` puis `dotnet test tests/Healthy.Billing.IntegrationTests --filter "Category=Integration"` | Build OK. **7 tests : 6 verts, 1 rouge**. Rouge : `Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403`, `HttpStatusCode.OK` au lieu de `Forbidden`, corps `{"items":[],…}`. Conforme à la note (`iteration-03.md:97-115`) |
| `dotnet test Healthy.Billing.slnx --filter "Category!=Integration"` (copie WSL) | 101 tests verts (8 / 61 / 17 / 15), identique à la baseline de la note (`iteration-03.md:42`) |
| `grep` des attributs `[Authorize]`, `[AllowAnonymous]`, `[Http*]` et `[Route]` des 7 contrôleurs | Une seule autorisation par contrôleur, au niveau de la classe. Verbes et routes identiques à `SECURITE.md:64-70` |
| Lecture de `docker/keycloak/realm-healthy.json` | 6 rôles de realm (`user`, `admin`, `doctor`, `nurse`, `receptionist`, `billing_staff`), sans `composite`, `users: []`, client public `healthy-api`. Conforme à `SECURITE.md:11-22` |
| `grep healthy.exchange` dans `Api/` | Vide |

## Points

### REV-03-001 — Les tests du mode Development seront neutralisés par la Task 5 (D7)

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/AuthorizationModeTests.cs:14` (« le schéma de test n'est volontairement pas utilisé ») et `:49` (`new BillingApiFactory(...)`) ;
- `planning/iteration-03-autorisation-et-tests-api.md:130` (`ApiFactoryBase` « impose `TestAuthenticationHandler` comme schéma par défaut … quelle que soit la branche ») et `:133` (« Faire dériver `BillingApiFactory` … de `ApiFactoryBase` ») ;
- `docs/realisation/implementation-notes/iteration-03.md:90`.

**Reference** : plan, Task 3, Step 1 (« configuration par défaut, pas de `TestAuthenticationHandler` ») ; Task 5, Steps 1-2 ; D4 (absence d'en-tête = 401) ; D7 ; critère d'acceptation « CT-03-001 … CT-03-007 automatisés et verts ».
**Constat** :

- CT-03-001 et CT-03-007 doivent exercer la configuration réelle de l'API, c'est-à-dire le schéma `Development` de D2. Pour cela, ils construisent `BillingApiFactory`.
- La Task 5 transforme cette même fabrique en dérivée de `ApiFactoryBase`, qui remplace le schéma par défaut par `TestAuthenticationHandler`.
- Après la Task 5, sans en-tête `X-Test-Roles`, les deux tests recevraient 401 : CT-03-001 échouerait (401 ≠ 200), CT-03-007 aussi (401 ≠ 403).
- Pire, un ajustement hâtif (ajouter l'en-tête) rendrait CT-03-007 vert sans plus rien prouver sur D2.
- Ni le plan ni la note ne prévoient ce conflit. La note (`:90`) justifie le choix de `BillingApiFactory` sans l'évoquer.

**Correction attendue** : avant la Task 5, consigner dans le plan (Task 5, Step 1) et dans la note l'une des deux options suivantes :

- (a) `ApiFactoryBase` expose une option qui désactive le remplacement du schéma (par exemple une propriété `UseTestAuthentication`, vraie par défaut), et `AuthorizationModeTests` l'utilise ;
- (b) `AuthorizationModeTests` utilise une fabrique dédiée, non dérivée de `ApiFactoryBase`, qui ne touche pas à l'authentification.

Ajuster ensuite le test en conséquence, au plus tard dans la Task 5.
**Verification** :

- Après la Task 5, `AuthorizationModeTests` ne passe aucun en-tête `X-Test-Roles` (`grep -n "X-Test-Roles" …/Api/AuthorizationModeTests.cs` vide).
- CT-03-001 et CT-03-007 sont verts sous WSL.
- Un test témoin rend la régression visible : en remettant temporairement les policies permissives, CT-03-007 redevient rouge. Le consigner dans la note.

**Decision** : A corriger

### REV-03-002 — Contrat du mode Development incomplet : format de `Authentication:Development:Roles` et colonne « Anonyme »

**Gravite** : Mineur
**Emplacement** :

- `docs/SECURITE.md:92` (mode Development) et `:48-56` (colonne « Anonyme ») ;
- `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/AuthorizationModeTests.cs:52` (`UseSetting("Authentication:Development:Roles", roles)`, valeur scalaire).

**Reference** : D2 ; plan, Task 2, Step 1 (« modes d'authentification … identité configurable ») ; CLAUDE.md (le contrat fait foi).
**Constat** :

- Le test fixe implicitement le format : une chaîne scalaire (`receptionist`).
- Le contrat ne dit pas si la clé est une chaîne séparée par des virgules ou un tableau de configuration (`Roles:0`, `Roles:1`). Si la Task 4 lit un tableau (`Get<string[]>()`), la valeur scalaire du test est ignorée. Le rôle par défaut `admin` s'applique alors et CT-03-007 reste rouge, sans que la cause soit évidente.
- Le contrat ne précise pas non plus qu'en mode Development (D2) toute requête est authentifiée : la colonne « Anonyme → 401 » ne vaut que pour Keycloak et pour le schéma de test.

**Correction attendue** : dans `SECURITE.md` § 5 (ligne « Development »), fixer le format, par exemple « liste de rôles séparés par des virgules ; `Authentication__Development__Roles=doctor,nurse` en variable d'environnement », ainsi que le comportement d'une valeur vide. Ajouter sous la matrice (§ 3) que la colonne « Anonyme » ne s'applique pas au mode Development.
**Verification** : relire `SECURITE.md` § 3 et § 5. À la Task 4, un test unitaire couvre le format retenu, avec un rôle puis plusieurs rôles.
**Decision** : A corriger

### REV-03-003 — Gateway et Swagger : description inexacte de ce qui est authentifié

**Gravite** : Mineur
**Emplacement** :

- `docs/SECURITE.md:41` (« Seul `/health` des API y échappe »), `:72` (« la vérification se fait au niveau des API ») et `:81` (« Swagger … peut exiger l'authentification selon la configuration de l'hôte ») ;
- code :
  - `Healthy.Gateway/src/Healthy.Gateway/Program.cs:33-42` ;
  - `Healthy.Gateway/src/Healthy.Gateway/Extensions/SwaggerExtensions.cs:64` ;
  - `Healthy.Shared/src/Healthy.Shared.Web/ApiDefaults/ApiDefaultsExtensions.cs:67-76`.

**Reference** : plan, Task 2, Step 1 (« les endpoints anonymes ») ; consigne de revue (« exactitude … par rapport au code réel »).
**Constat** :

- **Gateway** : avec Keycloak, la Gateway enregistre la politique de repli `RequireAuthenticatedUser`. Elle s'applique aux routes `MapReverseProxy()` et à `GET /swagger/docs/{clusterId}.json`, qui n'ont pas de metadata d'autorisation. Une requête anonyme est donc refusée (401) **par la Gateway**, avant tout relais. Le contrat laisse entendre que seules les API vérifient. Le RBAC n'est pas évalué à la Gateway, mais l'authentification l'est. Après D1 et D2, ce sera vrai dans tous les modes.
- **Swagger des API** : `UseSwagger`/`UseSwaggerUI` sont placés **avant** `UseAuthentication`/`UseAuthorization` et seulement en Development. Ils sont donc anonymes, ce qui contredit « Seul `/health` y échappe ».
- **Swagger de la Gateway** : `UseGatewaySwaggerUI` est placé **après** `UseAuthorization`. La politique de repli s'y applique aussi aux requêtes sans endpoint.
- La formule « peut exiger l'authentification selon la configuration » reprend le README sans trancher.

**Correction attendue** : dans `SECURITE.md` :

- § 3 : remplacer « la vérification se fait au niveau des API » par « la Gateway authentifie (politique de repli) mais n'applique pas le RBAC, vérifié par les API » ;
- § 4 : lister Swagger des API (Development, anonyme, middleware avant l'authentification) ainsi que Swagger et `/swagger/docs/{clusterId}.json` de la Gateway (soumis à la politique de repli) ;
- § 2 : nuancer « Seul `/health` … ».

Si l'exposition anonyme de Swagger n'est pas voulue, le consigner comme écart dans la note, à côté de l'écart `/health` de la Gateway.
**Verification** : relire `SECURITE.md` § 2 à § 4 et comparer avec `ApiDefaultsExtensions.cs:67-79` et `Gateway/Program.cs:30-45`. À la Task 4, Step 5, un test du Gateway couvre `/health` anonyme.
**Decision** : A corriger

### REV-03-004 — Cahier de recette et matrice de traçabilité en retard sur les exécutions

**Gravite** : Mineur
**Emplacement** :

- `docs/realisation/recette/iteration-03.md:5` (« aucun cas joué »), `:35` (CT-03-001 « À exécuter ») et `:41` (CT-03-007 « À exécuter (rouge attendu…) ») ;
- `docs/realisation/recette/matrice-tracabilite.md:42` (`NotificationAuthorizationTests`).

**Reference** : plan, Task 3, Step 1 (« à consigner comme tel ») ; CLAUDE.md, façon de travailler (règle 4) ; plan, Task 6 (nom `Api/<Ressource>AuthorizationTests.cs`).
**Constat** :

- La note (`iteration-03.md:96-97`) consigne que CT-03-001 a été exécuté (vert) et CT-03-007 aussi (rouge, attendu), le 20/11/2026. Le cahier indique pourtant que la campagne n'a joué aucun cas.
- La matrice cite `NotificationAuthorizationTests`, alors que le modèle du plan (`<Ressource>AuthorizationTests`, ressource « Notifications ») et la ligne 5.B.3 (`:45`) donnent `NotificationsAuthorizationTests`.

**Correction attendue** :

- Cahier : statut de campagne « en cours ». CT-03-001 : « Vert (20/11/2026, non-régression) ». CT-03-007 : « Rouge attendu (20/11/2026), correctif Task 4 ».
- Matrice : harmoniser le nom du test avec la convention retenue pour la Task 6.

**Verification** : relire `iteration-03.md` (recette) lignes 5, 35 et 41, ainsi que `matrice-tracabilite.md:42`.
**Decision** : A corriger

### REV-03-005 — `planning/README.md` : dépendances de l'itération 03 non mises à jour

**Gravite** : Mineur
**Emplacement** : `planning/README.md:55` (colonne des dépendances : « 00 ») ; `planning/iteration-03-autorisation-et-tests-api.md:162-165`.
**Reference** : révision du plan du 20/11/2026 (« Dépendances : itérations 01 et 02 closes ») ; Task 1, Step 1.
**Constat** : le plan révisé dépend désormais des itérations 00, 01 (exchange configurable, défaut 1.9) et 02 (état REV-02-003). La ligne 03 du tableau de pilotage indique toujours « 00 ».
**Correction attendue** : remplacer « 00 » par « 00, 01, 02 » dans la ligne 03 de `planning/README.md`.
**Verification** : `grep -n "iteration-03-autorisation" planning/README.md` affiche « 00, 01, 02 ».
**Decision** : A corriger

### REV-03-006 — Un test rouge volontaire fera échouer le job `integration` de la CI

**Gravite** : Mineur
**Emplacement** :

- `.github/workflows/ci.yml:73-77` (étape « Test Healthy.Billing integration », `--filter "Category=Integration"`) ;
- `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/AuthorizationModeTests.cs:33`.

**Reference** : CLAUDE.md, façon de travailler (règles 1 et 5) ; plan, « Exécution proposée » (point d'arrêt 1).
**Constat** : CT-03-007 est rouge par construction jusqu'à la Task 4, et le projet est exécuté par le job `integration`. Si le groupe 1 est commité **et poussé** seul, la CI de la branche sera rouge. Ni la note ni le plan ne disent si le groupe sera poussé avant la Task 4.
**Correction attendue** : consigner la décision dans la note (section « Points à valider … »), au choix :

- commit local sans push avant la Task 4 ;
- commit du groupe 1 avec la Task 4 ;
- ou CI rouge assumée sur la branche, temporairement.

Ne pas marquer le test `Skip`, ce qui masquerait le rouge.
**Verification** : la note contient la décision ; la PR de l'itération a un job `integration` vert.
**Decision** : A corriger

## Points verifies sans remarque

- **Aucun code de production modifié** : le diff et les fichiers non suivis ne touchent que `docs/`, `planning/` et `Healthy.Billing/tests/…/Api/`.
- **Révision du plan (D1 à D8, analyse)** : elle est cohérente avec `AuthenticationServiceExtensions.cs`.
  - Policies permissives et garde `InvalidOperationException` en `:42-58`.
  - Politique de repli seulement dans la branche Keycloak (`:88-91`).
  - `[Authorize]` nu sur `NotificationsController.cs:21`.
  - `public partial class Program` limité à Billing, MedicalRecords et Notification.
- **Rôles** : `SECURITE.md:13-20` correspond à `Roles.cs` et au realm, casse comprise. La sensibilité à la casse de `RequireRole` est exacte.
- **Catalogue `POL-001` à `POL-006`** : il correspond aux rôles de `AuthenticationServiceExtensions.cs:92-96` et au miroir `Healthy.Dashboard/src/app/core/auth/policies.ts`. Les remarques sont justes : `POL-002` sans `admin`, `POL-004` sans `billing_staff`, `POL-001` et `POL-002` inutilisées. `POL-006` est clairement marquée comme cible.
- **Matrice** :
  - les 7 × 7 cellules sont cohérentes avec les politiques ;
  - le rôle `user` est à 403 partout, et c'est écrit explicitement (`SECURITE.md:20`, `:58`) ;
  - les routes de base sont exactes (`[controller]`), ainsi que les routes versionnées `api/v{version}/…`.
- **Endpoints par ressource** (`SECURITE.md:64-70`) : ils sont exhaustifs et exacts, y compris l'absence de liste et de suppression (Appointments), de liste (MedicalRecords), et de création et de suppression (Notifications).
- **Écart `/health` de la Gateway** : il est réel (`Gateway/Program.cs:45` sans `AllowAnonymous`, contre `ApiDefaultsExtensions.cs:79` avec), consigné et renvoyé à la Task 4, Step 5.
- **`AuthorizationModeTests`** :
  - `[Trait("Category", "Integration")]`, `[Collection(IntegrationCollection.Name)]` (= « Integration ») ;
  - base neuve (`CreateDatabaseAsync`, suffixe GUID) migrée **avant** l'hôte ;
  - exchange unique via `MessagingTestNames.Create()`, jamais `healthy.exchange` ;
  - nommage `Given_When_Then`, Shouldly, XML en français ;
  - libération correcte : `WebApplicationFactory.DisposeAsync` libère aussi la fabrique dérivée de `WithWebHostBuilder`.
- **Isolation RabbitMQ** : les files fixes `billing.appointment.*` ne sont pas purgées à la fin. L'écart est consigné (`iteration-03.md:90`) et sans effet : la collection est sérielle, l'exchange est unique et `BillingScenario.StartAsync` purge au démarrage.
- **Pertinence du rouge** : 200 avec un corps de liste valide. Le refus attendu (403) porte bien sur la politique `RequireBillingStaff` et non sur une erreur d'infrastructure. Le message d'assertion inclut le corps de la réponse.
- **CI** : aucun nouveau projet d'intégration. Le projet Billing figure déjà dans le job `integration`, donc la règle CLAUDE.md sur l'ajout au job est sans objet ici.
- **Note de réalisation** :
  - base, décisions et statuts (D6 et D7 validées) ;
  - baseline de 946 tests et conditions d'exécution (copie, DLL verrouillées) ;
  - sorties WSL reproduites à l'identique par le relecteur.
- **`docs/realisation/README.md`** : la section 03 et le statut « En cours, point d'arrêt 1 » sont cohérents avec le plan ; les tâches 2 Step 2 et suivantes ne sont pas cochées.
- **Pas-à-pas CT-03-006** : il est cohérent avec `docker-compose.yml` (Keycloak 25, port 8080, compte `admin`), le realm (aucun utilisateur, client `healthy-api`) et `environment.development.ts` (`keycloak.enabled = true`).
- **Fins de ligne** : les documents sont en CRLF comme leurs voisins. Le test est en LF dans l'arbre de travail, mais l'index est en LF pour tout le projet : sans incidence au commit.

## Arbitrage de l'orchestrateur (20/11/2026)

Les 6 points sont retenus (« A corriger »). Précisions :

- **REV-03-001** : option `protected virtual bool UseTestAuthentication => true` sur `ApiFactoryBase` ; `AuthorizationModeTests` passera par une fabrique Billing qui la met à `false`. Inscrit dans le plan (Task 5, Step 1). Correction de ce groupe : consigner la décision dans la note ; le code suit à la Task 5.
- **REV-03-002** : format retenu pour `Authentication:Development:Roles` : chaîne séparée par des virgules, espaces ignorés, défaut `admin` si absente ou vide. Inscrit dans le plan (Task 4, Step 2).
- **REV-03-006** : décision sur la poussée de la branche soumise à l'utilisateur au point d'arrêt 1 (recommandation : commit local du groupe 1, pas de push avant que la Task 4 rende CT-03-007 vert ; pas de `Skip`).

Décisions de l'utilisateur reçues pendant la revue : matrice de `docs/SECURITE.md` **validée telle quelle** ; `/health` du Gateway **corrigé à la Task 4** (Step 5 du plan complété).
