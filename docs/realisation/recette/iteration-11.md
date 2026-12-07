# Cahier de recette - Iteration 11 : Identité

Périmètre : realms Keycloak `patients` et `professionals`, authenticator OTP SMS et simulateur, claims et audience, validation des jetons par les services et la Gateway, politiques POL-1xx et `IAccessGuard`, connexion des applications web (`patient-web`, `pro-portal`, back-office) et de l'application Patient mobile, sélecteur d'établissement. Plan : [planning/iteration-11-identite.md](../../../planning/iteration-11-identite.md) ; note : [implementation-notes/iteration-11.md](../implementation-notes/iteration-11.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **cahier complet ; volets manuels à jouer par l'utilisateur** (point d'arrêt 4 : volets automatiques constatés ; l'agent n'avait ni appareil Android ni navigateur ; voir « Synthèse de la campagne »). Historique : en cours de rédaction au point d'arrêt 1 (point d'arrêt 1 : volets automatiques de CT-11-001 à 004, 009, 014 et 015 constatés ; les autres cas sont rédigés et seront joués aux points d'arrêt suivants). Point d'arrêt 3 : volets automatiques de CT-11-007 (E2E), CT-11-008 (Vitest) et CT-11-014 (E2E, 26 tests) constatés ; **volets navigateur à jouer par l'utilisateur** (voir « CT-11-008 et CT-11-014 : connexion web »).

## Principe

- Les cas **manuels** (volets navigateur et appareil de CT-11-001, 003, 005, 006, 008, 014, 015, 016) sont joués par l'utilisateur ; les autres sont **automatisés** : leur résultat est constaté par la CI de la PR (jobs `keycloak`, `backend`, `web`, `mobile`, `e2e`, `mobile-ios`).
- Chaque cas cite l'exigence (critère du plan, décision `D<n>`, US, règle de gestion) et la tâche qui le livre.
- Statuts : À jouer, OK, KO, Non joué (avec justification).
- Les **essais par mutation** (CT-11-013) consistent à introduire volontairement l'écart que le contrôle doit détecter, constater l'échec, puis retirer la mutation ; la commande, la sortie résumée et le retrait sont consignés dans la note de réalisation.
- **Aucun code OTP n'est écrit dans un journal**, simulateur compris : le code est lu par la ressource du simulateur (voir plus bas).

## Prérequis de l'environnement de recette

Voir [environnement-recette-locale.md](environnement-recette-locale.md) ; points propres à cette itération.

1. **JDK 21** et wrapper Maven versionné (`Healthy.Keycloak/healthy-keycloak-sms-otp/mvnw`) : aucune installation de Maven. Tests unitaires : `cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B test`.
2. **Docker, donc sous WSL** (pas de Docker sous Windows sur ce poste), depuis une copie du dépôt hors de `/mnt/c` sans sorties de build :

   ```bash
   rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude /Healthy.Web/dist --exclude .angular --exclude coverage --exclude target /mnt/c/Cheick/healthy/ ~/hs-it11/
   cd ~/hs-it11/Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify      # test d'intégration (Testcontainers)
   cd ~/hs-it11 && docker compose -p hy-it11 -f docker-compose.yml -f docker-compose.full.yml up -d --build
   ```

   Le projet compose `hy-it11` évite de toucher aux conteneurs existants ; arrêt : `docker compose -p hy-it11 -f docker-compose.yml -f docker-compose.full.yml down -v`. Si un port est déjà pris (Redis `6379`), publier Redis ailleurs : `REDIS_PORT=6390`.
