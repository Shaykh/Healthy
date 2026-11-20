# Iteration 03 - Groupe 2 (taches 4 et 5) - Revue 1

**Base** : `0adac27` (diff `git diff 0adac27` et fichiers non suivis ; rien n'est commité depuis la base) · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (mineures uniquement)

> Revue réalisée le 20/11/2026 sur la branche `iteration/03_autorisation_tests_api`. Périmètre : plan `planning/iteration-03-autorisation-et-tests-api.md`, tâches 4 et 5 (décisions D1 à D8 ; les steps complétés par l'orchestrateur et l'utilisateur font foi). Contrats : `docs/SECURITE.md`, `README.md` § RBAC. Les numéros continuent ceux du groupe 1 (dernier : REV-03-010).

## Synthese

Les tâches 4 et 5 sont réalisées et le comportement de sécurité est conforme au contrat. Aucun chemin ne s'ouvre :

- le schéma `Development` n'est enregistré qu'en Development sans `Authority` (`AuthenticationServiceExtensions.cs:42-57`) ;
- la garde D3 est inchangée (`:45-47`) ;
- une seule méthode, `AddHealthyAuthorizationPolicies()` (`:96-110`), définit la fallback policy et les 6 policies ; elle est appelée dans les deux branches (`:56` et `:87`).

Le Gateway hérite de D1/D2. En Development, la fallback policy s'applique désormais au proxy, mais l'identité de développement est toujours authentifiée : aucune requête n'y reçoit de 401. `/health` est anonyme (`Gateway/Program.cs:64`).

**Validations rejouées par le relecteur** (toutes vertes) :

| Commande | Résultat |
| --- | --- |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` (Windows) | 223 verts (Domain 51, Application 28, Infrastructure 130, Web 14) |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx` (Windows) | 14 verts |
| `dotnet test Healthy.{Billing,MedicalRecords,Notification}/….slnx --filter "Category!=Integration"` (Windows) | 101, 87, 47 verts (identiques à la note) |
| WSL, `Healthy.Billing.IntegrationTests`, `Category=Integration` | 17 verts (dont CT-03-001, CT-03-005, CT-03-007 et les 9 tests du kit) |
| WSL, `Healthy.MedicalRecords.IntegrationTests` | 4 verts |
| WSL, `Healthy.Notification.IntegrationTests` | 10 verts |
| WSL, `Healthy.Shared.Infrastructure.IntegrationTests` | 38 verts |

Les tests de l'itération 02 ne régressent pas. Le rouge des tests unitaires avant le correctif est consigné (note `:167` : 28 rouges sur 36). Le rouge de CT-03-007 est consigné dans le cahier, et un test témoin de REV-03-001 a été joué (note `:177`).

Cinq points, tous mineurs :

- un commentaire et la documentation de `ApiFactoryBase` décrivent un comportement qui n'a pas lieu (REV-03-011) ;
- l'exchange unique n'est pas imposé quand un courtier est fourni (REV-03-012) ;
- des commentaires XML sont restés obsolètes (REV-03-013) ;
- des formulations au futur ou au présent restent dans `SECURITE.md` (REV-03-014) ;
- le remplacement du schéma en branche Keycloak n'est pas testé (REV-03-015).

## Points

### REV-03-011 — `ApiFactoryBase` : la lecture de la « configuration effective » n'a pas d'effet, et la documentation la décrit à tort

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Shared/tests/Healthy.Shared.Testing/Web/ApiFactoryBase.cs:96-99` ;
- la remarque XML du même fichier, `:26` ;
- la note `docs/realisation/implementation-notes/iteration-03.md:191` (« quand la configuration **effective** (descripteur `IConfiguration`, appsettings compris ; à défaut la valeur passée au constructeur) ne contient pas de chaîne RabbitMQ »).

**Reference** :

- plan, Task 5, Step 1 (« désactive les hosted services de messagerie si `ConnectionStrings:RabbitMQ` est absent ») ;
- CLAUDE.md, règle 4 (la note décrit ce qui est réellement fait).

**Constat** :

- **Lecture inopérante.** Le code cherche un descripteur `IConfiguration` dont `ImplementationInstance` n'est pas nul. Or l'hôte générique enregistre `IConfiguration` par une fabrique : `ImplementationInstance` vaut donc `null`. `configuration` est toujours nul, et c'est toujours le paramètre du constructeur qui décide.
- **Preuve.** Le fichier `Healthy.Billing/src/Healthy.Billing.Api/appsettings.json:12` contient `ConnectionStrings:RabbitMQ = amqp://guest:guest@localhost:5672/`, comme les appsettings des 7 API. Pourtant, `TestAuthenticationKitTests.Given_NoBrokerConnectionString_When_Starting_Then_MessagingHostedServicesAreRemoved` est vert : les services sont bien retirés. Si la configuration effective était lue comme le disent le commentaire et la note, la chaîne d'appsettings serait trouvée et les services ne seraient **jamais** retirés.
- **Risque.** Le comportement réel est le bon : un courtier non fourni à la fabrique entraîne le retrait. Mais le code et la documentation affirment l'inverse. Une évolution de l'hôte qui enregistrerait la configuration comme instance inverserait le comportement sans bruit : les tests d'API de la Task 6 sans courtier tenteraient alors de joindre `localhost:5672`.

**Correction attendue** :

- **Code.** Supprimer la lecture du descripteur (`:97-99`) et décider sur le seul paramètre `rabbitConnectionString` :

  ```csharp
  if (string.IsNullOrWhiteSpace(rabbitConnectionString)) { … }
  ```

- **XML (`:26`).** Écrire « sans chaîne RabbitMQ passée à la fabrique (les appsettings des services en contiennent toujours une), l'outbox, le consommateur et la purge sont retirés ».
- **Note (`:191`).** Corriger dans le même sens.

**Verification** :

- `grep -n "ImplementationInstance\|effective" Healthy.Shared/tests/Healthy.Shared.Testing/Web/ApiFactoryBase.cs docs/realisation/implementation-notes/iteration-03.md` ne renvoie plus rien qui concerne la messagerie ;
- sous WSL, `Given_NoBrokerConnectionString_When_Starting_Then_MessagingHostedServicesAreRemoved` et les 17 tests de Billing.IntegrationTests restent verts.

**Decision** : A corriger

### REV-03-012 — `ApiFactoryBase` accepte un courtier sans exchange unique (repli sur `healthy.exchange`)

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Shared/tests/Healthy.Shared.Testing/Web/ApiFactoryBase.cs:32-35`, paramètre `exchange` optionnel, et `:74-77` ;
- la documentation du paramètre, au même endroit, `:31` (« jamais `healthy.exchange` ») ;
- `Healthy.Billing/src/Healthy.Billing.Api/appsettings.json:15` (`"ExchangeName": "healthy.exchange"`).

**Reference** :

- CLAUDE.md, Conventions : tests d'intégration avec des noms d'exchange et de file uniques (`MessagingTestNames`), jamais `healthy.exchange` ;
- plan, renvoi sur le défaut 1.9 (Task 5).

**Constat** : la fabrique générique servira aux 7 services à la Task 6. Avec `rabbitConnectionString` renseigné mais `exchange` absent, `RabbitMQ:ExchangeName` n'est pas surchargé. L'API publie et consomme alors sur `healthy.exchange`, la valeur d'appsettings. La convention n'est écrite que dans le XML et n'est pas imposée. Les trois fabriques actuelles passent toujours un exchange, donc aucun test n'est fautif aujourd'hui.

**Correction attendue** : dans `ApiFactoryBase`, lever une `ArgumentException` (message en anglais) dans deux cas :

- `rabbitConnectionString` est renseigné et `exchange` est vide ;
- `exchange` vaut `healthy.exchange`.

Une validation à la construction ou au début de `ConfigureWebHost` convient. Ajouter un test dans `TestAuthenticationKitTests`, par exemple `Given_BrokerWithoutExchange_When_CreatingFactory_Then_Throws`.

**Verification** :

- le nouveau test est vert sous WSL ;
- `grep -n "healthy.exchange" Healthy.Shared/tests/Healthy.Shared.Testing/Web/ApiFactoryBase.cs` montre la garde.

**Decision** : A corriger

### REV-03-013 — `AuthenticationServiceExtensions.cs` : commentaires XML obsolètes ou en anglais dans un fichier modifié

**Gravite** : Mineur
**Emplacement** : `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/AuthenticationServiceExtensions.cs` :

- `:31` : `<param name="environment">` dit encore « le mode permissif sans `Authority` n'est autorisé qu'en Development » ;
- `:13` et `:18` : `<summary>` en anglais ;
- `:90-91` : aucune ligne vide entre la fin de `AddKeycloakJwtAuthentication` et le XML de `AddHealthyAuthorizationPolicies`.

**Reference** :

- CLAUDE.md, Langue (XML `///` en français pour tout code nouveau ou modifié) ;
- D1/D2 (il n'y a plus de mode permissif).

**Constat** : le mode permissif a été supprimé par D1. La documentation du paramètre décrit donc un comportement qui n'existe plus. Le fichier est modifié, mais deux résumés XML restent en anglais.

**Correction attendue** :

- `:31` : « Environnement d'hébergement : sans `Authority`, le schéma de développement (D2) n'est enregistré qu'en Development ; ailleurs le démarrage échoue (D3). » ;
- traduire `:13` et `:18` en français ;
- ajouter une ligne vide avant `:91`.

**Verification** : `grep -n "permissif\|Extensions for\|Configuration section key" Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/AuthenticationServiceExtensions.cs` ne renvoie rien ; le build de `Healthy.Shared.slnx` passe.

**Decision** : A corriger

### REV-03-014 — `docs/SECURITE.md` : formulations restées au futur ou au présent pour des points livrés

**Gravite** : Mineur
**Emplacement** : `docs/SECURITE.md` :

- `:3` : « décrit **la cible de l'itération 03** : les politiques actuelles du code, plus `RequireStaffMember` » ;
- `:35` : « aujourd'hui ce contrôleur n'a qu'un `[Authorize]` nu » ;
- `:42` : « `POL-006` y sera ajoutée par l'itération 03 » ;
- `:99` : « Remplace l'état actuel (hérité de REV-02-003) où les politiques sont permissives ».

**Reference** :

- plan, Task 4, Steps 1 à 3 (livrés) ;
- CLAUDE.md, Organisation (le contrat fait foi) ;
- `NotificationsController.cs:22` et `policies.ts` (`RequireStaffMember` présente).

**Constat** : le groupe 2 a mis à jour `SECURITE.md` § 2, § 4 et § 5, mais quatre phrases décrivent encore l'état d'avant la Task 4 :

- `[Authorize]` nu ;
- POL-006 absente du Dashboard ;
- policies permissives présentées comme l'état actuel.

Le contrat se contredit donc lui-même, par exemple `:35` contre `:99` (« Livré »).

**Correction attendue** :

- `:3` : « décrit les politiques du code, dont `RequireStaffMember` (`POL-006`), introduite par l'itération 03 (D6) » ;
- `:35` : « Introduite par l'itération 03 (D6), appliquée à `NotificationsController` (Task 4) ; auparavant `[Authorize]` nu » ;
- `:42` : « `POL-006` y est reflétée depuis la Task 4 de l'itération 03 » ;
- `:99` : « A remplacé (Task 4) les politiques permissives héritées de REV-02-003 ».

**Verification** : `grep -n "sera ajoutée\|aujourd'hui\|état actuel\|la cible de" docs/SECURITE.md` ne renvoie plus rien.

**Decision** : A corriger

### REV-03-015 — Kit de test : remplacement du schéma non vérifié dans la branche Keycloak

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Shared/tests/Healthy.Shared.Testing/Web/ApiFactoryBase.cs:83-94` ;
- les tests `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/TestAuthenticationKitTests.cs:31-90`, qui tournent tous en Development sans `Authority`.

**Reference** :

- plan, Task 5, Step 1 (« impose `TestAuthenticationHandler` comme schéma par défaut […] **quelle que soit la branche** suivie par `AddKeycloakJwtAuthentication` ») ;
- XML `ApiFactoryBase.cs:24-25`.

**Constat** : seule la branche Development est exercée, où le schéma `Development` est remplacé par `Test`. La branche JWT Bearer, avec `Authority` renseignée, n'est couverte par aucun test du kit. Elle ajoute pourtant `KeycloakRoleClaimsTransformation`, qui retraite les claims de rôle. La propriété annoncée par le XML et le plan n'est donc pas démontrée.

**Correction attendue** : ajouter dans `TestAuthenticationKitTests` un test, par exemple `Given_AuthorityConfigured_When_UsingTestScheme_Then_RolesHeaderDrivesAuthorization`. Il utilise une fabrique Billing avec `UseSetting("Authentication:Authority", "http://keycloak.invalid/realms/healthy")` et `RequireHttpsMetadata=false`, puis vérifie deux cas :

- sans en-tête, `401` ;
- `WithRoles(Roles.BillingStaff)`, `200`.

Aucune métadonnée OIDC n'est chargée, puisque le schéma par défaut est `Test`.

**Verification** : le nouveau test est vert sous WSL. Témoin : il devient rouge si l'on retire temporairement `DefaultAuthenticateScheme`/`DefaultChallengeScheme` de `ApiFactoryBase.cs:86-92`.

**Decision** : A corriger

## Points verifies sans remarque

**Task 4, D1.** `AddHealthyAuthorizationPolicies()` (`AuthenticationServiceExtensions.cs:96-110`) contient la fallback `RequireAuthenticatedUser` et les 6 policies, conformes au catalogue POL-001 à POL-006 de `SECURITE.md` § 2. `grep RequireAssertion` sur `Healthy.Shared/src` ne renvoie rien. L'appel a lieu dans les deux branches (`:56`, `:87`).

**Task 4, D2 et D3.**

- `DevelopmentAuthenticationHandler.cs` authentifie toujours l'identité `development-user` avec des claims `ClaimTypes.Role`.
- `ParseRoles` (`:49-56`) suit le format de `SECURITE.md` § 5 : virgules, espaces ignorés, éléments vides écartés, `admin` par défaut.
- La lecture est différée dans le délégué d'options (`AuthenticationServiceExtensions.cs:54-55`). C'est ce qui rend CT-03-007 effectif avec `WithWebHostBuilder`.
- Si une `Authority` est fournie en Development, le schéma `Bearer` est conservé (test `Given_AuthorityInDevelopment_When_ResolvingDefaultScheme_Then_JwtBearerIsKept`).
- Les tests de la garde D3 ne sont pas modifiés : le diff ne touche que le test renommé.

**Task 4, D6.**

- `NotificationsController.cs:22` porte `[Authorize(Policy = Policies.RequireStaffMember)]`, et aucun `[AllowAnonymous]` ni `[Authorize]` d'action ne le contourne.
- Dashboard : `policies.ts` contient `RequireStaffMember` avec les 5 rôles du personnel, alignés sur `roles.ts`.
- Aucune route de notifications n'existe dans le Dashboard, donc aucune garde n'est à créer (note `:162`).

**Task 4, Step 4 (tests).**

- La matrice rôle × policy (`DevelopmentRoleMatrix`) est conforme à `SECURITE.md` § 3.
- `RequireStaffMember` est testée en mode Keycloak (6 rôles).
- Le format est testé : un rôle, plusieurs rôles, espaces, éléments vides, valeur nulle, vide, espaces seuls, virgule seule, et clé absente (`admin`).
- Le test `…AnonymousUserIsAllowed` est adapté en `…AnonymousUserIsDeniedAndDevelopmentIdentityIsUsed`, ce qui est justifié dans le code (commentaire au-dessus du test) et dans la note `:171` (règle 5).
- Le rouge avant implémentation est consigné : 28 rouges sur 36 (note `:167`).

**Task 4, Step 5 (Gateway).**

- `.AllowAnonymous()` est posé sur `MapHealthChecks` (`Program.cs:64`), et `public partial class Program` est documenté en français (`:68-71`).
- `Microsoft.AspNetCore.Mvc.Testing` 10.0.6 est référencé, à la même version que les autres projets.
- `GatewayAuthenticationTests` couvre trois cas : `Authority` renseignée, `/health` sans 401 ni 403 ; Development sans `Authority`, démarrage sans 401 ni 500 ; Production sans `Authority`, `InvalidOperationException`.
- Un témoin sans `AllowAnonymous` est consigné (note `:163`).
- L'écart au périmètre est consigné.
- Effet sur le proxy en Development : la fallback policy s'applique, mais toute requête est authentifiée. `SECURITE.md` § 4 le décrit (« En mode Development sans `Authority` (§ 5), toute requête est authentifiée »).

**Task 5, `TestAuthenticationHandler` et `HttpClientExtensions`.**

- Sans en-tête, le handler renvoie `NoResult` : 401 par le challenge du schéma `Test`.
- Avec l'en-tête, l'utilisateur est authentifié avec les rôles listés.
- `WithRoles()` sans rôle lève une exception, ce qui est justifié et consigné (note, écart 1).
- Le dernier `WithRoles` l'emporte (testé).

**Task 5, `ApiFactoryBase`.**

- Le schéma est remplacé (`DefaultScheme`, `Authenticate`, `Challenge`, `Forbid`) dans `ConfigureTestServices`, après l'enregistrement de l'application.
- La migration a lieu dans `CreateHost`, avant la construction de l'hôte et donc avant les hosted services. `WithWebHostBuilder` délègue à `CreateHost` du parent. Les 7 `DbContext` ont un constructeur à options seules, compatible avec `Activator.CreateInstance`.
- `RateLimiting:Disabled=true`.
- `UseTestAuthentication` et `HostEnvironmentName` sont surchargeables.

**Task 5, Steps 2 et 3.**

- Les 3 fabriques de l'itération 02 dérivent de `ApiFactoryBase` (D7), avec des constructeurs et des usages inchangés ; les scénarios de consommateurs ne sont pas modifiés.
- `AuthorizationModeTests` utilise `BillingRealAuthenticationApiFactory` (`UseTestAuthentication => false`) et n'envoie aucun en-tête `X-Test-Roles` (REV-03-001).
- CT-03-005 (`Given_ProductionWithoutAuthority_When_Starting_Then_Throws`) vérifie le type et le message (`Authentication:Authority`).
- CT-03-001, CT-03-005 et CT-03-007 sont verts sous WSL (rejoués).

**CI.** Aucun nouveau projet d'intégration ; `Healthy.Gateway.Tests` est déjà dans la matrice `backend`. `ci.yml` n'est pas à modifier pour ce groupe.

**Cohérence documentaire.**

- Plan : tâches 4 et 5 cochées.
- Cahier `recette/iteration-03.md` : CT-03-005 et CT-03-007 verts, statut de la campagne à jour.
- `matrice-tracabilite.md` : lignes 3.1, 3.2 et 3.3 cohérentes avec la note.
- Le README § RBAC n'est pas encore mis à jour, ce qui relève de la Task 7, Step 3 (hors groupe).

**Langue et fins de ligne.**

- XML et note en français ; code, logs et exceptions en anglais (`"At least one role is required…"`).
- Tous les fichiers nouveaux et modifiés sont en UTF-8 CRLF, vérifié avec `file`.

## Arbitrage de l'orchestrateur (20/11/2026)

Les 5 points sont retenus (« A corriger »). Précisions :

- **REV-03-011** : le retrait des hosted services de messagerie dépend du **seul** paramètre `rabbitConnectionString` de la fabrique (null ou vide : retrait). Supprimer la lecture inopérante du descripteur `IConfiguration` ; aligner XML et note.
- **REV-03-012** : si `rabbitConnectionString` est renseigné, `exchange` est obligatoire et différent de `healthy.exchange` : `ArgumentException` dans le constructeur, avec un test.
