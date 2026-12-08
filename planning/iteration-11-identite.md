# Iteration 11 - Identité

**Goal:** Les patients s'inscrivent et se reconnectent avec leur numéro de téléphone et un code reçu par SMS, puis déverrouillent l'application mobile par biométrie ; les professionnels se connectent à leur realm et choisissent l'établissement au titre duquel ils agissent ; les services reconnaissent les deux realms et disposent des politiques POL-1xx et de `IAccessGuard`, prêts pour les premières routes métier de l'itération 12.
**Architecture:** Couche identité du [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 4 (deux realms, authenticator OTP SMS, claims spécifiques) et [sécurité](../docs/cadrage/HEALTHY-Securite.md) § 2 à 5 et 9 à 10. Aucune route métier ni aucun événement n'est ajouté : les politiques et `IAccessGuard` sont livrés et testés pour les routes des itérations 12 et suivantes ; les claims `establishments` et `patient_id` viennent d'attributs Keycloak, alimentés à partir de l'itération 12 (Staff) et de l'itération 13 (Patient).
**Tech Stack:** Keycloak 25.0 (image épinglée), Java 21, Maven (wrapper versionné), JUnit 5, Testcontainers ; .NET 10, ASP.NET Core (JWT Bearer, autorisation), xUnit, Shouldly, Moq ; Angular 22.3, `keycloak-js`, Vitest ; .NET MAUI, `WebAuthenticator`, client OIDC (D12), `SecureStorage`, biométrie (D12) ; GitHub Actions.
**Reference executable:** `docker/keycloak/`, `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/` et `Authorization/`, `Healthy.Shared/src/Healthy.Shared.Web/Establishments/`, `Healthy.Gateway/`, `Healthy.Web/projects/shared/auth/`, `Healthy.Web/projects/{patient-web,pro-portal,backoffice}/`, `Healthy.Mobile/`, `Healthy.E2E/`, `.github/workflows/` ; contrats : [DAT](../docs/cadrage/HEALTHY-Architecture-Technique.md) § 3 et 4 ; [sécurité](../docs/cadrage/HEALTHY-Securite.md) ; [guide de conception](../docs/cadrage/HEALTHY-Guide-Conception-Technique.md) A.4, A.7, A.13, B.2, C.2 ; [spécifications « Comptes »](../docs/cadrage/HEALTHY-Specifications-Fonctionnelles-Comptes.md) (US-001, US-002, US-017 ; RG-001 à RG-003) ; [`openapi.yaml`](../docs/api-reference/openapi.yaml) (`securitySchemes`, `x-policy`, `x-abac`) ; [`docs/SECURITE.md`](../docs/SECURITE.md) (politiques actuelles POL-001 à POL-006).

## Analyse de l'itération 10 et de l'existant

- **Itération 10 close le 07/12/2026** : workspace `Healthy.Web` (back-office, `patient-web`, `pro-portal`), `Healthy.Mobile` (Core, UI, Patient, Pro), charte Vitalité, clients générés (`ng-openapi-gen`, Kiota). Les squelettes n'ont **ni authentification ni appel d'API**. `shared/auth` (service `keycloak-js` paramétré par URL, realm et client) et `shared/establishment` (`ActiveEstablishmentService`, `establishmentInterceptor`, branché dans `pro-portal`) sont prêts ; le sélecteur d'établissement manque.
- **Reprises de l'itération 10** : REV-10-013 (mobile : URL de développement `http://10.0.2.2:5160` en clair, refusée par Android 9 et plus sans configuration réseau limitée au Debug ; `HttpClient` créé par appel) ; CT-10-012 (premier déclenchement de `mobile-ios.yml`, reporté par l'utilisateur) ; seuils de couverture des squelettes mesurés sur peu de lignes, à réajuster quand ils grandissent (limite 6) ; catalogue d'erreurs `.resx` synchronisé avec le web par `ErrorCatalogSyncTests` (les clés `auth.*` ajoutées ici y passent).
- **Reprises de l'itération 09** : identité de développement limitée au claim `establishments` sans rôles (limite 4) ; `IAccessGuard` et politiques POL-1xx reportés ici ; vérification de l'égalité entre la politique d'une route et son `x-policy` annoncée pour cette itération (limite 8) ; D13 (écriture au titre d'un patient acceptée dans tout établissement au niveau base, contrôle applicatif par `IAccessGuard`).
- **Identité actuelle** : un seul realm `healthy` (`docker/keycloak/realm-healthy.json`, client public `healthy-api`, rôles hérités `admin`, `doctor`, `nurse`, `receptionist`, `billing_staff`, `user`, utilisateurs `e2e-admin` et `recette-user`), Keycloak 25.0 en `start-dev --import-realm`. Les services et la Gateway valident **un seul émetteur** (`Authentication:Authority`, audience `healthy-api` obligatoire) ; `KeycloakRoleClaimsTransformation` lit `realm_access` et `resource_access` ; `Policies` ne contient que les politiques héritées (`RequireAdmin`… POL-001 à POL-006). Consommateurs du realm : `docker-compose.full.yml`, `Healthy.E2E` (jeton par mot de passe), le back-office (`environment*.ts`), des tests (URL factice).
- **Contrat** : `openapi.yaml` déclare les schémas `patients` et `professionals` et porte un `x-policy` sur ses 79 opérations (POL-100 à POL-193) ; aucune de ces opérations n'est encore implémentée (routes héritées figées dans les `legacy-endpoints.txt`).
- **Poste** : JDK 21 installé (prérequis Android de l'itération 10) ; **Maven absent** (D3 : wrapper versionné, aucune installation globale).

## Objectif

Livrer l'identité de la plateforme : deux realms configurés comme le DAT, l'authenticator OTP SMS (avec son simulateur), la validation des jetons des deux realms par les services et la Gateway, les politiques POL-1xx, `IAccessGuard`, l'identité de développement étendue, la connexion des applications `patient-web`, `pro-portal`, back-office et Patient mobile (avec déverrouillage biométrique), et le sélecteur d'établissement du portail pro.

## Périmètre

**Inclus :** US-001 (critères 1 à 3, D17), US-002, US-017 (D11) ; realms `patients` et `professionals`, clients, rôles, mappers, durées de session, MFA des rôles à privilèges ; authenticator OTP SMS et simulateur SMS ; image Keycloak avec le fournisseur ; deux schémas JWT dans les services et la Gateway ; politiques POL-100 à POL-193 ; `IAccessGuard` (conditions `self`, `self-or-guardian`, `active-establishment`) ; contrôle `x-policy` ; identité de développement étendue ; connexion web (trois applications) et mobile Patient ; sélecteur d'établissement ; REV-10-013 ; premier déclenchement iOS ; matrice de traçabilité (P3) ; documentation.

**Exclus :** profil patient, âge minimal (US-001 critère 4), consentement initial et `patient.registered` (itération 13 : `updateMyPatientProfile`, `grantConsent`, D17) ; alimentation des attributs `establishments` et `professional_id` par Staff (`staff.membership-changed`, itération 12) et de `patient_id` par Patient (itération 13) ; adaptateur HTTP de l'agrégateur SMS (contrat avant la recette de l'itération 13, D4) ; conditions `care-relationship` et `own-agenda` (itérations 15 et 16) ; connexion de l'application Pro mobile (D13) ; filtre de signature des webhooks (POL-101 : itération 17) ; migration des routes héritées vers les politiques POL-1xx (au fil des itérations de domaine) ; changement de numéro par le support (US-018, itération 13) ; révocation d'appareil depuis le web (écran de l'itération 13 ; la révocation par la console Keycloak suffit ici).

### Choix de cadrage

| N° | Décision | Justification |
| --- | --- | --- |
| D1 | **Deux realms seulement** (validée le 07/12/2026) : `patients` et `professionals`, exportés dans `docker/keycloak/realm-patients.json` et `realm-professionals.json` ; le realm `healthy` est **supprimé**. Les rôles hérités (`admin`, `doctor`, `nurse`, `receptionist`, `billing_staff`) deviennent **temporairement** des rôles du realm `professionals`, à côté des rôles cibles (sécurité § 2.2), jusqu'à la migration des routes héritées ; le rôle `user` disparaît (sécurité § 2.3). Le back-office passe au client `healthy-backoffice` de `professionals` ; `Healthy.E2E` et ses utilisateurs (`e2e-admin`, `recette-user`) aussi. | DAT § 4 (deux realms, deux émetteurs) ; un troisième émetteur hérité prolongerait une configuration à supprimer de toute façon. Alternative : garder `healthy` jusqu'à la migration des routes héritées (aucun changement pour le back-office et l'E2E, mais trois émetteurs à valider partout). |
| D2 | Clients et durées (DAT § 4) : clients **publics avec PKCE (S256)** `healthy-patient-web`, `healthy-patient-mobile` (realm `patients`), `healthy-pro-web`, `healthy-pro-mobile`, `healthy-backoffice` (realm `professionals`), tous en code d'autorisation seulement (aucun flux par mot de passe) ; un client de test **`healthy-e2e`** (realm `professionals`), seul autorisé au flux par mot de passe pour les tests E2E, présent uniquement dans les realms de développement exportés (décision du 07/12/2026) ; chaque client reçoit l'audience `healthy-api` par un mapper d'audience (les services exigent cette audience, AN-07-09). Jeton d'accès 5 min dans les deux realms ; `patients` : session hors ligne de 90 jours glissants (`offline_access`, NFR-014) pour le mobile ; `professionals` : session de 12 h. URI de redirection de développement : ports 4200 (back-office), 4201 (`patient-web`), 4202 (`pro-portal`) ; schémas `ci.healthy.seneya.patient://callback` et `ci.healthy.seneya.pro://callback`. Aucun secret de client. | Clients publics : aucune application cliente ne peut garder un secret ; PKCE obligatoire (OAuth 2.1). |
| D3 | **Authenticator OTP SMS** : projet Maven `Healthy.Keycloak/healthy-keycloak-sms-otp/` (Java 21, **Maven Wrapper** versionné, aucune installation globale), compilé contre les API de Keycloak **de la version de l'image** (25.0.x). Un authenticator unique pour le flux `browser` du realm `patients` : saisie du numéro (RG-001 : `+225` suivi de 10 chiffres, normalisé en E.164), envoi du code, saisie du code. Le code a 6 chiffres, vaut 5 minutes et accepte 3 essais ; au-delà, un nouveau code est exigé (RG-002). Au plus 5 envois par heure et par numéro ; au-delà, refus pendant 1 heure avec l'heure de nouvel essai. Compteurs et codes dans le stockage à usage unique de Keycloak (`SingleUseObjectProvider`, durée de vie bornée), jamais dans un journal. Si le numéro n'a pas de compte, le compte est **créé après la vérification du code** (nom d'utilisateur = numéro E.164, rôle par défaut `patient`) ; sinon l'utilisateur est connecté. Gabarits FreeMarker d'un thème de connexion `seneya` minimal (formulaires numéro et code, messages `fr` et `en`). | Guide A.13 et DAT § 4 (compte créé à la vérification de l'OTP). Le stockage à usage unique est partagé entre les nœuds Keycloak : les limites tiennent avec plusieurs instances. |
| D4 | **SMS derrière un port** (validée le 07/12/2026) : interface `SmsSender` dans le fournisseur, choisie par l'option SPI `sms-sender` ; seule l'implémentation **`simulator`** est livrée : elle garde en mémoire les derniers messages par numéro et les expose par une ressource de realm de développement (`GET /realms/patients/sms-simulator/messages?phone=…`), qui **n'existe que si le simulateur est actif**. L'adaptateur HTTP de l'agrégateur arrive quand son contrat est connu (avant la recette de l'itération 13). Le code n'apparaît dans aucun journal, y compris avec le simulateur (guide A.11 : masquage des OTP). | Convention « intégrations externes derrière un port, avec simulateur » (`CLAUDE.md`) ; agrégateur non choisi. Les tests JUnit, l'E2E et la recette lisent le code sans journal. |
| D5 | **Claims** : realm `patients` : `patient_id` (attribut d'utilisateur `patient_id`) ; realm `professionals` : `establishments` (attribut d'utilisateur JSON, mapper « attribut d'utilisateur » de type JSON, forme `[{"id":"<uuid>","roles":["practitioner"]}]`), `professional_id` (attribut), `platform_roles` (mapper standard « rôle de realm » vers le claim `platform_roles` : il porte **tous** les rôles du realm, **le filtrage sur `platform_admin`, `verifier`, `support`, `moderator` est fait par les services**, D7 ; décision du 07/12/2026, aucun mapper Java). **Ces attributs sont en lecture seule pour l'utilisateur** (profil utilisateur déclaratif de Keycloak : modification réservée aux administrateurs) ; un test d'intégration le prouve. Ils sont renseignés ici par les utilisateurs de développement du realm exporté ; Staff (itération 12) et Patient (itération 13) les alimenteront par l'API d'administration. | Sécurité § 2.2 et § 3 ; un attribut modifiable par son titulaire lui permettrait de s'attribuer un établissement. |
| D6 | **MFA** du realm `professionals` : TOTP obligatoire pour `establishment_admin`, `platform_admin` et `verifier` (flux de connexion conditionnel sur le rôle), proposé aux autres (DAT § 4). Pour `establishment_admin`, rôle d'établissement porté par le claim, la condition s'appuie sur un rôle de realm technique `mfa_required` attribué en même temps que le rôle (par le realm exporté ici, par Staff à l'itération 12). | Keycloak conditionne un sous-flux sur un rôle de realm ou de client, pas sur un attribut JSON. |
| D7 | **Services et Gateway** : deux schémas JWT Bearer, un par émetteur (`Authentication:Realms:Patients:Authority`, `Authentication:Realms:Professionals:Authority`, audience commune `healthy-api`), derrière un schéma de sélection qui lit `iss` du jeton (`ForwardDefaultSelector`). Garde d'environnement inchangée : hors `Development`, au moins un émetteur est exigé ; sans émetteur en `Development`, le schéma de développement s'applique. `KeycloakRoleClaimsTransformation` conserve la lecture des rôles et ajoute `patient_id`, `professional_id`, `platform_roles` ; **seuls les rôles de plateforme connus (`platform_admin`, `verifier`, `support`, `moderator`) sont retenus de `platform_roles`**, toute autre valeur est ignorée (D5). Un `ICurrentUser` (Application) expose `sub`, `patient_id`, `professional_id`, les rôles du realm et les rôles de l'établissement actif. | DAT § 4 (« deux schémas JWT Bearer, un par émetteur, même audience »). |
| D8 | **Politiques POL-100 à POL-193** dans `Healthy.Shared.Infrastructure.Authorization` : une constante par politique du catalogue (sécurité § 4), **dont la valeur est l'identifiant** (`Policies.PatientSelf = "POL-120"`), à côté des politiques héritées inchangées. Exigences : `EstablishmentRoleRequirement(params string[] roles)` (rôle détenu dans l'établissement actif, lu dans le claim `establishments` et le contexte d'établissement), `AnyOfRequirement` (POL-150, 151, 152, 161). POL-100 accepte l'anonyme ; POL-101 est déclarée (signature à l'itération 17). Rôles du realm `patients` et `professionals` dans `Roles`. | Sécurité § 5 ; valeur = identifiant : la comparaison avec `x-policy` devient une égalité. |
| D9 | **`IAccessGuard`** (`Healthy.Shared.Application`) et son implémentation (`Healthy.Shared.Infrastructure`) : `IsSelf(patientId)`, `IsSelfProfessional(professionalId)`, `IsSelfOrGuardian(patientId)`, `IsActiveEstablishment(establishmentId)`, chacune renvoyant un `Result` (échec = `404` par le handler, sécurité § 1, point 4). Les délégations viennent d'un port `IGuardianshipReader` dont l'implémentation par défaut **ne connaît aucune délégation** jusqu'à l'itération 13 (service Patient). `care-relationship` et `own-agenda` arrivent avec Appointment (itérations 15 et 16). | Guide A.4 et A.7 ; un port évite que Shared dépende du service Patient. |
| D10 | **Contrôle `x-policy`** : `OpenApiContractCoverage` (Shared.Testing) vérifie, pour chaque route exposée présente au contrat, que la politique de l'action est égale à son `x-policy` (POL-100 : `[AllowAnonymous]` et politique `POL-100`) ; les routes de `legacy-endpoints.txt` sont exclues ; une route **présente au contrat mais encore servie par l'implémentation héritée** (ex. `GET /api/patients`, politique `RequireReceptionistOrAbove` au lieu de POL-130) est inscrite dans une seconde liste figée par projet, **`Contract/legacy-policies.txt`**, qui l'exempte de l'égalité de politique (pas de la couverture) jusqu'à sa migration et **ne fait que décroître** (décision du 07/12/2026). Prouvé sur une API de test (fixture) : une politique différente fait échouer le test. Les `ContractCoverageTests` des 7 services et de la Gateway l'appliquent dès maintenant (vide tant qu'aucune route du contrat n'est exposée). | Sécurité § 10 ; limite 8 de l'itération 09. |
| D11 | **Web** : `shared/auth` configuré par application (URL, realm, client) ; `patient-web` → `patients` / `healthy-patient-web` (connexion par OTP, état connecté, déconnexion) ; `pro-portal` → `professionals` / `healthy-pro-web`, avec **sélecteur d'établissement** dans la coque, alimenté par le claim `establishments` (choix mémorisé par `ActiveEstablishmentService`, aucun choix si le compte n'a pas d'établissement, choix automatique s'il n'en a qu'un) ; message traduit pour `403 establishment.not_member` ; back-office → `professionals` / `healthy-backoffice`, ses politiques héritées inchangées. US-017 critère 2 (agenda filtré) se vérifie ici sur l'en-tête transmis : l'agenda arrive à l'itération 15. | Guide B.2 (« le sélecteur dans la coque arrive à l'itération 11 »). |
| D12 | **Mobile Patient** : connexion OIDC avec PKCE par `WebAuthenticator`, via une bibliothèque cliente OIDC sous licence libre (**`Duende.IdentityModel.OidcClient`**, Apache-2.0, licence vérifiée au Step 1 de la Task 10), derrière une interface de Core (`IAuthenticationService`) ; jeton de rafraîchissement hors ligne dans `SecureStorage`. **Déverrouillage** (US-002) : si l'appareil a un jeton de rafraîchissement de moins de 90 jours, l'application exige la biométrie ou le code de l'appareil puis rafraîchit le jeton, sans OTP ; un jeton refusé (session révoquée) ou expiré renvoie vers la connexion par OTP. Biométrie par une bibliothèque MIT (**`Plugin.Maui.Biometric`**, licence vérifiée au Step 1 ; repli : `AndroidX.Biometric` et `LocalAuthentication` dans des implémentations de plateforme). Règle de décision (connexion, déverrouillage, OTP) dans Core, testée sans MAUI. | Guide C.2 (`WebAuthenticator` + PKCE, `SecureStorage`, biométrie) ; DAT § 4 (90 jours glissants, révocable). |
| D13 | **Application Pro mobile** (validée le 07/12/2026) : sa connexion est **reportée à l'itération 15** (agenda, premier écran mobile du professionnel) ; le client `healthy-pro-mobile` est créé ici. | US-017 se joue sur le portail web ; une connexion sans écran derrière ne serait pas recettable. Alternative : connexion Pro mobile dès maintenant (+1 j/h environ). |
| D14 | **REV-10-013** : configuration de sécurité réseau Android qui autorise le trafic en clair **uniquement vers `10.0.2.2` et uniquement en Debug** (fichier propre à la configuration Debug, absent de l'APK Release, vérifié en CI) ; `HttpClient` du client Kiota fourni par `IHttpClientFactory` (gestionnaire de corrélation inchangé). Premier appel réel : `GET /health` de la Gateway après connexion. | Correction attendue de REV-10-013. |
| D15 | **CI** : nouveau job `keycloak` (Ubuntu, Java 21, `./mvnw -B verify` : tests JUnit et test d'intégration Testcontainers avec l'image Keycloak épinglée et le fournisseur) ; image Keycloak du dépôt `docker/keycloak/Dockerfile` (construction Maven puis image Keycloak avec le JAR dans `/opt/keycloak/providers` et `kc.sh build`), utilisée par `docker-compose.yml` ; entrée Dependabot `maven` ; le job `e2e` importe les deux realms. Le job `mobile-ios` est déclenché manuellement une première fois (CT-10-012 repris : CT-11-017). Checks obligatoires de `develop` : ajouter `keycloak` (par l'utilisateur). | DAT § 13 (« authenticator Keycloak (Maven) ») ; guide A.13. |
| D16 | **Identité de développement** étendue : `Authentication:Development:PatientId`, `ProfessionalId` et `Establishments` au format JSON du claim (`[{"id":"…","roles":["secretary"]}]`), l'ancien format (UUID séparés par des virgules, sans rôle) restant accepté. | Sécurité § 5 (« rôles, `establishments` et `patient_id` configurables ») ; limite 4 de l'itération 09. |
| D17 | **Découpage de US-001** (validée le 07/12/2026) : critères 1 à 3 ici (compte Keycloak créé par OTP, essais, limite d'envois) ; critère 4 (âge minimal, RG-003), profil, consentement initial (RG-009) et `patient.registered` à l'itération 13 avec `updateMyPatientProfile` et `grantConsent`. Après l'inscription, `patient-web` et l'application Patient affichent « compte créé, profil à compléter » (écran de l'itération 13). | DAT § 4 (« le premier appel `updateMyPatientProfile` crée le patient ») ; le profil est le sujet de l'itération 13. |
| D18 | **Traçabilité** : création de `docs/realisation/recette/matrice-tracabilite.md` (P3) avec US-001, US-002, US-017 → CT → tests automatisés → statut. | Adaptation P3 du planning. |

## Livrables

| Livrable | Chemin cible | Résultat attendu |
| --- | --- | --- |
| Note, recette, matrice | `docs/realisation/implementation-notes/iteration-11.md`, `docs/realisation/recette/iteration-11.md`, `docs/realisation/recette/matrice-tracabilite.md` | Trace, CT-11-001 à 017, D18 |
| Authenticator et simulateur SMS | `Healthy.Keycloak/healthy-keycloak-sms-otp/` (`pom.xml`, `mvnw`, sources, thème `seneya`, tests) | D3, D4 |
| Realms et image | `docker/keycloak/realm-patients.json`, `realm-professionals.json`, `Dockerfile` ; `docker-compose.yml`, `docker-compose.full.yml` | D1, D2, D5, D6 |
| Socle d'autorisation | `Healthy.Shared/src/Healthy.Shared.{Application,Infrastructure}/…` (`ICurrentUser`, `IAccessGuard`, `Policies`, exigences, schémas), `Healthy.Shared.Testing` (contrôle `x-policy`), `Healthy.Gateway/` | D7 à D10, D16 |
| Web | `Healthy.Web/projects/shared/{auth,establishment,i18n}`, `patient-web`, `pro-portal`, `backoffice` | D11 |
| Mobile | `Healthy.Mobile/src/Healthy.Mobile.Core/Authentication/`, `Healthy.Mobile.Patient/` (connexion, déverrouillage, configuration réseau Debug), tests | D12, D14 |
| E2E | `Healthy.E2E/` (realm `professionals`, jeton patient par le simulateur) | D1, D4 |
| CI | `.github/workflows/ci.yml` (job `keycloak`, `e2e`, `mobile`), `dependabot.yml` | D15 |
| Documentation | `README.md`, `CLAUDE.md`, `docs/SECURITE.md`, `docs/FRONTEND_ARCHITECTURE.md`, `docs/CHAINE_CI_CD.md`, `docs/RUNBOOKS.md` (realms, simulateur), `Healthy.Mobile/README.md`, `Healthy.Keycloak/README.md`, écarts du DAT et du guide | Alignée sur le réalisé |

## Tâches principales

### Task 1: Initialiser la trace de réalisation de l'itération 11

**Files:**
- Create: `docs/realisation/implementation-notes/iteration-11.md`, `docs/realisation/recette/matrice-tracabilite.md`
- Modify: `docs/realisation/README.md` (section « Iteration 11 - Identité » : contrats ci-dessus ; statut)

- [x] **Step 1:** créer la branche `iteration/11_identite` depuis `develop` à jour (après la fusion de l'itération 10) ; consigner la référence de base (`git rev-parse HEAD`).
- [x] **Step 2:** créer la note (décisions D1 à D18, validations attendues, prérequis du poste : JDK 21, Docker sous WSL pour le test d'intégration Keycloak et l'E2E, émulateur ou appareil Android avec biométrie ou code configuré).
- [x] **Step 3:** créer la matrice de traçabilité (D18) : une ligne par US de l'itération (US-001 critères 1 à 3, US-002, US-017), colonnes US, critère, CT, tests automatisés, statut ; mention « US-001 critère 4 : itération 13 ».

### Task 2: Rédiger le cahier de recette

**Files:** Create: `docs/realisation/recette/iteration-11.md`

- [x] **Step 1:** cas de test dérivés des critères d'acceptation (pas-à-pas des cas manuels, dont la lecture du code par le simulateur) :

| CT | Objet | Couvre | Type |
| --- | --- | --- | --- |
| CT-11-001 | Un numéro valide jamais inscrit reçoit un code ; saisi dans les 5 minutes, il crée le compte (rôle `patient`) et ouvre la session | US-001 c1, RG-001, RG-002 | Auto (JUnit, intégration Keycloak) + Manuel (`patient-web`, application Patient) |
| CT-11-002 | Trois codes erronés : un nouveau code est exigé ; un code de plus de 5 minutes est refusé | US-001 c2, RG-002 | Auto (JUnit) |
| CT-11-003 | Sixième envoi dans l'heure refusé, avec l'heure de nouvel essai | US-001 c3, RG-002 | Auto (JUnit) + Manuel |
| CT-11-004 | Numéro hors format refusé ; un numéro déjà inscrit se connecte sans créer de second compte ; aucun code dans les journaux | RG-001, guide A.11 | Auto (JUnit, recherche dans les journaux du conteneur) |
| CT-11-005 | Application Patient : appareil connecté depuis moins de 90 jours, déverrouillage par biométrie ou code de l'appareil, sans OTP | US-002 c1 | Auto (règle de décision dans Core) + Manuel (appareil) |
| CT-11-006 | Session révoquée dans la console Keycloak, ou jeton de plus de 90 jours : un nouvel OTP est exigé | US-002 c2 | Auto (Core) + Manuel |
| CT-11-007 | Une requête désignant un établissement dont le professionnel n'est pas membre est refusée (`403 establishment.not_member`), avec un vrai jeton du realm `professionals` | US-017 c1 | Auto (Gateway, E2E) |
| CT-11-008 | `pro-portal` : le sélecteur liste les établissements du claim ; la bascule change l'établissement actif et l'en-tête transmis | US-017 c2 (partiel, D11) | Auto (Vitest) + Manuel |
| CT-11-009 | Les jetons portent `patient_id`, `establishments`, `professional_id`, `platform_roles` et l'audience `healthy-api` ; l'utilisateur ne peut pas modifier ces attributs (console de compte, API de compte) | D2, D5 | Auto (intégration Keycloak) |
| CT-11-010 | Les services et la Gateway acceptent les jetons des deux realms et refusent un autre émetteur ou une autre audience | D7 | Auto (Shared, Gateway) |
| CT-11-011 | Politiques POL-1xx : matrice rôles × établissement actif (accordé, `403`, `401`) | D8, sécurité § 6 et § 10 | Auto (Shared) |
| CT-11-012 | `IAccessGuard` : `self`, `self-or-guardian` (aucune délégation), `active-establishment` | D9 | Auto (Shared) |
| CT-11-013 | Une route dont la politique diffère de son `x-policy` fait échouer la CI | D10 | Auto (essai par mutation consigné) |
| CT-11-014 | Le back-office fonctionne avec le realm `professionals` (connexion, parcours existants) ; les tests E2E existants passent | D1 | Auto (E2E) + Manuel (pile complète) |
| CT-11-015 | TOTP exigé pour `establishment_admin`, `platform_admin`, `verifier`, proposé aux autres | D6 | Auto (intégration Keycloak) + Manuel |
| CT-11-016 | Application Patient en Debug : `GET /health` de la Gateway de développement réussit depuis l'émulateur ; l'APK Release n'autorise aucun trafic en clair | REV-10-013, D14 | Auto (contrôle de l'APK en CI) + Manuel |
| CT-11-017 | Les deux applications compilent pour iOS (repris de CT-10-012) | D15, H8 | Auto (`mobile-ios.yml`, déclenchement manuel) |

### Task 3: Construire l'authenticator OTP SMS et le simulateur (D3, D4)

**Files:**
- Create: `Healthy.Keycloak/healthy-keycloak-sms-otp/` (`pom.xml`, `mvnw`, `mvnw.cmd`, `.mvn/wrapper/`, `src/main/java/ci/healthy/keycloak/sms/…`, `src/main/resources/META-INF/services/…`, `src/main/resources/theme/seneya/login/…`, `src/test/java/…`), `Healthy.Keycloak/README.md`
- Modify: `.gitattributes` (`mvnw` en LF), `.github/dependabot.yml` (entrée `maven`)

- [x] **Step 1:** squelette Maven (Java 21, dépendances `provided` de Keycloak à la version de l'image, JUnit 5, Testcontainers et `testcontainers-keycloak` en test, licences libres consignées) ; `./mvnw -v` fonctionne sans Maven installé.
- [x] **Step 2:** tests rouges d'abord (JUnit, sans conteneur) : validation et normalisation du numéro (RG-001) ; génération (6 chiffres) ; expiration à 5 minutes ; 3 essais ; 5 envois par heure puis refus avec heure de nouvel essai (RG-002) ; aucune écriture du code dans un journal.
- [x] **Step 3:** implémenter : `SmsOtpAuthenticator` et sa fabrique, `SmsSender` (SPI) et `SimulatorSmsSender`, ressource de realm du simulateur (inactive sans le simulateur), compteurs dans `SingleUseObjectProvider`, création de l'utilisateur après vérification, thème `seneya` (formulaires et messages `fr`, `en`).
- [x] **Step 4:** test d'intégration (Testcontainers, image Keycloak épinglée, fournisseur chargé, realm `patients` importé) : inscription complète par le flux `browser` en lisant le code par le simulateur (CT-11-001), essais (CT-11-002), limite d'envois (CT-11-003), journaux du conteneur sans code (CT-11-004).
- [x] **Step 5: Vérifier**
```
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify
```
Expected: tests unitaires et d'intégration verts (Docker sous WSL pour l'intégration, consigné dans la note).

### Task 4: Configurer les realms, l'image Keycloak et migrer les consommateurs du realm `healthy` (D1, D2, D5, D6, D15)

**Files:**
- Create: `docker/keycloak/realm-patients.json`, `docker/keycloak/realm-professionals.json`, `docker/keycloak/Dockerfile`
- Delete: `docker/keycloak/realm-healthy.json` (si D1 est validée)
- Modify: `docker-compose.yml` (service `keycloak` construit depuis `docker/keycloak/Dockerfile`, import des deux realms, simulateur actif, healthcheck sur `/realms/professionals`), `docker-compose.full.yml` (émetteurs des deux realms), `Healthy.E2E/` (realm `professionals`), `Healthy.Web/projects/backoffice/src/environments/*` (client `healthy-backoffice`), `.github/workflows/ci.yml` (job `keycloak`, job `e2e`)

- [x] **Step 1:** realms exportés : clients et durées (D2), rôles (sécurité § 2, rôles hérités selon D1, `mfa_required`), mappers (audience, `patient_id`, `establishments` en JSON, `professional_id`, `platform_roles`), profil utilisateur avec attributs en lecture seule pour l'utilisateur (D5), flux `browser` du realm `patients` avec l'authenticator (D3), flux conditionnel TOTP (D6). Utilisateurs de développement : un patient de démonstration (numéro fictif, `patient_id`) et des professionnels couvrant la matrice (membre de deux établissements avec des rôles différents, `establishment_admin`, `platform_admin`, `verifier`, `support`, utilisateurs E2E et de recette repris), mots de passe de développement documentés comme tels.
- [x] **Step 2:** image Keycloak (construction Maven puis `kc.sh build` avec le fournisseur) ; compose et healthcheck ; l'E2E obtient ses jetons auprès de `professionals` ; ajouter au test d'intégration de la Task 3 la vérification des claims et de l'audience (CT-11-009) et du TOTP (CT-11-015).
- [x] **Step 3:** CI : job `keycloak` (`./mvnw -B verify`), job `e2e` sur les deux realms.
- [x] **Step 4: Vérifier** (sous WSL)
```
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx
```
Expected: vert ; 23 tests E2E (ou plus) verts avec le realm `professionals` ; aucun conteneur de l'utilisateur touché (projet compose distinct ou copie sous WSL, voir la note de l'itération 10).

### Task 5: Valider les jetons des deux realms et étendre l'identité de développement (D7, D16)

**Files:**
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authentication/` (schémas, sélection par `iss`, garde d'environnement, identité de développement), `Authorization/KeycloakRoleClaimsTransformation.cs`, `Healthy.Gateway/`, `appsettings*.json` des 7 services et de la Gateway, `docker-compose.full.yml`
- Create: `ICurrentUser` (Application) et son implémentation
- Test: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Authentication/`, `Healthy.Gateway/tests/`

- [x] **Step 1:** tests rouges d'abord : jeton signé par chaque émetteur accepté (clés de test locales) ; émetteur inconnu ou autre audience refusés ; hors `Development` sans émetteur : exception ; claims `patient_id`, `professional_id`, `platform_roles` exposés par `ICurrentUser`, un rôle de realm hors des quatre rôles de plateforme présent dans `platform_roles` n'étant pas retenu (D5) ; identité de développement avec `PatientId`, `ProfessionalId` et `Establishments` au format JSON et à l'ancien format (CT-11-010).
- [x] **Step 2:** implémenter ; tests existants d'authentification adaptés sans affaiblissement (justification écrite pour chaque adaptation).
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"
dotnet build healthy.slnx
```
Expected: vert.

### Task 6: Livrer les politiques POL-1xx et `IAccessGuard` (D8, D9)

**Files:**
- Modify: `Healthy.Shared/src/Healthy.Shared.Infrastructure/Authorization/Policies.cs`, `Roles.cs`, `AuthenticationServiceExtensions.cs` (enregistrement)
- Create: `EstablishmentRoleRequirement`, `AnyOfRequirement` et leurs gestionnaires ; `IAccessGuard`, `IGuardianshipReader` (Application) ; `AccessGuard`, `NoGuardianshipReader` (Infrastructure)
- Modify: `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/` (règle : `IAccessGuard` n'est utilisé que par des gestionnaires de la couche Application, si la règle est exprimable ; sinon consigné)
- Test: `Healthy.Shared/tests/Healthy.Shared.Infrastructure.Tests/Authorization/`, `Healthy.Shared.Application.Tests`

- [x] **Step 1:** tests rouges d'abord : pour chaque politique POL-100 à POL-193, matrice rôles × établissement actif (rôle détenu dans l'établissement actif : accordé ; détenu dans un autre établissement seulement : refusé ; sans établissement actif : refusé ; anonyme : `401` sauf POL-100) (CT-11-011) ; `IAccessGuard` : chaque condition, cas accordé et refusé (CT-11-012) ; un test vérifie que chaque `POL-1xx` de `openapi.yaml` a une constante dans `Policies`.
- [x] **Step 2:** implémenter ; enregistrer les politiques avec les politiques héritées (inchangées).
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "FullyQualifiedName~ArchitectureTests"
```
Expected: vert.

### Task 7: Vérifier l'égalité entre la politique d'une route et son `x-policy` (D10)

**Files:**
- Modify: `Healthy.Shared/tests/Healthy.Shared.Testing/Contract/` (`OpenApiContractCoverage`), les `ContractCoverageTests` des 7 services et `Healthy.Gateway.Tests`
- Test: fixture d'API de test dans `Healthy.Shared/tests/…`

- [x] **Step 1:** test rouge sur la fixture : une route au contrat avec `x-policy: POL-120` et une action `[Authorize(Policy = Policies.PatientSelf)]` passe ; la même avec une autre politique ou sans politique échoue en nommant la route ; POL-100 exige `[AllowAnonymous]`.
- [x] **Step 2:** implémenter ; brancher dans les `ContractCoverageTests` existants.
- [x] **Step 3: Vérifier**
```
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ContractCoverage"   # par solution (7 services, Gateway, Shared) : healthy.slnx ne contient que les API
```
Expected: vert ; mutation (CT-11-013) : politique de la fixture changée → rouge ; mutation retirée et consignée.

### Task 8: Connecter les applications web et ajouter le sélecteur d'établissement (D11)

**Files:**
- Modify: `Healthy.Web/projects/shared/auth/`, `shared/establishment/` (sélecteur), `shared/i18n/assets/{fr,en}.json` (`auth.*`, `errors.establishment.not_member`), `patient-web/src/app/` (connexion, état connecté, page « profil à compléter »), `pro-portal/src/app/` (connexion, coque avec sélecteur), `backoffice/src/environments/*`, `env.js` des trois applications
- Modify: `Healthy.Mobile/src/Healthy.Mobile.Core/Resources/` (clés `errors.*` ajoutées au web, pour `ErrorCatalogSyncTests`)
- Test: specs Vitest des projets concernés

- [x] **Step 1:** tests rouges d'abord : `AuthService` initialisé avec la configuration de chaque application ; sélecteur : liste issue du claim, choix automatique avec un seul établissement, aucun avec zéro, bascule qui change l'en-tête (CT-11-008) ; message traduit de `establishment.not_member` ; garde de route de `patient-web` et `pro-portal`.
- [x] **Step 2:** implémenter ; réajuster les seuils de couverture de `patient-web` et `pro-portal` au plancher des nouvelles mesures (cliquet, jamais à la baisse).
- [x] **Step 3: Vérifier**
```
cd Healthy.Web && npx ng test <projet> --watch=false --coverage   # shared, backoffice, patient-web, pro-portal
cd Healthy.Web && npx ng lint && npx ng build backoffice && npx ng build patient-web && npx ng build pro-portal
cd Healthy.Web && npx ng build <projet> --configuration development   # les trois
bash .github/scripts/check-hardcoded-colors.sh Healthy.Web/projects && bash .github/scripts/check-web-favicon.sh Healthy.Web
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
```
Expected: vert.

### Task 9: Jouer la pile complète avec les nouveaux realms (D1, D7, D11)

**Files:** Modify: `Healthy.E2E/` (cas `establishment.not_member` avec un vrai jeton `professionals` : CT-11-007 ; jeton patient obtenu par le flux OTP et le simulateur, accepté par la Gateway)

- [x] **Step 1:** ajouter les deux cas E2E ; vérifier que les tests E2E existants passent sans affaiblissement.
- [x] **Step 2: Vérifier** (sous WSL, une passe pour le point d'arrêt)
```
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx
```
Expected: vert ; connexion au back-office, à `patient-web` (code lu par le simulateur) et à `pro-portal` constatée dans le navigateur et consignée.

### Task 10: Connecter l'application Patient mobile et corriger REV-10-013 (D12, D14)

**Files:**
- Create: `Healthy.Mobile/src/Healthy.Mobile.Core/Authentication/` (`IAuthenticationService`, règle de décision connexion / déverrouillage / OTP, stockage des jetons derrière une interface), ViewModels de connexion
- Modify: `Healthy.Mobile.Patient/` (`WebAuthenticator`, schéma de redirection Android et iOS, biométrie, configuration réseau Debug), `Healthy.Mobile.Core` (`IHttpClientFactory`), `Directory.Packages.props`, `.github/workflows/ci.yml` (contrôle : l'APK Release ne contient pas de trafic en clair autorisé)
- Test: `Healthy.Mobile/tests/Healthy.Mobile.Core.Tests/Authentication/`, `Healthy.Mobile.ArchitectureTests`

- [x] **Step 1:** vérifier les licences de `Duende.IdentityModel.OidcClient` et `Plugin.Maui.Biometric` (D12) ; à défaut, appliquer le repli et le consigner.
- [x] **Step 2:** tests rouges d'abord (Core, sans MAUI) : règle de décision (jeton de moins de 90 jours → déverrouillage ; refus du rafraîchissement ou plus de 90 jours → OTP ; aucun jeton → connexion) (CT-11-005, 006) ; stockage des jetons ; `HttpClient` fourni par la fabrique.
- [x] **Step 3:** implémenter ; écran de connexion, de déverrouillage et « compte créé, profil à compléter » (D17) ; `GET /health` de la Gateway après connexion (CT-11-016).
- [x] **Step 4: Vérifier**
```
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests
dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release
dotnet format Healthy.Mobile/Healthy.Mobile.slnx --verify-no-changes
pwsh Healthy.Mobile/scripts/measure-android.ps1   # si un appareil est branché : taille et démarrage après l'ajout de l'authentification
```
Expected: vert ; APK sous 40 Mo ; connexion par OTP (code lu par le simulateur) et déverrouillage biométrique constatés sur l'émulateur.

### Task 11: Documenter, déclencher iOS et préparer la campagne

**Files:**
- Modify: `README.md`, `CLAUDE.md` (realms, commandes Maven, simulateur), `docs/SECURITE.md` (politiques POL-1xx réalisées, rôles hérités dans `professionals`), `docs/FRONTEND_ARCHITECTURE.md`, `docs/CHAINE_CI_CD.md` (job `keycloak`), `docs/RUNBOOKS.md` (lire un code du simulateur, révoquer une session), `Healthy.Mobile/README.md`, `Healthy.Keycloak/README.md`, écarts au DAT et au guide
- Modify: note, cahier de recette, matrice de traçabilité

- [x] **Step 1:** documentation alignée sur le réalisé.
- [x] **Step 2:** préparer le premier déclenchement manuel de `mobile-ios.yml` (CT-11-017) par l'utilisateur après la poussée de la branche ; consigner le résultat.
- [x] **Step 3:** campagne de recette : pas-à-pas des cas manuels prêts ; état constaté, limites restantes, décision de sortie proposée.
- [ ] **Step 4: Vérifier** : CI de la PR verte (`backend`, `integration`, `web`, `design-system`, `mobile`, `keycloak`, `quality`, `audit`, `e2e`, `semgrep`, `gitleaks`).

## Dépendances

- Itération 10 close (07/12/2026) ; PR fusionnée dans `develop` avant la création de la branche.
- **Poste** : JDK 21 (installé) ; Docker sous WSL (test d'intégration Keycloak, E2E) ; émulateur ou appareil Android avec un verrouillage d'écran configuré (biométrie ou code) pour CT-11-005 et 006.
- **Utilisateur** : déclenchement manuel de `mobile-ios.yml` (CT-11-017) ; ajout du check `keycloak` aux checks obligatoires de `develop` après la fusion ; recette.
- **Externe** : aucun agrégateur SMS n'est nécessaire (simulateur, D4).

## Critères d'acceptation

1. Un patient s'inscrit et se reconnecte par OTP SMS selon RG-001 et RG-002 (US-001 critères 1 à 3), sur `patient-web` et sur l'application Patient, le code étant lu par le simulateur ; aucun code n'apparaît dans un journal.
2. L'application Patient se déverrouille par biométrie ou code de l'appareil sans OTP pendant 90 jours, et exige un OTP après révocation ou expiration (US-002).
3. Un professionnel se connecte au portail pro, choisit son établissement actif ; un établissement dont il n'est pas membre est refusé (`403`) (US-017).
4. Les deux realms émettent les claims et l'audience du DAT ; les attributs portant les claims ne sont pas modifiables par l'utilisateur ; le TOTP est exigé pour les rôles à privilèges.
5. Les services et la Gateway acceptent les jetons des deux realms et refusent les autres ; les politiques POL-100 à POL-193 et `IAccessGuard` sont livrés et testés ; une route dont la politique diffère de son `x-policy` fait échouer la CI.
6. Le back-office et les tests E2E existants fonctionnent avec le realm `professionals`.
7. REV-10-013 corrigé (trafic en clair limité au Debug) ; compilation iOS constatée (ou échec consigné comme limite avec une correction planifiée).
8. Aucun test existant supprimé ou affaibli sans justification écrite ; couverture au-dessus du cliquet ; CI verte.

## Tests et validations

```
cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify
dotnet build healthy.slnx
dotnet test Healthy.Shared/Healthy.Shared.slnx --filter "Category!=Integration"
dotnet test Healthy.Gateway/Healthy.Gateway.slnx --filter "Category!=Integration"
dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ContractCoverage|FullyQualifiedName~ArchitectureTests"   # par solution : healthy.slnx ne contient que les API
dotnet format Healthy.Shared/Healthy.Shared.slnx --verify-no-changes   # et chaque solution touchée
cd Healthy.Web && npm ci && npx ng lint && npx ng test <projet> --watch=false --coverage && npx ng build <projet>
dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests && dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests
dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build && dotnet test Healthy.E2E/Healthy.E2E.slnx   # sous WSL
```

Validation documentaire : `CLAUDE.md`, `README.md`, `SECURITE.md`, `FRONTEND_ARCHITECTURE.md`, `CHAINE_CI_CD.md`, `RUNBOOKS.md`, README mobile et Keycloak à jour ; note, cahier et matrice complets.

## Risques

| Risque | Impact | Mitigation |
| --- | --- | --- |
| API internes de Keycloak instables d'une version à l'autre (SPI) | Élevé | Fournisseur compilé contre la version exacte de l'image ; test d'intégration en CI avec cette image ; montée de version testée par le job `keycloak` (DAT § 16) |
| Profil utilisateur déclaratif de Keycloak qui laisse un attribut sensible modifiable | Élevé | D5 : attributs en lecture seule pour l'utilisateur, prouvé par un test d'intégration (CT-11-009) |
| Migration du realm `healthy` qui casse le back-office ou l'E2E | Moyen | D1 ; E2E existants en filet (CT-11-014) ; repli : garder `healthy` (alternative de D1) |
| Limite d'envois contournée par plusieurs nœuds Keycloak | Moyen | Compteurs dans le stockage à usage unique partagé (D3) |
| Bibliothèques mobiles (OIDC, biométrie) incompatibles avec .NET 10 MAUI ou sous licence contraignante | Moyen | Vérification en premier step (Task 10), repli désigné (D12) |
| Charge supérieure à l'estimation (7 j/h) : quatre surfaces touchées (Keycloak, back-end, web, mobile) | Moyen | Points d'arrêt par surface ; D13 et D17 réduisent le périmètre ; report d'un lot consigné plutôt que livré incomplet |
| Taille de l'APK augmentée par les bibliothèques d'authentification | Faible | Mesure après la Task 10 (`measure-android.ps1`), budget de 40 Mo |

## Décision de sortie

L'itération est close quand les critères 1 à 8 sont remplis, la recette jouée et la PR fusionnée avec la CI verte. Les itérations 12 (professionnels et établissements) et 13 (comptes patients) peuvent alors démarrer : elles s'appuieront sur les politiques POL-1xx, `IAccessGuard`, `ICurrentUser`, le contrôle `x-policy`, et alimenteront les attributs `establishments`, `professional_id` (Staff) et `patient_id` (Patient) par l'API d'administration de Keycloak.

## Exécution proposée

| Point d'arrêt | Tâches | Contenu |
| --- | --- | --- |
| 1 | 1 à 4 | Trace, recette, authenticator et simulateur, realms, image Keycloak, migration du realm `healthy` |
| 2 | 5 à 7 | Deux émetteurs, identité de développement, politiques, `IAccessGuard`, contrôle `x-policy` |
| 3 | 8 et 9 | Applications web et sélecteur d'établissement, pile complète |
| 4 | 10 et 11 | Application Patient mobile, REV-10-013, iOS, documentation et recette |

Chaque point d'arrêt : implémenteur neuf (Sonnet), avec un point d'avancement par `SendMessage` environ toutes les 5 minutes ; validations unitaires des solutions touchées, intégration et pile complète sous WSL en une passe ; relecteur en contexte vierge (Opus) **une seule fois en fin d'itération** ; message de commit proposé à chaque point d'arrêt (Conventional Commits en anglais, corps `Iteration 11 (tasks x to y)`), commit par l'utilisateur après relecture.

## Historique du plan

| Date | Modification |
| --- | --- |
| 07/12/2026 | Plan rédigé (D1 à D18) ; points ouverts 1 à 4 (D1, D17, D13, D4) soumis à l'utilisateur |
| 07/12/2026 | Points ouverts 1 à 4 validés par l'utilisateur selon les recommandations (D1 : suppression du realm `healthy` ; D17 : US-001 critères 1 à 3 ; D13 : Pro mobile à l'itération 15 ; D4 : simulateur seul) ; **plan validé** |
| 07/12/2026 | Point d'arrêt 1 : `platform_roles` porté par le mapper standard et filtré par les services (D5, D7, Task 5) au lieu d'un mapper Java ; client `healthy-e2e` dédié au flux par mot de passe des E2E, `healthy-backoffice` en code d'autorisation seulement (D2) |
| 07/12/2026 | Point d'arrêt 2 : routes héritées présentes au contrat avec une politique héritée inscrites dans `Contract/legacy-policies.txt`, liste figée décroissante (D10) |
| 07/12/2026 | Point d'arrêt 4 : variables de pile `HEALTHY_KC_HOSTNAME` et `HEALTHY_KC_HOSTNAME_ADMIN` (défauts inchangés) pour que l'émulateur ouvre l'émetteur de Keycloak (D14) ; `Microsoft.Extensions.Http` ajouté à Core (`IHttpClientFactory`) |