3. **Lire le code du simulateur** (cas manuels d'inscription) : après avoir saisi le numéro, `curl "http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000000"` renvoie les derniers messages du numéro (le plus récent en dernier) ; le code à 6 chiffres est dans le texte. La ressource n'existe que si le simulateur est explicitement activé (`KC_SPI_SMS_SENDER_PROVIDER=simulator` et `KC_SPI_SMS_SENDER_SIMULATOR_ENABLED=true`, valeurs de `docker-compose.yml`).
4. **Utilisateurs de développement** (mots de passe de développement, jamais ceux d'un environnement réel) : voir `docker/keycloak/realm-professionals.json` et `realm-patients.json`.
5. **Mobile** (CT-11-005, 006, 016) : émulateur Android avec un verrouillage d'écran (biométrie ou code), de l'itération 10.

## Cas de test

| CT | Cas | Exigence | Tâche | Type | Test automatisé ou procédure | Statut |
| --- | --- | --- | --- | --- | --- | --- |
| CT-11-001 | Un numéro valide jamais inscrit reçoit un code ; saisi dans les 5 minutes, il crée le compte (rôle `patient`) et ouvre la session | US-001 c1, RG-001, RG-002 | 3 | Auto (JUnit, intégration Keycloak) + Manuel (`patient-web`, application Patient) | `SmsOtpFlowIT` (inscription complète par le flux `browser`) ; pas-à-pas ci-dessous | Volet automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` : 31 unitaires et 15 d'intégration verts ; après la revue : 32 unitaires et 18 d'intégration verts (07/12/2026)) ; volet manuel à jouer |
| CT-11-002 | Trois codes erronés : un nouveau code est exigé ; un code de plus de 5 minutes est refusé | US-001 c2, RG-002 | 3 | Auto (JUnit) | `OtpServiceTest`, `SmsOtpFlowIT` | Automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` verts) |
| CT-11-003 | Sixième envoi dans l'heure refusé, avec l'heure de nouvel essai | US-001 c3, RG-002 | 3 | Auto (JUnit) + Manuel | `OtpServiceTest`, `SmsOtpFlowIT` ; pas-à-pas ci-dessous | Volet automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` : 31 unitaires et 15 d'intégration verts ; après la revue : 32 unitaires et 18 d'intégration verts (07/12/2026)) ; volet manuel à jouer |
| CT-11-004 | Numéro hors format refusé ; un numéro déjà inscrit se connecte sans créer de second compte ; aucun code dans les journaux | RG-001, guide A.11 | 3 | Auto (JUnit, recherche dans les journaux du conteneur) | `PhoneNumberTest`, `OtpServiceTest`, `NoOtpInLogsTest`, `SmsOtpFlowIT` | Automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` verts) |
| CT-11-005 | Application Patient : appareil connecté depuis moins de 90 jours, déverrouillage par biométrie ou code de l'appareil, sans OTP | US-002 c1 | 10 | Auto (règle de décision dans Core) + Manuel (appareil) | `SessionPolicyTests`, `SessionServiceTests`, `AccountViewModelTests` (`Healthy.Mobile.Core.Tests/Authentication`) ; pas-à-pas « Application Patient (Android) » ci-dessous | Volet automatique constaté le 07/12/2026 (Core : 95 tests verts) ; **volet appareil à jouer** |
| CT-11-006 | Session révoquée dans la console Keycloak, ou jeton de plus de 90 jours : un nouvel OTP est exigé | US-002 c2 | 10 | Auto (Core) + Manuel | Idem (refus du rafraîchissement ; 89 jours puis 90 jours) ; révocation selon `docs/RUNBOOKS.md` | Volet automatique constaté le 07/12/2026 ; **volet appareil à jouer** |
| CT-11-007 | Une requête désignant un établissement dont le professionnel n'est pas membre est refusée (`403 establishment.not_member`), avec un vrai jeton du realm `professionals` | US-017 c1 | 9 | Auto (Gateway, E2E) | `IdentityE2ETests` (jeton réel `pro-multi`, établissement hors du claim) | Automatique constaté le 07/12/2026 (WSL, 26 tests E2E verts) |
| CT-11-008 | `pro-portal` : le sélecteur liste les établissements du claim ; la bascule change l'établissement actif et l'en-tête transmis | US-017 c2 (partiel, D11) | 8 | Auto (Vitest) + Manuel | Specs de `shared/establishment` (`establishment-selector.component.spec.ts`) et `pro-portal` | Volet automatique constaté le 07/12/2026 (Vitest) ; volet manuel (pas-à-pas C) à jouer |
| CT-11-009 | Les jetons portent `patient_id`, `establishments`, `professional_id`, `platform_roles` et l'audience `healthy-api` ; l'utilisateur ne peut pas modifier ces attributs (console de compte, API de compte) | D2, D5 | 4 | Auto (intégration Keycloak) | `RealmClaimsIT` | Automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` verts) |
| CT-11-010 | Les services et la Gateway acceptent les jetons des deux realms et refusent un autre émetteur ou une autre audience | D7 | 5 | Auto (Shared, Gateway) | `MultiRealmAuthenticationTests`, `PublicIssuerAuthenticationTests`, `GatewayTwoRealmsTests` (note, Tasks 5 et 7) | Automatique constaté au point d'arrêt 2 (note) ; CI de la PR à constater |
| CT-11-011 | Politiques POL-1xx : matrice rôles × établissement actif (accordé, `403`, `401`) | D8, sécurité § 6 et § 10 | 6 | Auto (Shared) | Matrice des 25 politiques, `PolicyCatalogueTests` (note, Task 6) | Automatique constaté au point d'arrêt 2 (note) ; CI de la PR à constater |
| CT-11-012 | `IAccessGuard` : `self`, `self-or-guardian` (aucune délégation), `active-establishment` | D9 | 6 | Auto (Shared) | `AccessGuardTests` (note, Task 6) | Automatique constaté au point d'arrêt 2 (note) ; CI de la PR à constater |
| CT-11-013 | Une route dont la politique diffère de son `x-policy` fait échouer la CI | D10 | 7 | Auto (essai par mutation consigné) | `PolicyCoverageTests` (fixture), `ContractCoverageTests` des 7 services et de la Gateway ; routes héritées tolérées : `Contract/legacy-policies.txt` (liste décroissante) | Automatique constaté au point d'arrêt 2 ; mutation jouée le 07/12/2026 (3 rouges puis mutation retirée, 20 verts, note « Mutation de CT-11-013 ») ; CI de la PR à constater |
| CT-11-014 | Le back-office fonctionne avec le realm `professionals` (connexion, parcours existants) ; les tests E2E existants passent | D1 | 4 et 9 | Auto (E2E) + Manuel (pile complète) | `dotnet test Healthy.E2E/Healthy.E2E.slnx` ; connexion de `e2e-admin` au back-office (`http://localhost:4300`) | Volet E2E constaté le 07/12/2026 (point d'arrêt 3 : 26 tests verts sous WSL, realm `professionals`) ; volet manuel (navigateur, pas-à-pas A) à jouer |
| CT-11-015 | TOTP exigé pour `establishment_admin`, `platform_admin`, `verifier`, proposé aux autres | D6 | 4 | Auto (intégration Keycloak) + Manuel | `RealmClaimsIT` (flux de connexion) ; pas-à-pas ci-dessous | Volet automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` : 31 unitaires et 15 d'intégration verts ; après la revue : 32 unitaires et 18 d'intégration verts (07/12/2026)) ; volet manuel à jouer |
| CT-11-016 | Application Patient en Debug : `GET /health` de la Gateway de développement réussit depuis l'émulateur ; l'APK Release n'autorise aucun trafic en clair | REV-10-013, D14 | 10 | Auto (contrôle de l'APK en CI) + Manuel | Étape « Release APKs forbid cleartext traffic » du job `mobile` ; tests d'architecture (`MobileArchitectureTests`) ; pas-à-pas « Application Patient (Android) » ci-dessous | Volet automatique constaté le 07/12/2026 en local (`aapt2` : APK Release des deux applications sans configuration réseau, APK Debug avec) ; étape CI à constater sur la PR ; **volet émulateur à jouer** |
| CT-11-017 | Les deux applications compilent pour iOS (repris de CT-10-012) | D15, H8 | 11 | Auto (`mobile-ios.yml`, déclenchement manuel) | Déclenchement par l'utilisateur après la poussée de la branche (voir « CT-11-017 : compilation iOS ») | À jouer par l'utilisateur (non joué : pas de macOS, pas de poussée) |

## Pas-à-pas des cas manuels

### CT-11-001 et CT-11-003 : inscription et limite d'envois (`patient-web`, application Patient)

Prérequis : pile démarrée (prérequis 2), un numéro fictif jamais utilisé, par exemple `+2250700000001`. Les volets `patient-web` et application Patient s'ajoutent aux Tasks 8 et 10 ; au point d'arrêt 1, le flux se joue sur la page de connexion du realm `patients` (`http://localhost:8080/realms/patients/account`).

