# Iteration 11 - Fin d'itération (taches 1 a 11) - Revue 1

**Base** : `cc663bd` (commit du plan, exclu) ; périmètre : `git diff cc663bd..d074d38`, soit les 4 commits `18b4ab5` (Tasks 1 à 4), `91b0364` (Tasks 5 à 7), `d49c470` (Tasks 8 et 9), `d074d38` (Tasks 10 et 11) ; arbre de travail propre, aucun fichier non suivi · **Relecteur** : sous-agent relecteur · **Verdict** : Corrections requises (6 Majeurs, aucun Bloquant)

> Revue réalisée le 07/12/2026 sur la branche `iteration/11_identite`, en contexte vierge. C'est la revue unique de fin d'itération.
>
> - **Références** : plan `planning/iteration-11-identite.md` (D1 à D18, Tasks 1 à 11, critères d'acceptation 1 à 8, historique du plan) ; note `docs/realisation/implementation-notes/iteration-11.md` ; cahier `docs/realisation/recette/iteration-11.md` ; matrice `docs/realisation/recette/matrice-tracabilite.md` ; `CLAUDE.md` ; `docs/cadrage/HEALTHY-Securite.md` § 1 à 6, 9 et 10 ; DAT § 3 et 4 ; guide A.4, A.7, A.11, A.13, B.2, C.2 ; spécifications « Comptes » (US-001, US-002, US-017, RG-001 à RG-003) ; `docs/api-reference/openapi.yaml`.
> - **Décisions de l'utilisateur, non remises en cause** : D1, D4, D13, D17 (07/12/2026) ; `platform_roles` porté par le mapper standard et filtré par les services ; client `healthy-e2e` dédié au flux par mot de passe ; liste figée `Contract/legacy-policies.txt`. Leur application est vérifiée (voir « Points vérifiés sans remarque »). REV-11-009 ne remet pas en cause `healthy-e2e` : il demande d'en documenter une conséquence.
> - **Hors défaut** : les volets manuels de la campagne (navigateur, émulateur, iOS : CT-11-001, 003, 005, 006, 008, 014, 015, 016, 017) et la CI de la PR (Task 11, Step 4) relèvent de l'utilisateur ; ils ne sont pas comptés comme des défauts.
> - **Numérotation** : `REV-11-001` et suivants.

## Synthese

**Identité livrée et conforme au plan dans l'ensemble.** Les onze tâches sont réalisées :

- deux realms ;
- authenticator OTP SMS, son simulateur et son thème ;
- image Keycloak et job `keycloak` ;
- deux schémas JWT ;
- POL-100 à POL-193, `IAccessGuard` et `ICurrentUser` ;
- contrôle `x-policy` ;
- connexion de `patient-web`, de `pro-portal` et du back-office, sélecteur d'établissement ;
- application Patient (OIDC, biométrie, règle des 90 jours) ;
- REV-10-013.

Les écarts sont consignés dans la note.

Points sensibles contrôlés dans le code :

- **Validation des jetons** : chaque schéma valide l'émetteur (issu des métadonnées), la signature (clés du realm), l'audience `healthy-api` (obligatoire dès qu'un émetteur est configuré) et la durée de vie. La sélection par le chemin de `iss` ne fait que router : un jeton `professionals` présenté avec le chemin `patients` est validé avec les clés et l'émetteur de `patients`, donc refusé (`PublicIssuerAuthenticationTests`). Aucun jeton n'est accepté par le mauvais realm. Seul défaut : un jeton malformé mais d'apparence JWS fait lever une exception au sélecteur (REV-11-002).
- **Politiques** : les 25 politiques de `Policies` reprennent exactement la colonne « Rôles acceptés » de la sécurité § 4. La matrice est testée pour chacune : rôle de realm, rôle d'établissement, autre établissement, sans établissement actif, anonyme, utilisateur sans rôle. `IAccessGuard` répond `access.out_of_scope` de catégorie `NotFound` (404).
- **Contrôle `x-policy`** : égalité stricte, `[AllowAnonymous]` exigé pour POL-100 et 101 et refusé ailleurs. `legacy-policies.txt` est trié, sans doublon, plafonné, et toute entrée morte fait échouer le test. 11 routes en tout (3 + 5 + 1 + 2).
- **Realms** : tous les clients applicatifs sont publics, en PKCE S256 et en code d'autorisation seulement. Seul `healthy-e2e` a le flux par mot de passe, sans flux standard. `patient_id`, `establishments` et `professional_id` sont en lecture et écriture réservées à l'administrateur dans le profil déclaratif, et les attributs non gérés sont désactivés. Le TOTP est obligatoire par `mfa_required` (direct, ou par composite pour `platform_admin` et `verifier`).
- **Mobile** : `SecureStorage`, sauvegarde Android désactivée, clair limité à `10.0.2.2` en Debug, découverte OIDC en HTTP seulement en Debug.

**Constats.**

- Six écarts majeurs :
  - la ressource du simulateur, qui sert les codes OTP sans authentification, est active par défaut dans l'image dès que rien n'est configuré (REV-11-001) ;
  - un en-tête `Authorization: Bearer aaa.bbb.ccc` produit une erreur 500 au lieu d'un 401, dans les 7 API et la Gateway (REV-11-002) ;
  - la limite de 3 essais (RG-002) n'est pas atomique (REV-11-003) ;
  - le realm `professionals` délivre des jetons hors ligne de 30 jours au lieu de la session de 12 h (REV-11-004) ;
  - les validations du point d'arrêt 2 ne sont pas consignées, et deux tests d'intégration modifiés ne sont pas tracés comme rejoués (REV-11-005) ;
  - le guide d'environnement de recette, prérequis du cahier, fait encore démarrer les services avec la clé supprimée `Authentication:Authority`, ce qui les fait passer en silence sur l'identité de développement (REV-11-006).
- Six réserves mineures :
  - déconnexion mobile (REV-11-007) ;
  - jeton d'accès mobile jamais renouvelé hors déverrouillage (REV-11-008) ;
  - durcissement du realm `professionals` (REV-11-009) ;
  - empreinte des codes OTP (REV-11-010) ;
  - limite d'envois uniquement par numéro (REV-11-011) ;
  - documentation et trace (REV-11-012).

**Validations rejouées par le relecteur** (Windows, sans Docker, 07/12/2026) :

| Commande | Résultat |
| --- | --- |
| `dotnet build healthy.slnx` | 0 avertissement, 0 erreur |
| `dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"` | Domain 60, Application 61, ArchitectureTests 67, Web 116, Infrastructure 443 : **747 verts** |
| `dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"` | **41 verts** |
| `dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ContractCoverage\|FullyQualifiedName~ArchitectureTests\|FullyQualifiedName~FromServices"` (7 services) | 11 + 3 verts par service (77 + 21) |
| `dotnet format Healthy.{Shared,Gateway,Billing,Patient}/….slnx --verify-no-changes` | Aucun écart |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | **95 verts** |
| `cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B test` | **31 verts** (`NoOtpInLogsTest` 1, `OtpServiceTest` 13, `PhoneNumberTest` 15, `SimulatorSmsSenderTest` 2), BUILD SUCCESS |
| `npx ng test shared\|pro-portal\|patient-web --watch=false` | **182, 15 et 16 verts** |
| Sonde `JsonWebTokenHandler` 8.0.1 (version résolue par `Healthy.Shared.Infrastructure`), projet jetable dans le répertoire temporaire | `CanReadToken("aaa.bbb.ccc")` = vrai, puis `ReadJsonWebToken` lève `ArgumentException` (REV-11-002) |

Non rejoués (Docker sous WSL) : `./mvnw -B verify`, intégration .NET, `Healthy.E2E`. Les résultats consignés dans la note sont repris tels quels, sauf REV-11-005.

## Points

### REV-11-001 — La ressource `sms-simulator` est active par défaut : sans configuration, l'image sert publiquement les codes OTP de tout numéro

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Keycloak/healthy-keycloak-sms-otp/src/main/java/ci/healthy/keycloak/sms/SmsSimulatorResourceProviderFactory.java:17` : `active = session.getProvider(SmsSenderProvider.class) instanceof SimulatorSmsSender` ;
- `SmsSimulatorResource.java:149-157` : ressource anonyme qui renvoie le texte des SMS, donc le code ;
- `docker/keycloak/Dockerfile:19` : `kc.sh build` sans `--spi-sms-sender-provider` ;
- `docker-compose.yml` : `KC_SPI_SMS_SENDER_PROVIDER: simulator`, seule activation explicite ;
- `docs/RUNBOOKS.md:361` : « La ressource répond `404` si le simulateur n'est pas le fournisseur actif (production) » ;
- note, Task 3, écart 2 (« le cas inactif n'a pas de test d'intégration, limite »).

**Reference** : D4 (« ressource de realm de développement, qui n'existe que si le simulateur est actif ») ; DAT § 4, écart (1) (« active en développement seulement ») ; `CLAUDE.md` (« simulateur activable par configuration ») ; guide A.11.

**Constat** :

- Le JAR ne contient qu'une fabrique du SPI `sms-sender` : `SimulatorSmsSenderProviderFactory`.
- Keycloak retient comme fournisseur par défaut d'un SPI la valeur de `spi-<spi>-provider`. À défaut, il retient **l'unique fabrique présente** (`DefaultKeycloakSessionFactory.checkProvider`).
- Sans `KC_SPI_SMS_SENDER_PROVIDER`, `session.getProvider(SmsSenderProvider.class)` renvoie donc le simulateur, et la ressource est active.
- C'est aussi le cas d'une image construite par le Dockerfile du dépôt puis démarrée en `start --optimized` : l'option est figée au `kc.sh build`, où elle est absente.
- Toute personne qui atteint `/realms/patients/sms-simulator/messages?phone=…` lit le code de n'importe quel numéro. Elle peut donc ouvrir la session de n'importe quel patient, ou créer un compte au nom d'un numéro.
- L'activation est implicite, pas « par configuration ». Le runbook affirme l'inverse. Le cas inactif n'a aucun test.
- Il n'existe aujourd'hui aucun déploiement hors développement, d'où Majeur et non Bloquant. Mais l'arrivée de l'adaptateur HTTP (itération 13) ne corrigera pas d'elle-même un environnement de recette exposé qui reprendrait l'image sans la variable.

**Correction attendue** :

1. Rendre l'activation explicite et refusée par défaut. Par exemple, une option `enabled` (par défaut `false`) lue dans `init(Config.Scope)` de `SimulatorSmsSenderProviderFactory` et de `SmsSimulatorResourceProviderFactory`. Les deux fabriques implémentent `EnvironmentDependentProviderFactory.isSupported(Config.Scope)` : la ressource n'est alors **pas enregistrée** quand le simulateur n'est pas explicitement activé.
2. Dans `docker-compose.yml`, activer le simulateur par la nouvelle option (par exemple `KC_SPI_SMS_SENDER_SIMULATOR_ENABLED: "true"`), en plus du fournisseur.
3. Sans fournisseur activé, l'authenticator échoue proprement : le message `No sms-sender provider is configured` existe déjà.
4. Corriger `docs/RUNBOOKS.md:361`, `Healthy.Keycloak/README.md`, l'écart 2 de la Task 3 et la limite correspondante.

**Verification** :

- Test d'intégration ajouté à `SmsOtpFlowIT` ou nouveau `SimulatorDisabledIT` : conteneur démarré **sans** l'option d'activation, puis `GET /realms/patients/sms-simulator/messages?phone=%2B2250700000000` répond `404`.
- Avec l'option, les tests existants restent verts (`./mvnw -B verify` sous WSL, consigné).

**Decision** : A corriger

### REV-11-002 — Un jeton d'apparence JWS mais illisible fait lever une exception au sélecteur de schéma : 500 au lieu de 401

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/AuthenticationServiceExtensions.cs:152-156` : `CanReadToken` puis `ReadJsonWebToken(token).Issuer`, sans protection ;
- `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Authentication/MultiRealmAuthenticationTests.cs:139-144` : seul cas malformé testé, `"not-a-jwt"`.

**Reference** : D7 ; docstring de `SelectScheme` (« un jeton absent, illisible ou d'un émetteur inconnu est confié au premier schéma configuré, qui le refuse ») ; note, Task 5 (« jeton illisible : refusés ») ; sécurité § 10 (matrice « accordé, `403`, `404` et `401` ») ; `CLAUDE.md` (erreurs problem+json à code stable).

**Constat** :

- `CanReadToken` ne vérifie que la forme : trois segments base64url. `ReadJsonWebToken` décode l'en-tête et la charge utile, puis lève `ArgumentException` si l'un d'eux n'est pas un JSON valide ou si `iss` n'est pas une chaîne. Sonde rejouée avec `Microsoft.IdentityModel.JsonWebTokens` 8.0.1 sur `aaa.bbb.ccc`, `eyJhbGciOiJSUzI1NiJ9.bm90LWpzb24.c2ln` et `…eyJpc3MiOjF9…` : exception dans les trois cas.
- L'exception sort du `ForwardDefaultSelector`, donc du middleware d'authentification. Elle produit une erreur 500 (et une trace d'erreur) au lieu de `401 auth.unauthenticated`, dans les 7 API et la Gateway.
- N'importe quel client anonyme peut la provoquer, à volonté. Les journaux d'erreurs s'en trouvent pollués.

**Correction attendue** :

- Test rouge d'abord.
- Dans `SelectScheme`, encadrer la lecture par `try { … } catch (ArgumentException) { return fallback; }`. On peut aussi utiliser une lecture qui ne lève pas, par exemple `JsonWebTokenHandler.ReadToken` dans un bloc protégé, ou `JwtTokenUtilities` puis décodage protégé.
- Le schéma de repli refuse ensuite le jeton (401).

**Verification** :

- Nouveau cas `[Theory]` dans `MultiRealmAuthenticationTests` (`Given_TokenWithUnreadablePayloadOrNonStringIssuer_When_Authenticating_Then_RefusedWithoutException`), avec les trois jetons ci-dessus : `AuthenticateAsync(...).Succeeded` est faux, sans exception.
- Un cas `WebApplicationFactory` côté Gateway (`GatewayTwoRealmsTests`) : `GET` sur une route protégée avec `Authorization: Bearer aaa.bbb.ccc` répond `401` problem+json.

**Decision** : A corriger

### REV-11-003 — La limite de 3 essais par code (RG-002) n'est pas atomique : des vérifications simultanées dépassent la limite

**Gravite** : Majeur
**Emplacement** :

- `Healthy.Keycloak/healthy-keycloak-sms-otp/src/main/java/ci/healthy/keycloak/sms/OtpService.java:121` (`store.get(key)`), `:127-133` (comparaison), `:135-145` (`attempts + 1` réécrit par `store.put`) ;
- `KeycloakOtpStateStore.java:339-343` (`put` = `remove` puis `put`) ;
- note, Task 3, écart 4 (ne traite que le compteur d'envois).

**Reference** : RG-002 et US-001 critère 2 (3 essais) ; D3 ; sécurité § 10 (« tests de l'authenticator OTP : … nombre d'essais ») ; DAT § 4 (6 chiffres, 3 essais).

**Constat** :

- `verify` lit l'entrée, compare le code, puis réécrit `attempts + 1`. Plusieurs requêtes simultanées sur la même étape de code lisent toutes `attempts = 0` : chacune teste son code et aucune ne voit l'essai des autres.
- Un attaquant qui envoie des rafales parallèles pendant la fenêtre de traitement tente donc bien plus de 3 codes par code envoyé, multiplié par les 5 envois de l'heure.
- La note ne mentionne la course que pour le compteur d'envois (coût) et la juge acceptable. Elle est muette sur le compteur d'essais, qui protège l'accès au compte.
- `SingleUseObjectProvider.remove(key)` renvoie atomiquement la valeur retirée. Il permet une consommation exclusive.

**Correction attendue** :

1. Ajouter à `OtpStateStore` une opération `take(key)` qui retire et renvoie l'entrée : `singleUseObjects.remove(key)` dans `KeycloakOtpStateStore`, et l'équivalent synchronisé dans `InMemoryOtpStateStore`.
2. Dans `verify`, faire `take` puis comparer :
   - code valide : rien à réécrire ;
   - code erroné et `attempts + 1 < maxAttempts` : réécrire l'entrée avec `attempts + 1` ;
   - sinon : ne rien réécrire.
3. Une requête concurrente qui trouve l'entrée absente reçoit `Expired`, l'utilisateur redemande un code. La limite tient donc même en parallèle.
4. Option : appliquer `putIfAbsent` au verrou d'envoi. Sinon, consigner que la course sur le compteur d'envois reste acceptée.
5. Consigner la décision dans la note.

**Verification** :

- Nouveau test `OtpServiceTest.Given_ConcurrentVerifications_When_AllWrong_Then_AtMostThreeAttemptsAreEvaluated`. Un magasin en mémoire bloque `get`/`take` le temps de lancer N vérifications parallèles. Attendu : au plus 3 résultats `Wrong`/`TooManyAttempts`, les autres `Expired`.
- Avant correction, le test est rouge.
- `./mvnw -B test` vert ; `./mvnw -B verify` (WSL) vert, consigné.

**Decision** : A corriger

### REV-11-004 — Realm `professionals` : `offline_access` permet des jetons hors ligne de 30 jours, au-delà de la session de 12 h

**Gravite** : Majeur
**Emplacement** :

- `docker/keycloak/realm-professionals.json:96` : `offline_access` dans les rôles par défaut (`default-roles-professionals`) ;
- `:139`, `:235`, `:327` : `offline_access` dans les portées optionnelles de `healthy-backoffice`, `healthy-pro-web`, `healthy-e2e` (et `healthy-pro-mobile`) ;
- `:18-20` : aucune `offlineSessionIdleTimeout` ni durée maximale. Ce sont les valeurs par défaut de Keycloak : 30 jours d'inactivité, sans durée maximale.

**Reference** : D2 (« `professionals` : session de 12 h ») ; DAT § 4, ligne « Durées » (« Jeton d'accès 5 min ; session 12 h ») ; sécurité § 9 (départ d'un établissement, suspension : révocation des sessions).

**Constat** :

- Tout utilisateur du realm `professionals` détient `offline_access` par défaut.
- Un client public du realm peut demander `scope=openid offline_access`, ce qui ne demande que le code d'autorisation avec PKCE ou, pour `healthy-e2e`, le mot de passe. Il obtient alors un jeton de rafraîchissement hors ligne, valable 30 jours glissants et indépendant de la session SSO de 12 h.
- La borne de 12 h du DAT ne tient donc pas. Un compte à privilèges (`platform_admin`, `verifier`) peut détenir un jeton de longue durée.
- `RealmClaimsIT` ne vérifie que l'émission des claims et le TOTP, pas les durées.
- Le realm `patients` est, lui, conforme : la session hors ligne de 90 jours glissants y est voulue (NFR-014).

**Correction attendue** :

- Retirer `offline_access` des rôles par défaut du realm `professionals` et des portées optionnelles de ses clients.
- Le client `healthy-pro-mobile` (itération 15) en décidera explicitement, avec une durée bornée.
- À défaut, fixer `offlineSessionIdleTimeout` à 43 200 s et `offlineSessionMaxLifespanEnabled: true` avec `offlineSessionMaxLifespan: 43200`.
- Consigner la décision dans la note (D2).

**Verification** :

- Nouveau test `RealmClaimsIT.Given_ProfessionalClient_When_OfflineAccessRequested_Then_NoOfflineToken` : jeton par `healthy-e2e` avec `scope=openid offline_access`. Attendu : refus `invalid_scope`, ou jeton de rafraîchissement de type `Refresh` et non `Offline` (claim `typ` du jeton de rafraîchissement décodé).
- `./mvnw -B verify` vert sous WSL, consigné.

**Decision** : A corriger

### REV-11-005 — Validations du point d'arrêt 2 non consignées ; tests d'intégration de Billing modifiés sans trace de passage

**Gravite** : Majeur
**Emplacement** :

- `docs/realisation/implementation-notes/iteration-11.md:198` : « de Billing (`AuthorizationModeTests`, `TestAuthenticationKitTests`, **tests d'intégration non rejoués ici**) » ;
- `:204` : « (voir « Validations » plus bas) » : renvoi vers une section qui n'existe pas ;
- `:407` : « Tests verts au point d'arrêt 2 » sans décompte ;
- `Healthy.Billing/tests/Healthy.Billing.IntegrationTests/Api/AuthorizationModeTests.cs` et `TestAuthenticationKitTests.cs` : modifiés par `91b0364`.

**Reference** : Task 5 Step 3, Task 6 Step 3, Task 7 Step 3 (commandes à vérifier) ; `CLAUDE.md`, « Façon de travailler » points 4 et 5 ; mémoire de projet « intégration au point d'arrêt » (une passe WSL par point d'arrêt) ; critère d'acceptation 8.

**Constat** :

- Les Tasks 3, 4, 8, 9 et 10 ont un tableau de validations avec résultats. Les Tasks 5 à 7 n'en ont pas : aucun décompte de `dotnet test` Shared ou Gateway, ni des `ContractCoverage` et `ArchitectureTests` par service, ni de `dotnet format`.
- Les tests d'intégration de Billing modifiés à la Task 5 sont `Category=Integration` : clé `Authentication:Authority` renommée, messages adaptés. La note dit qu'ils n'ont pas été rejoués, et aucune passe ultérieure ne les mentionne. Seules les passes Maven et E2E sont consignées.
- Leur état réel est donc inconnu. Le relecteur ne peut pas les jouer (Docker).

**Correction attendue** :

- Jouer sous WSL, puis consigner commandes et décomptes dans une sous-section « Validations du point d'arrêt 2 » (qui rend le renvoi de la ligne 204 valide) :
  - `dotnet test Healthy.Billing/tests/Healthy.Billing.IntegrationTests --filter "Category=Integration"` ;
  - de même pour `Healthy.Shared/tests/Healthy.Shared.Infrastructure.IntegrationTests`.
- Y reporter aussi les résultats Windows des Tasks 5 à 7. Les valeurs de la présente revue peuvent servir de témoin : Shared 747, Gateway 41, 7 × (11 + 3).

**Verification** : la section existe, elle cite pour chaque commande la date et le nombre de tests verts ; les deux classes modifiées figurent dans la passe d'intégration.
**Decision** : A corriger

### REV-11-006 — Le guide d'environnement de recette, prérequis du cahier, démarre encore les services avec `Authentication:Authority` : ils basculent en silence sur l'identité de développement

**Gravite** : Majeur
**Emplacement** :

- `docs/realisation/recette/environnement-recette-locale.md:10`, `:101` (`$env:Authentication__Authority = 'http://localhost:8080/realms/healthy'`) et `:110` (jeton sur `realms/healthy`, client `healthy-api`) ;
- `docs/realisation/recette/iteration-11.md` (« Prérequis… Voir environnement-recette-locale.md ») ;
- note, Task 11 Step 1 (« seules les notes, revues et plans historiques … restent ») ;
- `AuthenticationServiceExtensions.cs:60-90`.

**Reference** : Task 11 Step 1 (documentation alignée) ; note, Task 5, écart 1 (« Toute surcharge … de l'ancienne clé est ignorée ; à repasser dans les documents ») ; critère 8.

**Constat** :

- Le document de recette locale est vivant : le cahier de l'itération 11 y renvoie. Il demande encore la clé supprimée et un realm qui n'existe plus.
- Un recetteur qui le suit lance les services en `Development`. Aucune clé `Realms:*` n'y étant renseignée, chaque service démarre **sans erreur** avec l'identité de développement `admin`.
- Un cas « Keycloak » est alors joué sans Keycloak, avec un faux positif : le jeton envoyé est ignoré et tout est accordé.
- Le `git grep` de la Task 11 a classé ce fichier à tort parmi l'historique.

**Correction attendue** :

1. Mettre à jour `environnement-recette-locale.md` :
   - `Authentication__Realms__Professionals__Authority` et `…__Patients__Authority` ;
   - realm `professionals` ;
   - client `healthy-e2e` pour le jeton par mot de passe ;
   - utilisateurs du realm.
2. Recommandé : au démarrage, lever une `InvalidOperationException` si `Authentication:Authority` est renseignée (« obsolete key, use Authentication:Realms:*:Authority »). La bascule silencieuse devient impossible. Test rouge d'abord.

**Verification** :

- `git grep -nE "Authentication__Authority|realms/healthy" -- docs/realisation/recette/environnement-recette-locale.md` est vide.
- Si le point 2 est retenu : nouveau test `AuthenticationServiceExtensionsTests.Given_ObsoleteAuthorityKey_When_Registering_Then_Throws` vert.

**Decision** : A corriger (orchestrateur, 07/12/2026 : y compris le refus au démarrage de l'ancienne clé `Authentication:Authority`, test rouge d'abord)

### REV-11-007 — Déconnexion mobile : la session locale n'est pas effacée si l'appel de déconnexion échoue autrement que par `HttpRequestException`

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Mobile/src/Healthy.Mobile.Core/Authentication/SessionService.cs:111-112` : `await _authentication.SignOutAsync(…)` **puis** `_store.ClearAsync` ;
- `Healthy.Mobile/src/Healthy.Mobile.Patient/Authentication/OidcAuthenticationService.cs:86` : seul `HttpRequestException` est intercepté.

**Reference** : D12 ; US-002 ; note, Task 10, écart 6 (« révocation … puis effacement local »).

**Constat** :

- Un dépassement du délai du `HttpClient` lève `TaskCanceledException`, et d'autres erreurs (`UriFormatException`…) restent possibles. L'exception remonte de `SessionService.SignOutAsync` avant `ClearAsync`.
- Le jeton de rafraîchissement de 90 jours reste alors dans `SecureStorage` après une déconnexion demandée par l'utilisateur.
- L'exception sort aussi de la commande `SignOutCommand`, sans traitement dans `AccountViewModel`.

**Correction attendue** :

- Dans `SessionService.SignOutAsync`, effacer la session locale dans un `finally`, ou avant l'appel distant, puis tenter la révocation sans propager d'erreur réseau.
- Intercepter aussi `TaskCanceledException` hors annulation de l'appelant dans `OidcAuthenticationService.SignOutAsync`.

**Verification** :

- Nouveau test `SessionServiceTests.Given_RevocationThrows_When_SigningOut_Then_StoreClearedAndAccessTokenForgotten` : le faux `IAuthenticationService` lève `TaskCanceledException`. Rouge avant, vert après.
- `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` vert.

**Decision** : A corriger

### REV-11-008 — Mobile : le jeton d'accès (5 min) n'est jamais renouvelé hors déverrouillage

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Mobile/src/Healthy.Mobile.Core/Authentication/SessionService.cs:43` et `:117` : jeton d'accès fixé à la connexion et au déverrouillage seulement ;
- `BearerTokenHandler.cs:19-23` : jeton joint tel quel, aucun traitement de l'expiration ni du `401`.

**Reference** : D12 ; DAT § 4 (jeton d'accès 5 min) ; guide C.2.

**Constat** :

- Cinq minutes après la connexion, tout appel authentifié part avec un jeton expiré et reçoit `401`.
- Sans effet visible à cette itération : seul `GET /health`, anonyme, est appelé.
- Les écrans de l'itération 13 en dépendront. La note n'en fait pas une limite.

**Correction attendue** : consigner la limite dans la note (« Limites restantes ») avec sa correction planifiée : rafraîchissement par `RefreshAsync` avant expiration, ou sur `401` une seule fois, dans un `DelegatingHandler` de Core. Ou l'implémenter dès maintenant avec un test.
**Verification** : limite présente dans la note et reprise au plan de l'itération 13, ou test `BearerTokenHandlerTests.Given_ExpiredAccessToken_When_Sending_Then_RefreshedOnceAndRetried` vert.
**Decision** : Reporté en limite restante (orchestrateur, validé par l'utilisateur le 07/12/2026) : renouvellement du jeton d'accès mobile hors déverrouillage à traiter avec les premiers écrans métier mobiles ; consigner dans « Limites restantes » de la note

### REV-11-009 — Realm `professionals` : le flux par mot de passe contourne le TOTP obligatoire, et aucune protection contre la force brute n'est active

**Gravite** : Mineur
**Emplacement** :

- `docker/keycloak/realm-professionals.json:304-311` (`healthy-e2e`, `directAccessGrantsEnabled: true`, flux « direct grant » par défaut, sans la condition `mfa_required`) ;
- même fichier : `bruteForceProtected` absent (désactivé) ;
- `docs/SECURITE.md:24`.

**Reference** : D6 (TOTP obligatoire pour `establishment_admin`, `platform_admin`, `verifier`) ; DAT § 4 (« Mot de passe + TOTP obligatoire ») ; décision de l'utilisateur sur `healthy-e2e` (non remise en cause).

**Constat** :

- Le flux « direct grant » par défaut ne demande un OTP qu'à un utilisateur qui en a **déjà configuré** un. Les comptes `platform-admin` et `platform-verifier`, qui n'en ont pas, obtiennent donc un jeton par `healthy-e2e` avec leur seul mot de passe.
- Les realms exportés sont de développement (`SECURITE.md` l'énonce). Mais cette conséquence n'est écrite nulle part.
- Par ailleurs, le mot de passe des professionnels n'est protégé par aucun verrouillage temporaire.

**Correction attendue** :

1. Documenter dans `SECURITE.md` et la note que `healthy-e2e` contourne le TOTP et ne doit exister dans aucun realm hors développement. Ou lui associer un flux « direct grant » qui refuse les utilisateurs `mfa_required`.
2. Activer `bruteForceProtected` dans `professionals`, avec un verrouillage temporaire (`failureFactor` de l'ordre de 5, `permanentLockout: false`). Ou consigner pourquoi non.

**Verification** : relecture de `SECURITE.md` et de la note. Si le point 2 est retenu : `RealmClaimsIT.Given_RepeatedWrongPasswords_When_SigningIn_Then_TemporarilyLocked` vert sous WSL.
**Decision** : A corriger partiellement (orchestrateur, validé par l'utilisateur le 07/12/2026) : activer la protection contre la force brute du realm `professionals` ; le contournement du TOTP par `healthy-e2e` est consigné en limite propre aux realms de développement exportés (note et `Healthy.Keycloak/README.md`)

### REV-11-010 — L'empreinte SHA-256 du code ne protège pas un code à 6 chiffres ; la documentation la présente comme une protection

**Gravite** : Mineur
**Emplacement** :

- `Healthy.Keycloak/healthy-keycloak-sms-otp/src/main/java/ci/healthy/keycloak/sms/OtpService.java:17-18` (Javadoc « jamais le code en clair »), `:108` et `:153-159` (`SHA-256(phone + ":" + code)`, sans sel ni secret) ;
- note, Task 3 Step 3.

**Reference** : D3 (« compteurs et codes dans le stockage à usage unique … jamais dans un journal ») ; guide A.11.

**Constat** :

- Le numéro est connu (il fait partie de la clé). L'espace des codes est de 10⁶.
- Toute personne qui lit l'entrée retrouve le code en une fraction de seconde : vidage du cache Infinispan, copie mémoire, accès d'administration au cache.
- L'empreinte n'apporte donc aucune protection réelle. Le texte laisse croire le contraire.
- Le risque reste faible : durée de 5 minutes, stockage interne.

**Correction attendue** : au choix :

- calculer un HMAC-SHA-256 avec une clé secrète du nœud ou du realm (par exemple une clé dérivée générée au démarrage, partagée par la configuration en multi-nœuds) ;
- ou corriger la Javadoc et la note : « empreinte non réversible en pratique seulement pour un attaquant sans accès au stockage ; le stockage est interne et borné à 5 minutes ».

**Verification** : relecture du code ou de la Javadoc et de la note ; `./mvnw -B test` vert.
**Decision** : A corriger (orchestrateur, 07/12/2026) : reformuler la Javadoc et la note (l'empreinte sans sel d'un code à 6 chiffres n'est pas une protection) ; pas de changement de mécanisme

### REV-11-011 — La limite d'envois ne porte que sur le numéro : envois massifs vers des numéros différents non bornés

**Gravite** : Mineur
**Emplacement** :

- `OtpService.java:73-115` (compteur par numéro seulement) ;
- note, Task 3, écart 4 (« risque jugé acceptable pour un SMS (le coût est borné) ») ;
- D4 (adaptateur de l'agrégateur à l'itération 13).

**Reference** : RG-002 (5 envois par heure et par numéro, respecté) ; `CLAUDE.md` (intégrations externes derrière un port) ; risque du plan « limite d'envois contournée ».

**Constat** :

- La règle RG-002 est respectée. Mais un client anonyme peut demander un code pour une suite de numéros différents, 5 fois par heure chacun, sans aucune borne par adresse IP ni globale.
- Avec le simulateur, c'est sans coût. Avec l'agrégateur réel, c'est un vecteur classique de fraude aux SMS (« SMS pumping ») et de coût.
- Le coût n'est donc borné que par numéro, contrairement à ce que dit la note.

**Correction attendue** : consigner la limite dans la note (« Limites restantes ») avec sa correction planifiée avant la mise en service de l'adaptateur HTTP (itération 13) : limite par adresse IP et plafond global, côté fournisseur ou en amont (proxy, WAF). Corriger la phrase « le coût est borné ».
**Verification** : relecture de la note et du plan de l'itération 13.
**Decision** : Reporté en limite restante (orchestrateur, validé par l'utilisateur le 07/12/2026) : limite d'envois par appareil ou adresse IP à traiter avec l'adaptateur HTTP de l'agrégateur (itération 13) ; consigner dans « Limites restantes » de la note

### REV-11-012 — Documentation et trace non alignées sur le réalisé

**Gravite** : Mineur
**Emplacement** :

- `docs/SECURITE.md:24` : « Les realms ne définissent aucun rôle composite ». Or `platform_admin` et `verifier` sont composites (`mfa_required`, `realm-professionals.json`, rôles), comme le dit la note (Task 4, « Flux »).
- `docs/cadrage/HEALTHY-Guide-Conception-Technique.md:212` (B.2) : « le sélecteur dans la coque arrive à l'itération 11 ». Le sélecteur est livré, et seul C.2 a été mis à jour.
- `docs/realisation/recette/iteration-11.md:37`, `:39`, `:51` (CT-11-001, 003, 015) : « 34 unitaires et 14 d'intégration verts ». Après les corrections du point d'arrêt 1, la note dit 31 et 15 (`:180`).
- `docs/RUNBOOKS.md:361` : « (production) » (voir REV-11-001).
- `Healthy.Keycloak/healthy-keycloak-sms-otp/src/test/java/ci/healthy/keycloak/it/RealmClaimsIT.java:52` : commentaire encodé en ISO-8859-1 (« r\xF4les »), dans un projet déclaré UTF-8 (`pom.xml:16`). Seul fichier du diff qui n'est pas en UTF-8.

**Reference** : Task 11 Step 1 (documentation alignée) ; critère 8 ; `CLAUDE.md` (« préserver … l'encodage »).
**Constat** : voir l'emplacement. Écarts de forme, sans effet sur le comportement.
**Correction attendue** :

- `SECURITE.md:24` : « les seuls rôles composites sont `platform_admin` et `verifier`, qui incluent `mfa_required` (D6) ».
- Guide B.2 : « réalisé à l'itération 11 (`EstablishmentSelectorComponent`) ».
- Cahier : décomptes 31 et 15 aux trois lignes.
- `RUNBOOKS.md` : selon REV-11-001.
- `RealmClaimsIT.java` : réenregistrer en UTF-8 (fins de ligne inchangées).

**Verification** :

- `git grep -n "aucun rôle composite\|arrive à l'itération 11\|34 unitaires et 14"` est vide sur les trois fichiers.
- `iconv -f utf-8 -t utf-8 Healthy.Keycloak/healthy-keycloak-sms-otp/src/test/java/ci/healthy/keycloak/it/RealmClaimsIT.java` sort en code 0.

**Decision** : A corriger

## Points verifies sans remarque

**Trace et recette (Tasks 1 et 2).**

- Note avec D1 à D18, base `cc663bd`, prérequis du poste ; section « Iteration 11 » dans `docs/realisation/README.md`.
- La matrice existait déjà : section ajoutée, écart consigné. Mention « US-001 critère 4 : itération 13 » présente.
- Cahier CT-11-001 à 017, avec exigence, tâche, type et test cité. Les classes citées existent : `SmsOtpFlowIT`, `RealmClaimsIT`, `PolicyCatalogueTests`, `AccessGuardTests`, `PolicyCoverageTests`, `IdentityE2ETests`, `SessionPolicyTests`, `SessionServiceTests`, `MobileArchitectureTests`.

**Authenticator (Task 3).**

- RG-001 : `+225` ou `00225` suivi de 10 chiffres, séparateurs tolérés, normalisé en E.164 (`PhoneNumber.java`).
- RG-002 :
  - code de 6 chiffres par `SecureRandom` ;
  - durée de 5 minutes ;
  - 3 essais, puis nouveau code exigé ;
  - 5 envois par heure ; au sixième, refus d'une heure avec l'heure de nouvel essai.
  - Valeurs dans `OtpPolicy.defaults()`, testées par `OtpServiceTest` (13 cas) ; réserve sur la concurrence : REV-11-003.
- Comparaison en temps constant (`MessageDigest.isEqual`). Le compte est créé **après** la vérification (nom d'utilisateur E.164, rôle `patient`). Un numéro existant est connecté sans second compte ; un compte désactivé est refusé.
- Aucun code dans un journal : seuls des numéros masqués (`+225********01`) sont écrits. Prouvé par `NoOtpInLogsTest` et par la recherche dans les journaux du conteneur (`SmsOtpFlowIT`, note).
- Thème `seneya` en `fr` et `en`. Les valeurs ré-affichées (`phone`) passent par l'échappement automatique de FreeMarker du thème de connexion.
- Wrapper Maven 3.3.2 en `only-script`, avec somme SHA-512 de la distribution. Image Keycloak 25.0 et `eclipse-temurin:21-jdk` épinglées par empreinte. `mvnw` en LF. Dependabot `maven` ignore `org.keycloak:*` (version liée à l'image).

**Realms (Task 4).**

- Clients `healthy-patient-web`, `healthy-patient-mobile`, `healthy-pro-web`, `healthy-pro-mobile` et `healthy-backoffice` :
  - publics, sans secret ;
  - `pkce.code.challenge.method = S256` ;
  - flux standard seul : ni implicite, ni flux par mot de passe, ni compte de service ;
  - mapper d'audience `healthy-api` ;
  - URI de redirection et de déconnexion limitées aux ports de développement et aux schémas `ci.healthy.seneya.*://callback`.
- `healthy-e2e` : flux par mot de passe seul (décision de l'utilisateur) ; refus du flux par mot de passe sur `healthy-backoffice` testé.
- Durées :
  - jeton d'accès de 300 s dans les deux realms ;
  - `patients` : 90 jours glissants (`offlineSessionIdleTimeout` 7 776 000, sans durée maximale) ;
  - `professionals` : SSO de 12 h (réserve sur les jetons hors ligne : REV-11-004).
- Profil déclaratif : `patient_id`, `establishments` et `professional_id` en lecture et écriture réservées à l'administrateur. Politique des attributs non gérés absente, donc désactivée. Tentative de modification par l'API de compte sans effet (`RealmClaimsIT`).
- Flux `pro-browser` : TOTP obligatoire si `mfa_required` (composite de `platform_admin` et `verifier`, attribué à `pro-estab-admin`) ; demandé s'il est configuré pour les autres. Testé pour les quatre profils.
- `platform_roles` par le mapper standard ; mappers ajoutés aussi à `healthy-e2e`. Rôles hérités temporaires (D1), rôle `user` supprimé.

**Services et Gateway (Tasks 5 à 7).**

- Deux schémas `Patients` et `Professionals` :
  - `ValidateIssuer`, `ValidateAudience` (`ValidAudience` = `Authentication:Audience`, obligatoire) et `ValidateLifetime` (tolérance de 30 s) ;
  - clés et émetteur tirés des métadonnées de chaque realm ;
  - `RequireHttpsMetadata` actif sauf configuration explicite.
- Garde hors `Development` conservée (exception sans émetteur, testée pour Production, Staging et Testing).
- `KeycloakRoleClaimsTransformation` :
  - ne retient de `platform_roles` que les quatre rôles de plateforme (décision de l'utilisateur), de façon idempotente ;
  - `patient_id`, `professional_id` et `establishments` lus du jeton.
- `ICurrentUser` dans Application, sans donnée de santé ; identité de développement D16 (JSON et ancien format, UUID invalides refusés au démarrage).
- Politiques : valeur égale à l'identifiant ; les 25 `x-policy` du contrat ont une constante ; aucune opération sans `x-policy`. Les politiques héritées sont inchangées et toujours résolues.
- `EstablishmentRoleRequirement` ne lit que le claim `establishments` pour l'établissement actif : un rôle d'établissement porté comme rôle de realm n'ouvre rien (test dédié). `AnyOfRequirement` n'accepte que des alternatives de rôle de realm ou d'établissement (vérifié à la construction).
- `IAccessGuard` : `IsSelf`, `IsSelfProfessional`, `IsSelfOrGuardianAsync` (écart de nom consigné), `IsActiveEstablishment`. Anonyme sans portée ; `NoGuardianshipReader` par défaut. Règle 11.A.1 (`IAccessGuard` réservé aux `*Handler` de la couche Application) prouvée par types fautifs et appliquée aux 7 services.
- Contrôle `x-policy` :
  - fixture (égalité, autre politique, absente, `[Authorize]` sans politique, `[AllowAnonymous]` à tort, route du `legacy-endpoints.txt`, route d'un autre service) ;
  - mutation CT-11-013 consignée ;
  - Gateway branchée (routes YARP exclues) ;
  - contenu de `legacy-policies.txt` égal au tableau de la note (Patient 3, Appointment 5, Billing 1, Notification 2), plafonds en constantes.
- `docker-compose.full.yml` : deux émetteurs ; mode Development seulement si les deux sont vides.
- Inventory (gelé, H3) : seuls `appsettings.json`, le README et un test d'architecture changent. Aucune évolution fonctionnelle.

**Web (Tasks 8 et 9).**

- `keycloak-js` en code d'autorisation avec PKCE S256 (`check-sso`), jetons en mémoire seulement (aucun `localStorage`).
- Configuration par application :
  - `patient-web` : `patients` / `healthy-patient-web` ;
  - `pro-portal` : `professionals` / `healthy-pro-web` ;
  - back-office : `professionals` / `healthy-backoffice`, aussi dans `40-env.sh` et `docker-compose.full.yml`.
- `authGuard` sur la coque de `patient-web` et de `pro-portal`. `patient-web` n'enregistre pas `establishmentInterceptor` (test existant).
- Sélecteur :
  - rien sans établissement, affichage seul pour un établissement, liste sinon ;
  - `reconcile` conserve un choix mémorisé seulement s'il appartient au claim ;
  - la bascule change `X-Establishment-Id` (test de bout en bout avec l'intercepteur).
- La Gateway reste juge : l'en-tête hors claim donne `403 establishment.not_member`, constaté avec un vrai jeton (E2E, note).
- Clés `auth.*` et `establishmentSelector.*` à parité `fr` / `en` ; `errors.establishment.not_member` traduit (test). Seuils de couverture relevés par cliquet (`patient-web` et `pro-portal` 92, `shared` 99/93).
- E2E : 3 cas ajoutés, aucun cas existant modifié (`git diff` de `Healthy.E2E`) ; 26 tests verts consignés.

**Mobile (Task 10).**

- `Duende.IdentityModel.OidcClient` 7.1.1 (Apache-2.0) et `Plugin.Maui.Biometric` 0.1.2 (MIT), licences consignées.
- PKCE par `OidcClient`, portée `openid offline_access`. `RequireHttps` de la découverte désactivé seulement sous `#if DEBUG` ; autorité HTTPS par défaut en Release.
- Seul le jeton de rafraîchissement est stocké, dans `SecureStorage`. Magasin corrompu : valeur effacée, puis OTP. `android:allowBackup="false"`.
- Règle des 90 jours :
  - `SessionPolicy`, limite à `>= 90` jours, testée à 0, 30, 89, 90, 91 et 400 jours ;
  - fenêtre glissante à chaque rafraîchissement ;
  - session révoquée (`invalid_grant`) : effacement puis OTP ;
  - réseau indisponible : session conservée ;
  - biométrie demandée seulement dans la fenêtre.
- Core sans MAUI, sans OIDC et sans biométrie (règles d'architecture) ; Pro sans paquet d'authentification (D13).
- REV-10-013 :
  - `network_security_config.xml` limité à `10.0.2.2`, sans `base-config` ;
  - ressource incluse seulement en Debug et référencée sous `#if DEBUG` ;
  - manifeste commun sans clair ;
  - étape CI `aapt2` + `unzip -l`, qui échoue aussi si l'APK est absent ou illisible ;
  - `HttpClient` fourni par `IHttpClientFactory`.
- Seuil `Mobile.Core` relevé à 97 (cliquet).

**CI, documentation, conventions (Task 11).**

- Job `keycloak` : actions épinglées par SHA déjà utilisés dans le dépôt, `permissions: contents: read`, `persist-credentials: false`, rapports en artefact. Aucune action tierce.
- `CLAUDE.md`, `README.md`, `docs/SECURITE.md`, `docs/RUNBOOKS.md` (lecture du simulateur, révocation de session), `docs/CHAINE_CI_CD.md`, `docs/FRONTEND_ARCHITECTURE.md`, `Healthy.Mobile/README.md`, `Healthy.Keycloak/README.md`, DAT § 4 et guide C.2 : alignés, sauf REV-11-006 et REV-11-012.
- Langue :
  - commentaires, Javadoc et `///` en français ;
  - messages de log et d'exception en anglais (`SMS OTP sent to %s`, `At least one token issuer is required…`) ;
  - commentaires d'infrastructure en anglais, comme l'existant.
- Aucun test existant supprimé. Les adaptations (renommage de la clé `Authentication:Authority`, `ParseEstablishments` qui renvoie des appartenances, mise en place `AUTH_CONFIG` des specs web, `RealmClaimsIT` après le retrait du mapper Java) sont justifiées dans la note, sans affaiblir les assertions de fond.
- Aucune nouvelle interface CQRS : `CqrsConventions` est inchangée, à juste titre. Les `FromServicesResolutionTests` des 7 API restent verts.
