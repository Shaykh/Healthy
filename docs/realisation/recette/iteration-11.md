# Cahier de recette - Iteration 11 : Identité

Périmètre : realms Keycloak `patients` et `professionals`, authenticator OTP SMS et simulateur, claims et audience, validation des jetons par les services et la Gateway, politiques POL-1xx et `IAccessGuard`, connexion des applications web (`patient-web`, `pro-portal`, back-office) et de l'application Patient mobile, sélecteur d'établissement. Plan : [planning/iteration-11-identite.md](../../../planning/iteration-11-identite.md) ; note : [implementation-notes/iteration-11.md](../implementation-notes/iteration-11.md) ; matrice : [matrice-tracabilite.md](matrice-tracabilite.md).

Statut de la campagne : **jouée le 08/12/2026, OK avec réserves** : volets manuels joués et OK, une anomalie (ANO-11-001, démarrage des applications en Debug) corrigée puis vérifiée, CI de la PR verte (après trois correctifs : `mvnw` exécutable, test de temps de Shared, utilisateur de l'image Keycloak) ; CT-11-017 (iOS) reporté et mesure sur appareil réel en réserve, décisions de l'utilisateur du 08/12/2026, à lever au plus tard à la recette de l'itération 13 (voir la synthèse en fin de document). Avant la recette utilisateur : cahier complet, volets manuels à jouer (point d'arrêt 4 : volets automatiques constatés ; l'agent n'avait ni appareil Android ni navigateur ; voir « Synthèse de la campagne »). Historique : en cours de rédaction au point d'arrêt 1 (point d'arrêt 1 : volets automatiques de CT-11-001 à 004, 009, 014 et 015 constatés ; les autres cas sont rédigés et seront joués aux points d'arrêt suivants). Point d'arrêt 3 : volets automatiques de CT-11-007 (E2E), CT-11-008 (Vitest) et CT-11-014 (E2E, 26 tests) constatés ; **volets navigateur à jouer par l'utilisateur** (voir « CT-11-008 et CT-11-014 : connexion web »).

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
| CT-11-001 | Un numéro valide jamais inscrit reçoit un code ; saisi dans les 5 minutes, il crée le compte (rôle `patient`) et ouvre la session | US-001 c1, RG-001, RG-002 | 3 | Auto (JUnit, intégration Keycloak) + Manuel (`patient-web`, application Patient) | `SmsOtpFlowIT` (inscription complète par le flux `browser`) ; pas-à-pas ci-dessous | Volet automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` : 31 unitaires et 15 d'intégration verts ; après la revue : 32 unitaires et 18 d'intégration verts (07/12/2026)) ; **volet manuel `patient-web` OK** (joué par l'utilisateur le 08/12/2026) ; volet application Patient **OK** (joué par l'utilisateur sur l'émulateur Android, 08/12/2026, après correction de ANO-11-001) |
| CT-11-002 | Trois codes erronés : un nouveau code est exigé ; un code de plus de 5 minutes est refusé | US-001 c2, RG-002 | 3 | Auto (JUnit) | `OtpServiceTest`, `SmsOtpFlowIT` | Automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` verts) |
| CT-11-003 | Sixième envoi dans l'heure refusé, avec l'heure de nouvel essai | US-001 c3, RG-002 | 3 | Auto (JUnit) + Manuel | `OtpServiceTest`, `SmsOtpFlowIT` ; pas-à-pas ci-dessous | Volet automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` : 31 unitaires et 15 d'intégration verts ; après la revue : 32 unitaires et 18 d'intégration verts (07/12/2026)) ; **volet manuel OK** (joué par l'utilisateur le 08/12/2026) |
| CT-11-004 | Numéro hors format refusé ; un numéro déjà inscrit se connecte sans créer de second compte ; aucun code dans les journaux | RG-001, guide A.11 | 3 | Auto (JUnit, recherche dans les journaux du conteneur) | `PhoneNumberTest`, `OtpServiceTest`, `NoOtpInLogsTest`, `SmsOtpFlowIT` | Automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` verts) |
| CT-11-005 | Application Patient : appareil connecté depuis moins de 90 jours, déverrouillage par biométrie ou code de l'appareil, sans OTP | US-002 c1 | 10 | Auto (règle de décision dans Core) + Manuel (appareil) | `SessionPolicyTests`, `SessionServiceTests`, `AccountViewModelTests` (`Healthy.Mobile.Core.Tests/Authentication`) ; pas-à-pas « Application Patient (Android) » ci-dessous (émulateur, appareil réel ou sans appareil) | Volet automatique constaté le 07/12/2026 (Core : 95 tests verts) ; volet appareil **OK** (joué par l'utilisateur sur l'émulateur Android, 08/12/2026, après correction de ANO-11-001) |
| CT-11-006 | Session révoquée dans la console Keycloak, ou jeton de plus de 90 jours : un nouvel OTP est exigé | US-002 c2 | 10 | Auto (Core) + Manuel | Idem (refus du rafraîchissement ; 89 jours puis 90 jours) ; révocation selon `docs/RUNBOOKS.md` | Volet automatique constaté le 07/12/2026 ; volet appareil **OK** (joué par l'utilisateur sur l'émulateur Android, 08/12/2026, après correction de ANO-11-001) |
| CT-11-007 | Une requête désignant un établissement dont le professionnel n'est pas membre est refusée (`403 establishment.not_member`), avec un vrai jeton du realm `professionals` | US-017 c1 | 9 | Auto (Gateway, E2E) | `IdentityE2ETests` (jeton réel `pro-multi`, établissement hors du claim) | Automatique constaté le 07/12/2026 (WSL, 26 tests E2E verts) |
| CT-11-008 | `pro-portal` : le sélecteur liste les établissements du claim ; la bascule change l'établissement actif et l'en-tête transmis | US-017 c2 (partiel, D11) | 8 | Auto (Vitest) + Manuel | Specs de `shared/establishment` (`establishment-selector.component.spec.ts`) et `pro-portal` | Volet automatique constaté le 07/12/2026 (Vitest) ; **volet manuel OK** (pas-à-pas C révisé, joué par l'utilisateur le 08/12/2026 : établissement actif constaté par le stockage de session ; en-tête dans l'onglet Réseau reporté à l'itération 15) |
| CT-11-009 | Les jetons portent `patient_id`, `establishments`, `professional_id`, `platform_roles` et l'audience `healthy-api` ; l'utilisateur ne peut pas modifier ces attributs (console de compte, API de compte) | D2, D5 | 4 | Auto (intégration Keycloak) | `RealmClaimsIT` | Automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` verts) |
| CT-11-010 | Les services et la Gateway acceptent les jetons des deux realms et refusent un autre émetteur ou une autre audience | D7 | 5 | Auto (Shared, Gateway) | `MultiRealmAuthenticationTests`, `PublicIssuerAuthenticationTests`, `GatewayTwoRealmsTests` (note, Tasks 5 et 7) | Automatique constaté au point d'arrêt 2 (note) ; CI de la PR à constater |
| CT-11-011 | Politiques POL-1xx : matrice rôles × établissement actif (accordé, `403`, `401`) | D8, sécurité § 6 et § 10 | 6 | Auto (Shared) | Matrice des 25 politiques, `PolicyCatalogueTests` (note, Task 6) | Automatique constaté au point d'arrêt 2 (note) ; CI de la PR à constater |
| CT-11-012 | `IAccessGuard` : `self`, `self-or-guardian` (aucune délégation), `active-establishment` | D9 | 6 | Auto (Shared) | `AccessGuardTests` (note, Task 6) | Automatique constaté au point d'arrêt 2 (note) ; CI de la PR à constater |
| CT-11-013 | Une route dont la politique diffère de son `x-policy` fait échouer la CI | D10 | 7 | Auto (essai par mutation consigné) | `PolicyCoverageTests` (fixture), `ContractCoverageTests` des 7 services et de la Gateway ; routes héritées tolérées : `Contract/legacy-policies.txt` (liste décroissante) | Automatique constaté au point d'arrêt 2 ; mutation jouée le 07/12/2026 (3 rouges puis mutation retirée, 20 verts, note « Mutation de CT-11-013 ») ; CI de la PR à constater |
| CT-11-014 | Le back-office fonctionne avec le realm `professionals` (connexion, parcours existants) ; les tests E2E existants passent | D1 | 4 et 9 | Auto (E2E) + Manuel (pile complète) | `dotnet test Healthy.E2E/Healthy.E2E.slnx` ; connexion de `e2e-admin` au back-office (`http://localhost:4300`) | Volet E2E constaté le 07/12/2026 (point d'arrêt 3 : 26 tests verts sous WSL, realm `professionals`) ; **volet manuel OK** (pas-à-pas A, joué par l'utilisateur le 08/12/2026) |
| CT-11-015 | TOTP exigé pour `establishment_admin`, `platform_admin`, `verifier`, proposé aux autres | D6 | 4 | Auto (intégration Keycloak) + Manuel | `RealmClaimsIT` (flux de connexion) ; pas-à-pas ci-dessous | Volet automatique constaté le 07/12/2026 (WSL, `./mvnw -B verify` : 31 unitaires et 15 d'intégration verts ; après la revue : 32 unitaires et 18 d'intégration verts (07/12/2026)) ; **volet manuel OK** (joué par l'utilisateur le 08/12/2026 : TOTP exigé pour `platform-admin`, `platform-verifier`, `pro-estab-admin`, proposé à `pro-multi` et `platform-support`) |
| CT-11-016 | Application Patient en Debug : `GET /health` de la Gateway de développement réussit depuis l'émulateur ; l'APK Release n'autorise aucun trafic en clair | REV-10-013, D14 | 10 | Auto (contrôle de l'APK en CI) + Manuel | Étape « Release APKs forbid cleartext traffic » du job `mobile` ; tests d'architecture (`MobileArchitectureTests`) ; pas-à-pas « Application Patient (Android) » ci-dessous (émulateur, appareil réel ou sans appareil) | Volet automatique constaté le 07/12/2026 en local (`aapt2` : APK Release des deux applications sans configuration réseau, APK Debug avec) ; étape CI à constater sur la PR ; volet émulateur **OK** (joué par l'utilisateur sur l'émulateur Android, 08/12/2026, après correction de ANO-11-001) |
| CT-11-017 | Les deux applications compilent pour iOS (repris de CT-10-012) | D15, H8 | 11 | Auto (`mobile-ios.yml`, déclenchement manuel) | Déclenchement par l'utilisateur après la poussée de la branche (voir « CT-11-017 : compilation iOS ») | **Non joué, reporté** par décision de l'utilisateur le 08/12/2026 ; à jouer au plus tard à la recette de l'itération 13 (exécution manuelle ou hebdomadaire de `mobile-ios.yml` après la fusion) |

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

> À ce stade, **`pro-portal` n'appelle pas encore la Gateway** : l'en-tête `X-Establishment-Id` n'apparaît dans aucune requête de l'onglet Réseau. Les premiers appels arrivent avec l'agenda (itération 15, US-017 critère 2, D11). Le constat manuel porte donc sur l'**établissement actif**, que l'intercepteur `establishmentInterceptor` lit pour poser l'en-tête. L'ajout de l'en-tête aux seules requêtes vers la Gateway est prouvé par Vitest (`establishment.interceptor.spec.ts`, `establishment-selector.component.spec.ts`), et son traitement par la Gateway avec un vrai jeton `professionals` par l'E2E (`IdentityE2ETests`, CT-11-007).

1. Lancer `npm run start:pro-portal` ; ouvrir `http://localhost:4202`.
2. Connexion Keycloak (realm `professionals`, client `healthy-pro-web`) avec `pro-multi` / `pro-dev-password` : compte membre de deux établissements (`11111111-1111-4111-8111-111111111111` praticien, `22222222-2222-4222-8222-222222222222` secrétaire).
3. Attendu : la coque affiche le sélecteur « Établissement » avec un choix vide (« Choisir un établissement ») et les deux établissements, chacun suivi de ses rôles.
4. Ouvrir les outils de développement (F12), onglet **Application** > **Stockage de session** (Session Storage) > `http://localhost:4202`. Avant tout choix : la clé `healthy.activeEstablishment` est absente.
5. Choisir `1111…` : la clé `healthy.activeEstablishment` vaut `11111111-1111-4111-8111-111111111111`. Choisir `2222…` : elle passe à `22222222-2222-4222-8222-222222222222` (rafraîchir l'affichage du stockage si besoin).
6. Recharger la page (F5) : le sélecteur affiche toujours `2222…` et la clé est inchangée (choix mémorisé pour l'onglet). Ouvrir un nouvel onglet sur `http://localhost:4202` : aucun choix (le stockage de session est propre à l'onglet).
7. Se déconnecter, puis se connecter avec `pro-estab-admin` / `pro-dev-password` (un seul établissement, `1111…`, rôle `establishment_admin`) : Keycloak impose d'abord la configuration d'un TOTP (CT-11-015) ; une fois fait, la coque affiche « Établissement : 11111111-… » **sans liste de choix**, et la clé `healthy.activeEstablishment` vaut `11111111-1111-4111-8111-111111111111` sans action de l'utilisateur.
8. Se déconnecter, puis se connecter avec `recette-user` / `recette-dev-password` (aucun établissement) : aucun sélecteur, et la clé `healthy.activeEstablishment` est absente.

Le constat de l'en-tête dans l'onglet Réseau est reporté au premier appel de l'agenda (itération 15) ; voir « Limites restantes » de la note.

### CT-11-015 : TOTP des rôles à privilèges

Prérequis :

- pile démarrée **sans** `HEALTHY_KC_HOSTNAME` (émetteur `localhost`, comme pour les pas-à-pas web) ;
- une application d'authentification TOTP sur un téléphone (FreeOTP, Google Authenticator, Microsoft Authenticator…). À défaut, sur la page de configuration, cliquer « Impossible de scanner ? » pour afficher la clé, puis générer les codes avec un outil TOTP du poste (par exemple `oathtool --totp -b <clé>` sous WSL).

Comptes de développement du realm `professionals` (`docker/keycloak/realm-professionals.json` ; mots de passe **de développement uniquement**). Attention : les **noms d'utilisateur** diffèrent des noms de rôles.

| Utilisateur | Mot de passe | Rôle | TOTP attendu |
| --- | --- | --- | --- |
| `platform-admin` | `pro-dev-password` | `platform_admin` (composite, inclut `mfa_required`) | **Exigé** |
| `platform-verifier` | `pro-dev-password` | `verifier` (composite, inclut `mfa_required`) | **Exigé** |
| `pro-estab-admin` | `pro-dev-password` | `establishment_admin` dans l'établissement `1111…`, rôle technique `mfa_required` | **Exigé** |
| `platform-support` | `pro-dev-password` | `support` | Proposé seulement |
| `pro-multi` | `pro-dev-password` | `doctor`, praticien et secrétaire dans deux établissements | Proposé seulement |

Point d'entrée : la console de compte du realm, `http://localhost:8080/realms/professionals/account` (ou `pro-portal`, `http://localhost:4202`). Ouvrir une **fenêtre de navigation privée** pour chaque utilisateur, afin de ne pas réutiliser la session du précédent.

1. **`platform-admin` / `pro-dev-password`** : après le mot de passe, Keycloak affiche la page **« Configurer l'authentification mobile »** (QR code) et refuse d'aller plus loin sans elle. Scanner le QR code, saisir le code à 6 chiffres affiché par l'application et un nom d'appareil, valider : la session s'ouvre.
2. Se déconnecter puis se reconnecter avec `platform-admin` : Keycloak demande cette fois le **code à usage unique** après le mot de passe (et non plus la configuration). Un code erroné est refusé.
3. Refaire l'étape 1 avec **`platform-verifier`**, puis avec **`pro-estab-admin`**. Si le TOTP de `pro-estab-admin` a déjà été configuré au pas-à-pas C, Keycloak demande directement le code : c'est aussi un résultat conforme.
4. **`pro-multi` / `pro-dev-password`**, puis **`platform-support`** : la session s'ouvre **sans** page TOTP.
5. Avec `pro-multi` connecté, console de compte > **Sécurité du compte** > **Connexion** > « Authentification à deux facteurs » : un authentificateur TOTP **peut être ajouté** (proposé). Une fois ajouté, la connexion suivante de `pro-multi` demande le code.

Pour rejouer le cas : console d'administration `http://localhost:8080/admin` (`admin` / `admin` par défaut, variables `KC_BOOTSTRAP_ADMIN_USERNAME` et `KC_BOOTSTRAP_ADMIN_PASSWORD`), realm `professionals`, **Users**, utilisateur, onglet **Credentials**, supprimer la ligne `otp`. Ne pas enchaîner plus de 5 mots de passe erronés : la protection contre la force brute (REV-11-009) verrouille temporairement le compte ; le déverrouiller, si besoin, depuis **Users** > utilisateur > « Unlock » (ou attendre la fin du verrouillage).

### Application Patient (Android) : CT-11-001 (volet mobile), CT-11-005, CT-11-006 et CT-11-016

Constat **à faire par l'utilisateur**. Choisir d'abord la configuration disponible, puis suivre les étapes dans l'ordre : chaque cas s'appuie sur le précédent (CT-11-016 crée la session que CT-11-005 déverrouille et que CT-11-006 révoque).

| Configuration | Ce qui peut être joué | Ce qui ne peut pas l'être |
| --- | --- | --- |
| **1. Émulateur Android** (recommandée ; AVD `Medium_Phone_API_37.0` présent sur le poste) | Tout : CT-11-016, CT-11-001 (volet mobile), CT-11-005, CT-11-006, contrôle de l'APK Release | La mesure du budget de démarrage (`measure-android.ps1` vise un appareil réel) |
| **2. Appareil Android réel**, branché en USB | Installation de l'APK Release et mesure du budget (`measure-android.ps1`) ; contrôle que l'application démarre et affiche l'écran Compte | La connexion et le déverrouillage : en Debug, l'application vise la pile de développement par `10.0.2.2` (adresse de l'hôte **vue depuis l'émulateur**), injoignable depuis un appareil réel, et le trafic en clair n'est autorisé que vers cette adresse (D14) |
| **3. Sans émulateur ni appareil** | Le contrôle de l'APK Release (étape E ci-dessous) ; les volets automatiques (Core, architecture, CI) | Tous les volets appareil : ils restent « À jouer » ou deviennent une **réserve** acceptée explicitement dans la synthèse |

#### A. Préparer la pile (configuration 1)

1. Sous WSL, depuis la copie du dépôt (resynchronisée si besoin : `rsync -a --delete --exclude bin --exclude obj --exclude node_modules --exclude target --exclude /Healthy.Web/dist --exclude .angular /mnt/c/Cheick/healthy/ ~/hs-it11/`) :

   ```bash
   cd ~/hs-it11
   HEALTHY_KC_HOSTNAME=http://10.0.2.2:8080 POSTGRES_PORT=5442 REDIS_PORT=6390 docker compose -p hy-it11 -f docker-compose.yml -f docker-compose.full.yml up -d --build --wait
   ```

   `HEALTHY_KC_HOSTNAME` fait annoncer à Keycloak l'émetteur `http://10.0.2.2:8080/...`, joignable depuis l'émulateur. **Pendant cette séance**, les applications web du poste (`localhost:4200` à `4202`) ne peuvent plus se connecter : relancer la pile sans cette variable pour revenir aux pas-à-pas A à C.
2. Vérifier depuis Windows (PowerShell) :
   - `curl.exe -s -o NUL -w "%{http_code}" http://localhost:5160/health` : `200` ;
   - `curl.exe -s http://localhost:8080/realms/patients/.well-known/openid-configuration` : le champ `issuer` vaut `http://10.0.2.2:8080/realms/patients`.

   Si l'une des deux commandes échoue, le transfert de ports de WSL vers Windows n'est pas actif : redémarrer WSL (`wsl --shutdown`) puis la pile.
3. En fin de séance : `docker compose -p hy-it11 -f docker-compose.yml -f docker-compose.full.yml down -v` (projet `hy-it11` seulement).

#### B. Préparer l'émulateur (configuration 1)

1. Démarrer l'émulateur (PowerShell) : `& "$env:ANDROID_HOME\emulator\emulator.exe" -avd Medium_Phone_API_37.0`. Attendre l'écran d'accueil ; `& "$env:ANDROID_HOME\platform-tools\adb.exe" devices` doit lister `emulator-5554  device`.
2. Dans l'émulateur, **Réglages > Sécurité et confidentialité > Verrouillage de l'écran** : choisir **Code** et saisir `1234`. Sans verrouillage d'écran, le déverrouillage (CT-11-005) est impossible : l'application l'indique.
3. Pour la biométrie (facultatif, le code `1234` suffit à CT-11-005) : **Réglages > Sécurité > Empreinte digitale** (ou « Déverrouillage par empreinte ») ; à chaque demande de « toucher le capteur », exécuter `& "$env:ANDROID_HOME\platform-tools\adb.exe" -e emu finger touch 1` (ou le panneau « ... » de l'émulateur > **Fingerprint** > « Touch the sensor »), jusqu'à l'enregistrement.
4. Vérifier que l'émulateur joint la pile : ouvrir Chrome dans l'émulateur sur `http://10.0.2.2:5160/health` : la page répond (état `Healthy`).

#### C. Installer l'application Patient en Debug (configuration 1)

1. Depuis la racine du dépôt, l'émulateur démarré : `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Debug -t:Install`.
2. Ouvrir **Seneya** dans le tiroir d'applications.
3. Journal utile pendant les essais (autre fenêtre) : `& "$env:ANDROID_HOME\platform-tools\adb.exe" logcat -s mono-stdout DOTNET`.

#### D. Dérouler les cas (configuration 1)

**CT-11-016 et CT-11-001 (volet mobile) : première connexion par SMS et `GET /health`**

1. Onglet **Compte** : le texte « Connectez-vous avec votre numéro de téléphone… » et le bouton **« Se connecter par SMS »**.
2. Toucher le bouton : un onglet Chrome s'ouvre sur la page Keycloak `http://10.0.2.2:8080/realms/patients/…`. Saisir un numéro fictif **jamais utilisé**, par exemple `+2250700000401`, puis valider.
3. Sur le poste, lire le code : `curl.exe -s "http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000401"` ; le saisir dans les 5 minutes.
4. Attendu :
   - retour automatique dans l'application (redirection `ci.healthy.seneya.patient://callback`) ;
   - l'écran affiche **« Compte créé, profil à compléter »** (CT-11-001, volet mobile ; D17) ;
   - puis **« Serveur joignable. »** (`GET /health` de la Gateway par `http://10.0.2.2:5160`, trafic en clair autorisé par la configuration réseau Debug : CT-11-016) ;
   - aucune ligne `Cleartext HTTP traffic … not permitted` dans le journal.
5. Facultatif : dans la console Keycloak (`http://localhost:8080/admin`, realm `patients`, **Users**), l'utilisateur `+2250700000401` existe avec le rôle `patient`.

**CT-11-005 : déverrouillage sans OTP (US-002 critère 1)**

1. Noter le nombre de messages du simulateur pour le numéro (commande de l'étape 3 ci-dessus).
2. Fermer l'application : bouton « Applications récentes » de l'émulateur, puis balayer Seneya vers le haut.
3. Rouvrir **Seneya**, onglet **Compte** : état « Déverrouillez l'application… » et invite système **« Déverrouiller Seneya »**.
4. Accepter par l'empreinte (`adb -e emu finger touch 1`) ou par le code `1234`.
5. Attendu : l'écran passe à « Compte créé, profil à compléter » **sans ouvrir Chrome ni saisir de code** ; le nombre de messages du simulateur est **inchangé**.
6. Fermer et rouvrir, puis **annuler** l'invite : message « Déverrouillage refusé. » ; l'application reste verrouillée ; une nouvelle ouverture redemande le déverrouillage (la session est conservée).

**CT-11-006 : session révoquée ou de plus de 90 jours (US-002 critère 2)**

1. *Révocation* :
   1. fermer l'application ;
   2. révoquer la session : console Keycloak `http://localhost:8080/admin`, realm `patients`, **Users**, utilisateur `+2250700000401`, onglet **Sessions**, **Sign out** (ou la commande de [docs/RUNBOOKS.md](../../RUNBOOKS.md), « Révoquer une session ») ;
   3. rouvrir l'application et déverrouiller ;
   4. attendu : le rafraîchissement est refusé et l'écran revient à la connexion avec **« Votre session a expiré ou a été fermée : connectez-vous de nouveau avec un code SMS. »** ; une nouvelle connexion par code SMS (étapes 2 à 4 de CT-11-016) rétablit l'accès, et le simulateur reçoit **un nouveau** message.
2. *Plus de 90 jours* :
   1. fermer l'application ;
   2. **Réglages > Système > Date et heure** : désactiver « Régler l'heure automatiquement », puis avancer la date de **91 jours** ;
   3. rouvrir l'application ;
   4. attendu : message de session expirée **sans invite de déverrouillage** (la règle des 90 jours est locale) ;
   5. réactiver l'heure automatique.

   La frontière exacte (89 jours : déverrouillage ; 90 jours : OTP) est prouvée par `SessionPolicyTests`.

#### E. Contrôler l'APK Release (toutes configurations)

1. `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` ; l'APK signé est dans `Healthy.Mobile/src/Healthy.Mobile.Patient/bin/Release/net10.0-android/` (`ci.healthy.seneya.patient-Signed.apk`).
2. `& "$env:ANDROID_HOME\build-tools\36.0.0\aapt2.exe" dump xmltree --file AndroidManifest.xml <apk> | Select-String "networkSecurityConfig|usesCleartextTraffic"` : **aucune ligne**.
3. `tar -tf <apk> | Select-String network_security_config` : **aucune ligne**.
4. Même contrôle sur l'APK Debug (`bin/Debug/net10.0-android/`), à titre de témoin : les deux commandes renvoient une ligne.

Ce contrôle est aussi fait par la CI (étape « Release APKs forbid cleartext traffic » du job `mobile`).

#### F. Appareil réel (configuration 2)

1. Sur l'appareil : activer les **Options pour les développeurs** (Réglages > À propos > appuyer 7 fois sur « Numéro de build ») puis le **Débogage USB** ; brancher l'appareil et accepter l'empreinte RSA du poste.
2. `& "$env:ANDROID_HOME\platform-tools\adb.exe" devices` : l'appareil est listé à l'état `device`.
3. Installer l'APK Release de l'étape E : `adb -d install -r <apk>` ; ouvrir **Seneya** : l'application démarre et l'onglet **Compte** affiche le bouton de connexion (la connexion elle-même n'est pas jouable sur un appareil réel à cette itération, voir le tableau).
4. Mesure du budget (CT-10-011, reprise) : le script exige **un seul** appareil branché (émulateur arrêté) et **les deux applications installées** ; construire et installer aussi l'APK Release de Pro (`dotnet build Healthy.Mobile/src/Healthy.Mobile.Pro -f net10.0-android -c Release`, puis `adb -d install -r Healthy.Mobile/src/Healthy.Mobile.Pro/bin/Release/net10.0-android/<apk signé>`). Écran déverrouillé : `pwsh Healthy.Mobile/scripts/measure-android.ps1` ; consigner la taille et le temps de démarrage dans la note. APK Release constatés le 07/12/2026 : Patient 33 026 131 octets, Pro 31 183 913 octets (budget 40 Mo).

#### G. Consigner

Relever pour chaque cas : statut (OK, KO avec anomalie `ANO-11-NNN`), configuration utilisée (émulateur ou appareil), date. Sans émulateur ni appareil (configuration 3), indiquer pour CT-11-005, 006, 016 et le volet mobile de CT-11-001 : « non joué, réserve » et le motif ; la décision de recette dira si la réserve est acceptée.

### CT-11-017 : compilation iOS (`mobile-ios.yml`)

À faire par l'utilisateur après la poussée de la branche `iteration/11_identite` :

1. GitHub > Actions > workflow **mobile-ios** > « Run workflow » sur la branche `iteration/11_identite` (ou `gh workflow run mobile-ios.yml --ref iteration/11_identite`, puis `gh run watch`).
2. Attendu : les deux applications se construisent pour le simulateur iOS (non signées) ; la cible `net10.0-ios` de **Patient** compile avec `Plugin.Maui.Biometric`, `Duende.IdentityModel.OidcClient` et le schéma d'URL `ci.healthy.seneya.patient` de `Info.plist`. Relever le résultat dans le tableau des cas ; un échec se consigne comme limite avec une correction planifiée (critère 7 du plan).

Décision de l'utilisateur du 08/12/2026 : **compilation iOS reportée** ; le cas sera joué au plus tard à la recette de l'itération 13.

## Synthèse de la campagne

Point d'arrêt 4 (07/12/2026), proposition de l'agent avant la campagne de l'utilisateur :

| Catégorie | Cas | Statut |
| --- | --- | --- |
| Automatique constaté | CT-11-001 à 004, 009, 015 (authenticator, `./mvnw -B verify`, WSL) ; CT-11-007 (E2E, 26 tests) ; CT-11-010 à 013 (Shared, Gateway, point d'arrêt 2) ; CT-11-008 et 014 (volets Vitest et E2E) ; volets automatiques de CT-11-005, 006, 016 (Core 95 tests, architecture 19 tests, APK Release sans trafic en clair) | OK, **CI de la PR à constater** |
| Manuel, joué par l'utilisateur | CT-11-001 (volet `patient-web`), CT-11-003, CT-11-008 (pas-à-pas C), CT-11-014 (back-office), CT-11-015 : **OK** (08/12/2026) ; pas-à-pas web A, B et C : **OK** (08/12/2026) ; volets appareil de CT-11-001 (application Patient), 005, 006, 016 : **OK** (émulateur Android, 08/12/2026) | OK |
| Manuel, non joué | Mesure du budget de démarrage sur appareil réel (`measure-android.ps1`, reprise de CT-10-011, pas-à-pas Android étape F) | **Non joué, réserve acceptée** par l'utilisateur le 08/12/2026 : aucun appareil réel disponible ; l'émulateur ne mesure pas le budget. Les APK Release (Patient 33 026 131 octets, Pro 31 183 913 octets, 07/12/2026) restent sous le budget de taille de 40 Mo ; le temps de démarrage sur appareil réel reste à mesurer |
| Automatique, reporté | CT-11-017 (`mobile-ios.yml`) | **Non joué, reporté** par décision de l'utilisateur le 08/12/2026 ; à jouer au plus tard à la recette de l'itération 13 (exécution manuelle ou hebdomadaire de `mobile-ios.yml` après la fusion) |

Campagne du 08/12/2026 :

| Catégorie | Cas | Statut |
| --- | --- | --- |
| Automatique | Tous les volets automatiques (CT-11-001 à 004, 007 à 016) | **OK** : CI de la PR verte (08/12/2026), y compris `keycloak`, `e2e`, `mobile` (APK Release sans trafic en clair), `semgrep` et `gitleaks` |
| Manuel | CT-11-001 (`patient-web` et application Patient), 003, 005, 006, 008, 014, 015, 016 | **OK** (navigateur et émulateur Android) |
| Réserve | Mesure de démarrage sur appareil réel (`measure-android.ps1`) | Non jouée, réserve acceptée |
| Reporté | CT-11-017 (`mobile-ios.yml`) | Non joué, reporté |

Anomalie : ANO-11-001, corrigée et vérifiée (cas rejoués OK). Correctifs de CI pendant la campagne : voir la note de l'itération.

**Décision de recette (08/12/2026) : OK avec réserves.** Réserves, à lever au plus tard à la recette de l'itération 13 : CT-11-017 (compilation iOS) et la mesure de démarrage sur appareil réel.

## Anomalies

| Id | Gravité | Cas touchés | Description | Correction | Statut |
| --- | --- | --- | --- | --- | --- |
| ANO-11-001 | Bloquante pour les volets mobiles | CT-11-001 (volet mobile), 005, 006, 016 | L'application Patient compilée en **Debug** plante au démarrage sur l'émulateur (`FATAL EXCEPTION` : `XamlParseException` puis `InvalidCastException` dans `AccountPage.InitializeComponent`) ; le Release démarre. En Debug, MAUI interprète le XAML à l'exécution. | `HealthyApplication.xaml` : `Source` des dictionnaires suffixées par `;assembly=Healthy.Mobile.UI` ; `AccountPage.xaml` : le style `HyButton` (style de `Label`) n'est plus appliqué à deux `Button` (style implicite de la charte). Tests d'architecture `MauiXamlRuntimeTests` (rouges puis verts). Patient et Pro vérifiés en Debug sur l'émulateur. | Corrigée ; cas rejoués **OK** par l'utilisateur (08/12/2026) |