1. Ouvrir l'URL ci-dessus et se connecter : le formulaire demande le numéro de téléphone.
2. Saisir un numéro hors format (`0700000001`, `+22507000`) : message d'erreur de format, aucun code envoyé (RG-001).
3. Saisir `+2250700000001` : le formulaire du code s'affiche.
4. Lire le code (prérequis 3), le saisir dans les 5 minutes : le compte est créé (nom d'utilisateur `+2250700000001`, rôle `patient`) et la session s'ouvre.
5. Se déconnecter puis recommencer avec le même numéro : connexion sans second compte (console d'administration, realm `patients`, un seul utilisateur pour ce numéro).
6. Limite d'envois : demander cinq codes (« renvoyer le code ») puis un sixième : refus, message indiquant l'heure de nouvel essai.

### CT-11-008 et CT-11-014 : connexion web (back-office, `patient-web`, `pro-portal`)

Constat **à faire par l'utilisateur** dans un navigateur (point d'arrêt 3 : non joué par l'agent, qui n'a pas de navigateur). Les trois applications sont lancées en mode développement : leur configuration `environment.development.ts` active Keycloak (`http://localhost:8080`) et vise la Gateway `http://localhost:5160`.

Prérequis communs :

1. Pile complète démarrée (prérequis 2 ci-dessus ; sous WSL, ports publiés sur `localhost` côté Windows) : Keycloak `http://localhost:8080`, Gateway `http://localhost:5160/health` (réponse 200).
2. Dépendances web installées une fois : `cd Healthy.Web; npm ci`.
3. Un terminal par application, depuis `Healthy.Web` (la commande copie d'abord la charte graphique puis lance `ng serve`).

**A. Back-office (D1, CT-11-014)**

1. Lancer `npm start` (équivalent : `npm run copy:design-system && ng serve backoffice`) ; ouvrir `http://localhost:4200`.
2. L'application redirige vers Keycloak (realm `professionals`, client `healthy-backoffice`). Se connecter avec `e2e-admin` / `e2e-dev-password` (rôle `admin`).
3. Attendu : retour sur le back-office, nom `e2e-admin` et bouton de déconnexion dans la coque, listes (patients, personnel, factures) chargées sans erreur 401. Se déconnecter : retour à la page de connexion Keycloak.
4. Variante : l'image Docker du back-office est servie sur `http://localhost:4300` (même client, URI de redirection `http://localhost:4300/*`).

**B. `patient-web` (inscription et connexion par code SMS, CT-11-001 et CT-11-003, D17)**

1. Lancer `npm run start:patient-web` ; ouvrir `http://localhost:4201`.
2. L'application redirige vers la connexion du realm `patients` (client `healthy-patient-web`) : le formulaire demande le numéro de téléphone.
3. Saisir un numéro fictif jamais utilisé, par exemple `+2250700000301` (ou le patient de démonstration `+2250700000000`).
4. Lire le code envoyé par le simulateur : `curl "http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000301"` (le code à 6 chiffres est dans le texte du dernier message) ; le saisir dans les 5 minutes.
5. Attendu : retour sur `http://localhost:4201`, la coque affiche « Connecté : +2250700000301 » et « Se déconnecter », et la page d'accueil affiche le bloc **« Compte créé, profil à compléter »** (D17). Le compte existe dans la console d'administration (realm `patients`, rôle `patient`).
6. Se déconnecter puis se reconnecter avec le même numéro : connexion sans second compte. Un code erroné trois fois impose un nouveau code ; le sixième envoi dans l'heure est refusé avec l'heure de nouvel essai (voir CT-11-001 à 003).

**C. `pro-portal` (sélecteur d'établissement, CT-11-008)**

1. Lancer `npm run start:pro-portal` ; ouvrir `http://localhost:4202`.
2. Connexion Keycloak (realm `professionals`, client `healthy-pro-web`) avec `pro-multi` / `pro-dev-password` : compte membre de deux établissements (`11111111-1111-4111-8111-111111111111` praticien, `22222222-2222-4222-8222-222222222222` secrétaire).
3. Attendu : la coque affiche le sélecteur « Établissement » avec un choix vide (« Choisir un établissement ») et les deux établissements, chacun suivi de ses rôles.
4. Ouvrir les outils de développement (onglet Réseau) ; choisir `1111…` : les requêtes vers la Gateway (par exemple `http://localhost:5160/...`) portent `X-Establishment-Id: 11111111-1111-4111-8111-111111111111`. Choisir `2222…` : l'en-tête passe à `22222222-2222-4222-8222-222222222222`. Recharger la page : le choix est conservé (mémorisé pour l'onglet).
5. Se déconnecter, puis se connecter avec `pro-estab-admin` / `pro-dev-password` (un seul établissement, `1111…`, rôle `establishment_admin`) : Keycloak impose d'abord la configuration d'un TOTP (CT-11-015) ; une fois fait, la coque affiche « Établissement : 11111111-… » **sans choix** et l'en-tête est transmis automatiquement.
6. Avec `recette-user` / `recette-dev-password` (aucun établissement) : aucun sélecteur, aucun en-tête `X-Establishment-Id`.
7. Message d'erreur (CT-11-007, volet visuel) : depuis la console du navigateur, avec `pro-multi` connecté, un appel manuel avec un établissement hors du claim reçoit `403` et le code `establishment.not_member` (message affiché par les écrans : « Vous n'êtes pas membre de l'établissement sélectionné. ») ; le volet automatique est l'E2E `IdentityE2ETests`.

### CT-11-015 : TOTP des rôles à privilèges

Prérequis : pile démarrée. Realm `professionals`, utilisateurs de développement de `realm-professionals.json` (un `establishment_admin`, un `platform_admin`, un `verifier` et un utilisateur ordinaire).

1. Se connecter en tant que `platform_admin` (mot de passe de développement) : Keycloak impose la configuration d'un authentificateur TOTP.
2. Idem pour `verifier` et pour `establishment_admin` (porteur du rôle technique `mfa_required`).
3. Se connecter avec l'utilisateur ordinaire : aucune configuration TOTP imposée ; l'enregistrement d'un TOTP reste possible depuis la console de compte.

### Application Patient (Android) : CT-11-005, CT-11-006 et CT-11-016

Constat **à faire par l'utilisateur** sur un émulateur ou un appareil Android (point d'arrêt 4 : non joué par l'agent, qui n'avait ni appareil ni émulateur démarré ; l'AVD `Medium_Phone_API_37.0` existe sur le poste). La biométrie ne se rejoue qu'avec un verrouillage d'écran configuré.

Prérequis :

1. **Pile complète** démarrée avec l'émetteur vu depuis l'émulateur (sous WSL, depuis la copie du dépôt, projet `hy-it11`) :

   ```bash
   cd ~/hs-it11
   HEALTHY_KC_HOSTNAME=http://10.0.2.2:8080 POSTGRES_PORT=5442 REDIS_PORT=6390 docker compose -p hy-it11 -f docker-compose.yml -f docker-compose.full.yml up -d --build --wait
   ```

   Les ports 8080 (Keycloak) et 5160 (Gateway) doivent être joignables par `localhost` côté Windows (transfert de ports de WSL) : l'émulateur les atteint par `10.0.2.2`. La console d'administration reste sur `http://localhost:8080`.
2. **Émulateur** : `& "$env:ANDROID_HOME\emulator\emulator.exe" -avd Medium_Phone_API_37.0`. Configurer un verrouillage d'écran (Réglages > Sécurité > Verrouillage de l'écran : code `1234`) et, pour la biométrie, enregistrer une empreinte (Réglages > Sécurité > Empreinte digitale ; « toucher » le capteur par `& "$env:ANDROID_HOME\platform-tools\adb.exe" -e emu finger touch 1`, ou Extended controls > Fingerprint). Le code de l'appareil suffit si aucune empreinte n'est enregistrée (D12).
3. **Installer l'application en Debug** (l'émulateur doit être démarré) : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -t:Install`, puis ouvrir **Seneya**. Journal utile : `adb logcat -s mono-stdout DOTNET`.

**CT-11-016 : première connexion et `GET /health`**

1. Onglet **Compte** : « Connectez-vous avec votre numéro de téléphone… » et le bouton « Se connecter par SMS ».
2. Toucher le bouton : l'onglet Chrome s'ouvre sur Keycloak (`http://10.0.2.2:8080/realms/patients/…`). Saisir un numéro fictif jamais utilisé, par exemple `+2250700000401`.
3. Sur le poste, lire le code : `curl "http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000401"` ; le saisir dans les 5 minutes.
4. Attendu : retour automatique dans l'application (redirection `ci.healthy.seneya.patient://callback`) ; l'écran affiche **« Compte créé, profil à compléter »** et **« Serveur joignable. »** (`GET /health` de la Gateway par `http://10.0.2.2:5160`, trafic en clair autorisé par la configuration de sécurité réseau Debug). Aucune erreur « cleartext » dans le journal.
5. **APK Release** : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` puis `& "$env:ANDROID_HOME\build-tools\36.0.0\aapt2.exe" dump xmltree --file AndroidManifest.xml <apk> | Select-String networkSecurityConfig` : aucune ligne ; `tar -tf <apk> | Select-String network_security_config` : aucune ligne (le contrôle est aussi fait par la CI). Un Release installé ne joint pas `http://10.0.2.2:5160` (trafic en clair refusé) : comportement attendu.

**CT-11-005 : déverrouillage sans OTP (US-002 critère 1)**

1. Après CT-11-016, noter le nombre de messages du simulateur pour le numéro (`curl` ci-dessus).
2. Fermer l'application (la retirer de la liste des applications récentes) puis la rouvrir.
3. Attendu : onglet **Compte** en état « Déverrouillez l'application… » et invite biométrique du système (« Déverrouiller Seneya ») ; accepter par l'empreinte (`adb -e emu finger touch 1`) ou le code de l'appareil.
4. Attendu : l'écran passe à « Compte créé, profil à compléter » **sans passer par le navigateur ni saisir de code** ; le nombre de messages du simulateur est inchangé. Refuser ou annuler l'invite : message « Déverrouillage refusé. », l'application reste verrouillée, la session est conservée. Sur un appareil sans verrouillage d'écran : message invitant à en configurer un.

**CT-11-006 : session révoquée ou de plus de 90 jours (US-002 critère 2)**

1. *Révocation* : application fermée, révoquer la session du numéro (console, realm `patients`, Users, utilisateur, **Sessions** puis « Sign out », ou la commande de [docs/RUNBOOKS.md](../../RUNBOOKS.md), « Révoquer une session »). Rouvrir l'application et déverrouiller : le rafraîchissement est refusé, l'écran revient à la connexion avec le message **« Votre session a expiré ou a été fermée : connectez-vous de nouveau avec un code SMS. »** ; une nouvelle connexion par code SMS rétablit l'accès.
2. *Plus de 90 jours* : se reconnecter, fermer l'application, avancer l'horloge de l'émulateur de 91 jours (Réglages > Système > Date et heure, désactiver l'heure automatique) puis rouvrir : message de session expirée **sans invite biométrique** (la règle est locale). Remettre l'heure automatique. La limite (89 jours : déverrouillage, 90 jours : OTP) est prouvée par `SessionPolicyTests`.

**Mesure du budget (CT-10-011, reprise)** : avec un appareil branché (`adb devices` liste l'appareil à l'état `device`, écran déverrouillé), `pwsh Healthy.Mobile/scripts/measure-android.ps1` ; à consigner dans la note. APK Release constatés le 07/12/2026 : Patient 33 026 131 octets, Pro 31 183 913 octets (budget 40 Mo).

### CT-11-017 : compilation iOS (`mobile-ios.yml`)

À faire par l'utilisateur après la poussée de la branche `iteration/11_identite` :

1. GitHub > Actions > workflow **mobile-ios** > « Run workflow » sur la branche `iteration/11_identite` (ou `gh workflow run mobile-ios.yml --ref iteration/11_identite`, puis `gh run watch`).
2. Attendu : les deux applications se construisent pour le simulateur iOS (non signées) ; la cible `net10.0-ios` de **Patient** compile avec `Plugin.Maui.Biometric`, `Duende.IdentityModel.OidcClient` et le schéma d'URL `ci.healthy.seneya.patient` de `Info.plist`. Relever le résultat dans le tableau des cas ; un échec se consigne comme limite avec une correction planifiée (critère 7 du plan).

## Synthèse de la campagne

Point d'arrêt 4 (07/12/2026), proposition de l'agent avant la campagne de l'utilisateur :

| Catégorie | Cas | Statut |
| --- | --- | --- |
| Automatique constaté | CT-11-001 à 004, 009, 015 (authenticator, `./mvnw -B verify`, WSL) ; CT-11-007 (E2E, 26 tests) ; CT-11-010 à 013 (Shared, Gateway, point d'arrêt 2) ; CT-11-008 et 014 (volets Vitest et E2E) ; volets automatiques de CT-11-005, 006, 016 (Core 95 tests, architecture 19 tests, APK Release sans trafic en clair) | OK, **CI de la PR à constater** |
| Manuel, à jouer par l'utilisateur | Volets navigateur de CT-11-001, 003, 008, 014, 015 (pas-à-pas A, B, C) ; volets appareil de CT-11-005, 006, 016 (pas-à-pas Android ci-dessus) | À jouer |
| Automatique, à déclencher par l'utilisateur | CT-11-017 (`mobile-ios.yml`) | À jouer |

Décision de recette : à prononcer par l'utilisateur après les volets manuels et la CI de la PR (voir la « Décision de sortie proposée » de la note).
