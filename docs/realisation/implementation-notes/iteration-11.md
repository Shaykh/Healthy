# Iteration 11 - Notes de realisation

Identité de la plateforme : deux realms Keycloak (`patients`, `professionals`), authenticator OTP SMS et son simulateur, validation des jetons des deux realms, politiques POL-1xx et `IAccessGuard`, connexion des applications web et mobile Patient, sélecteur d'établissement. Plan : [planning/iteration-11-identite.md](../../../planning/iteration-11-identite.md) ; cahier de recette : [recette/iteration-11.md](../recette/iteration-11.md) ; matrice : [recette/matrice-tracabilite.md](../recette/matrice-tracabilite.md).

## Portée

Livrer l'identité de la plateforme (voir « Périmètre » du plan). Exclus : profil patient, âge minimal, consentement initial et `patient.registered` (itération 13, D17), alimentation des attributs `establishments`, `professional_id` et `patient_id` (itérations 12 et 13), adaptateur HTTP de l'agrégateur SMS (D4), conditions `care-relationship` et `own-agenda`, connexion de l'application Pro mobile (D13, itération 15), signature des webhooks (POL-101, itération 17), migration des routes héritées vers les politiques POL-1xx.

## Decisions initiales

**Référence de base** : branche `iteration/11_identite`, **déjà créée** avant l'implémentation à partir de `develop` (fusion de l'itération 10) ; le plan de l'itération y est commité en `cc663bd431dee6c0171cf6700cdee7b4067e038b` (`docs(planning): plan iteration 11 (identity)`). **La référence de base du diff à relire est `cc663bd`** (`git diff cc663bd`).

Décisions du plan (voir « Choix de cadrage » du plan, reprises telles quelles ; D1, D4, D13 et D17 validées par l'utilisateur le 07/12/2026) :

| ID | Décision (résumé) | Statut |
| --- | --- | --- |
| D1 | Deux realms `patients` et `professionals` ; realm `healthy` supprimé ; rôles hérités conservés temporairement dans `professionals` ; back-office et E2E sur `professionals` | Plan ; **livré (Task 4)** |
| D2 | Clients publics PKCE S256, audience `healthy-api` par mapper, jeton d'accès 5 min, hors ligne 90 jours glissants (`patients`), session 12 h (`professionals`) | Plan ; **livré (Task 4)** |
| D3 | Authenticator OTP SMS : projet Maven `Healthy.Keycloak/healthy-keycloak-sms-otp/` (Java 21, wrapper versionné), compte créé après vérification, compteurs dans `SingleUseObjectProvider`, thème `seneya` | Plan ; **livré (Task 3)** |
| D4 | `SmsSender` derrière un port (option SPI `sms-sender`), simulateur seul, ressource de realm de développement, aucun code dans un journal | Plan ; **livré (Task 3)** |
| D5 | Claims `patient_id`, `establishments` (JSON), `professional_id`, `platform_roles` ; attributs en lecture seule pour l'utilisateur | Plan ; **livré (Task 4)** |
| D6 | TOTP obligatoire pour `establishment_admin`, `platform_admin`, `verifier` (rôle technique `mfa_required` pour `establishment_admin`) | Plan ; **livré (Task 4)** |
| D7 | Deux schémas JWT Bearer sélectionnés par `iss`, `ICurrentUser` | Plan ; Task 5 |
| D8 | Politiques POL-100 à POL-193, valeur = identifiant | Plan ; Task 6 |
| D9 | `IAccessGuard`, `IGuardianshipReader` | Plan ; Task 6 |
| D10 | Contrôle `x-policy` dans `OpenApiContractCoverage` | Plan ; Task 7 |
| D11 | Web : `shared/auth` par application, sélecteur d'établissement | Plan ; Task 8 |
| D12 | Mobile Patient : `Duende.IdentityModel.OidcClient`, biométrie MIT, règle de décision dans Core | Plan ; Task 10 |
| D13 | Pro mobile reporté à l'itération 15 ; client `healthy-pro-mobile` créé ici | Plan ; client **livré (Task 4)** |
| D14 | REV-10-013 : trafic en clair limité à `10.0.2.2` en Debug | Plan ; Task 10 |
| D15 | CI : job `keycloak`, image Keycloak du dépôt, entrée Dependabot `maven`, job `e2e` sur les deux realms, iOS déclenché manuellement | Plan ; **livré (Tasks 3 et 4)** sauf déclenchement iOS (Task 11) |
| D16 | Identité de développement étendue (`PatientId`, `ProfessionalId`, `Establishments` JSON) | Plan ; Task 5 |
| D17 | US-001 critères 1 à 3 ici ; critère 4, profil, consentement et `patient.registered` à l'itération 13 | Plan |
| D18 | Matrice de traçabilité (P3) | Plan ; **livré (Task 1)** |

## Prérequis du poste

| Prérequis | Pour | Constat au 07/12/2026 |
| --- | --- | --- |
| JDK 21 | Authenticator (Maven), Android | Présent (OpenJDK 21.0.13) |
| Maven | Authenticator | **Absent, volontairement** : wrapper versionné (`mvnw`, `mvnw.cmd`, `.mvn/wrapper/`), distribution Maven 3.9.11 téléchargée dans `~/.m2/wrapper` au premier appel, aucune installation globale |
| Docker sous WSL, copie `~/hs-it11` du dépôt | Test d'intégration Keycloak, pile complète, `Healthy.E2E` | Présent (Docker 28.5.2) ; projet compose `hy-it11` pour ne toucher à aucun conteneur de l'utilisateur |
| Image `quay.io/keycloak/keycloak:25.0@sha256:82c5b7a1…` | Authenticator compilé contre cette version | Présente sous WSL, **Keycloak 25.0.6** (`kc.sh --version`) |
| Émulateur ou appareil Android avec biométrie ou code configuré | CT-11-005, 006 et 016 (Tasks 10 et 11) | À fournir (point d'arrêt 4) |

## Validations attendues

| Quand | Validation |
| --- | --- |
| Task 1 | Note, matrice et section du `docs/realisation/README.md` ; référence de base consignée |
| Task 2 | Cahier de recette CT-11-001 à 017 rédigé |
| Task 3 | Tests JUnit rouges puis verts (`./mvnw -B test`) ; `./mvnw -B verify` sous WSL (test d'intégration Testcontainers) |
| Task 4 | `./mvnw -B verify` (claims, audience, TOTP, attributs en lecture seule) ; pile complète et `Healthy.E2E` sous WSL (23 tests ou plus) |
| Tasks 5 à 7 | Point d'arrêt 2 |
| Tasks 8 et 9 | Point d'arrêt 3 |
| Tasks 10 et 11 | Point d'arrêt 4 |

## Avancement des taches

| Tâche | Statut |
| --- | --- |
| Task 1 : trace de réalisation | Steps 1 à 3 faits (voir « Avancement Task 1 ») |
| Task 2 : cahier de recette | Step 1 fait : CT-11-001 à 017 rédigés dans [recette/iteration-11.md](../recette/iteration-11.md) |
| Task 3 : authenticator OTP SMS et simulateur | Steps 1 à 5 faits (voir « Avancement Task 3 » et « Corrections du point d'arrêt 1 ») |
| Task 4 : realms, image Keycloak, migration du realm `healthy` | Steps 1 à 4 faits (voir « Avancement Task 4 ») ; **point d'arrêt 1 soumis à l'utilisateur** |
| Task 5 : jetons des deux realms, identité de développement | Steps 1 à 3 faits (voir « Avancement Task 5 ») |
| Task 6 : politiques POL-1xx et `IAccessGuard` | Steps 1 à 3 faits (voir « Avancement Task 6 ») |
| Task 7 : égalité politique de route et `x-policy` | Steps 1 à 3 faits (voir « Avancement Task 7 ») ; **point d'arrêt 2 soumis à l'utilisateur** |
| Task 8 : applications web et sélecteur d'établissement | Steps 1 à 3 faits (voir « Avancement Task 8 ») |
| Task 9 : pile complète avec les nouveaux realms | Steps 1 et 2 faits côté automatique (voir « Avancement Task 9 ») ; **constat navigateur à faire par l'utilisateur** ; **point d'arrêt 3 à soumettre** |

## Avancement Task 1 : trace de réalisation de l'itération 11

### Step 1 : branche

La branche `iteration/11_identite` existait déjà (créée par l'orchestrateur depuis `develop`, plan commité en `cc663bd431dee6c0171cf6700cdee7b4067e038b`) : aucune branche créée par l'implémenteur (écart au libellé du Step 1, voulu). `git rev-parse HEAD` au départ : `cc663bd431dee6c0171cf6700cdee7b4067e038b`, arbre propre ; c'est la **référence de base du diff**.

### Step 2 : note et README

Note créée (ce document : décisions D1 à D18, prérequis du poste, validations attendues). `docs/realisation/README.md` : section « Iteration 11 - Identité » ajoutée (contrats, décisions, liens) et ligne 11 ajoutée au tableau de statut (en cours).

### Step 3 : matrice de traçabilité

`docs/realisation/recette/matrice-tracabilite.md` **existait déjà** (créée aux itérations précédentes, une section par itération) : écart au libellé « créer » du plan, la section « Iteration 11 - Identité » y est **ajoutée** (US-001 critères 1 à 3, US-002, US-017 ; décisions D1 à D10 à mesure de leur réalisation), avec la mention « US-001 critère 4 : itération 13 ».

## Avancement Task 2 : cahier de recette

`docs/realisation/recette/iteration-11.md` : CT-11-001 à CT-11-017 (exigence, tâche qui livre le cas, type, test ou procédure, statut), prérequis de l'environnement de recette (JDK 21 et wrapper Maven, Docker sous WSL avec le projet compose `hy-it11`, lecture du code par le simulateur, utilisateurs de développement), pas-à-pas des cas manuels (CT-11-001 et 003, CT-11-015). Statuts « À jouer » (les constats automatiques sont consignés ici et reportés à la clôture).

## Avancement Task 3 : authenticator OTP SMS et simulateur

### Step 1 : squelette Maven

`Healthy.Keycloak/healthy-keycloak-sms-otp/` : `pom.xml` (Java 21 par `maven.compiler.release`, Keycloak 25.0.6 en `provided`, JUnit 5, AssertJ, Testcontainers 1.21.4, `testcontainers-keycloak` 3.9.1, Jackson en test), Maven Wrapper **3.3.2 en mode `only-script`** (`mvnw` et `mvnw.cmd` téléchargés du dépôt `apache/maven-wrapper` au tag `maven-wrapper-3.3.2`, `.mvn/wrapper/maven-wrapper.properties` : Maven 3.9.11 avec somme SHA-512 de la distribution). `./mvnw -v` fonctionne sans Maven installé (Maven téléchargé dans `~/.m2/wrapper`). `.gitattributes` : `mvnw` en LF, `mvnw.cmd` en CRLF ; `.gitignore` : `Healthy.Keycloak/**/target/`. **Licences** (toutes hors du JAR livré, portée `provided` ou `test`) : Keycloak Apache-2.0 ; `jboss-logging` Apache-2.0 ; `jakarta.ws.rs-api` EPL-2.0 / GPL-2.0 avec exception classpath ; JUnit Jupiter EPL-2.0 ; AssertJ Apache-2.0 ; Testcontainers MIT ; `testcontainers-keycloak` Apache-2.0 ; Jackson Apache-2.0 (tableau dans `Healthy.Keycloak/README.md`).

### Step 2 : tests rouges d'abord

Tests écrits avant le code, contre des squelettes qui lèvent `UnsupportedOperationException` : `./mvnw -B test` **rouge, 28 tests en échec sur 28** (`PhoneNumberTest` 15, `OtpServiceTest` 13 : normalisation RG-001, code à 6 chiffres, expiration à 5 minutes, 3 essais, 5 envois par heure puis refus avec l'heure de nouvel essai, fin du refus, fenêtre qui repart, numéros indépendants). `NoOtpInLogsTest` (aucun code ni numéro en clair dans un journal, simulateur compris, par capture `java.util.logging`) et `SimulatorSmsSenderTest` ont été écrits avec l'implémentation (ils portent sur le simulateur, qui n'avait pas de squelette). Une erreur de mon test (`PhoneNumberTest`, nombre d'étoiles du masque) a été corrigée au premier passage au vert.

### Step 3 : implémentation

- `ci.healthy.keycloak.sms` : `PhoneNumber`, `OtpPolicy` (valeurs de RG-002), `OtpService` (sans dépendance à Keycloak : les codes sont stockés sous forme d'**empreinte SHA-256** du numéro et du code, comparée en temps constant), `OtpStateStore` et `KeycloakOtpStateStore` (`SingleUseObjectProvider`), `SecureRandomCodeGenerator`, `SmsOtpAuthenticator` et `SmsOtpAuthenticatorFactory` (id `healthy-sms-otp`), SPI `sms-sender` (`SmsSender`, `SmsSenderProvider`, `SmsSenderProviderFactory`, `SmsSenderSpi`), `SimulatorSmsSender` (+ fabrique, id `simulator`, + `SimulatorMessageBox`), `SmsSimulatorResource` et sa fabrique (ressource de realm `sms-simulator`).
- Thème `seneya` (`theme/seneya/login/` : `theme.properties`, `sms-phone.ftl`, `sms-code.ftl`, `messages_fr.properties`, `messages_en.properties`) enregistré par `META-INF/keycloak-themes.json` ; services déclarés dans `META-INF/services/`.
- Comportement : numéro invalide : message, aucun envoi ; trois codes erronés : nouveau code exigé (l'ancien est refusé) ; « Renvoyer le code » compte dans la limite de 5 envois par heure ; au sixième envoi, retour au formulaire du numéro avec « Réessayez à partir de HH:mm UTC le jj/mm/aaaa » ; « Changer de numéro » ; le compte est créé **après** la vérification (nom d'utilisateur = numéro E.164, attribut `phone_number`, rôle `patient`), un numéro connu est connecté sans second compte, un compte désactivé est refusé.

### Step 4 : test d'intégration

`SmsOtpFlowIT` (6 tests) et `RealmClaimsIT` (8 tests) : Testcontainers, image **épinglée par empreinte** (propriété `keycloak.image` de la POM, 25.0.6), fournisseur chargé depuis `target/classes`, **realms du dépôt importés tels quels** (`docker/keycloak/realm-*.json`, copiés en ressources de test), simulateur actif. Le flux `browser` est rejoué par HTTP (autorisation + PKCE, formulaires, échange du code) ; le code est lu par la ressource du simulateur. Couvre CT-11-001 (inscription, compte absent avant la vérification, rôle `patient`, audience), CT-11-002 (trois essais, ancien code refusé, nouveau code accepté ; l'expiration à 5 minutes reste couverte en unitaire, l'attente réelle étant impraticable), CT-11-003 (sixième envoi refusé avec l'heure), CT-11-004 (numéro hors format, numéro existant connecté deux fois sans second compte, **journaux du conteneur sans aucun code lu ni numéro en clair**, avec la trace masquée « SMS OTP sent to +225********01 » présente).

### Step 5 : validations

| Commande | Résultat |
| --- | --- |
| `./mvnw -B test` (Windows) | 34 tests unitaires verts (avant le code : 28 rouges) ; 31 après le retrait du mapper Java |
| `./mvnw -B verify` (WSL, copie `~/hs-it11`, JDK 25 du poste, `release` 21) | **BUILD SUCCESS** : 34 tests unitaires + 14 tests d'intégration (`RealmClaimsIT` 8, `SmsOtpFlowIT` 6) verts |

### Écarts et points d'attention (Task 3)

1. ~~Mapper `platform_roles` en Java~~ : **retiré** (décision de l'utilisateur du 07/12/2026, voir « Corrections du point d'arrêt 1 »).
2. **La ressource du simulateur « n'existe que si le simulateur est actif »** : une `RealmResourceProviderFactory` ne peut pas être enregistrée conditionnellement ; la ressource est publiée mais répond `404` sans corps quand le fournisseur configuré n'est pas le simulateur (testé indirectement : le simulateur est actif dans les tests ; le cas inactif n'a pas de test d'intégration, **limite**).
3. **Option SPI** : « option SPI `sms-sender` » est réalisée comme un vrai SPI Keycloak : `--spi-sms-sender-provider=simulator` (variable `KC_SPI_SMS_SENDER_PROVIDER`).
4. **Concurrence** : `SingleUseObjectProvider` n'offre pas d'incrément atomique ; deux demandes strictement simultanées pour un même numéro peuvent dépasser la limite d'une unité (lecture puis écriture). Compteurs partagés entre nœuds, mais sans verrou : risque jugé acceptable pour un SMS (le coût est borné) ; à renforcer si l'agrégateur facture.
5. **JDK** : sous WSL le JDK du poste est 25 (Ubuntu) ; la compilation vise `release` 21 ; la CI utilise le JDK 21 de l'image `ubuntu-latest` (`JAVA_HOME_21_X64`).
6. **Ordre des tâches** : l'étape 4 de la Task 3 importe les realms de la Task 4 (Step 1), générés avant ; pas de realm de test distinct.
7. Au démarrage, Keycloak avertit (KC-SERVICES0047) que les SPI `authenticator`, `protocol-mapper` et `realm-restapi-extension` sont « internes » : information, sans effet (dépendance à la version exacte, voir le risque du plan).
8. `testcontainers-keycloak` ne détecte pas la version d'une image référencée par empreinte et applique les variables d'administrateur de Keycloak 26 : la fixture fixe `KEYCLOAK_ADMIN` et `KEYCLOAK_ADMIN_PASSWORD`.

## Avancement Task 4 : realms, image Keycloak, migration du realm `healthy`

### Step 1 : realms exportés

`docker/keycloak/realm-patients.json` et `realm-professionals.json` (générés par un script jetable puis versionnés ; `realm-healthy.json` supprimé, D1). Contenu :

- **Clients publics PKCE S256** (code d'autorisation seulement) : `healthy-patient-web` (`http://localhost:4201/*`), `healthy-patient-mobile` (`ci.healthy.seneya.patient://callback`) ; `healthy-backoffice` (4200 et 4300 : port publié par le compose « full »), `healthy-pro-web` (4202), `healthy-pro-mobile` (`ci.healthy.seneya.pro://callback`) ; **`healthy-e2e`** (public, flux par mot de passe seul, standard flow désactivé, développement uniquement). Mapper d'audience `healthy-api` sur chacun ; aucun secret.
- **Durées** : jeton d'accès 300 s ; `patients` : session hors ligne de 90 jours glissants (`offlineSessionIdleTimeout` 7 776 000 s, sans durée maximale) ; `professionals` : session de 12 h (inactivité et durée maximale 43 200 s).
- **Rôles** : `patient` ; `professional`, `platform_admin`, `verifier`, `support`, `moderator`, `mfa_required` et, **temporairement (D1)**, `admin`, `doctor`, `nurse`, `receptionist`, `billing_staff` ; le rôle `user` disparaît. Rôle par défaut de chaque realm : `patient` / `professional` (+ `offline_access`, `uma_authorization`, rôles du compte).
- **Mappers** : `patient_id` ; `establishments` (attribut JSON, type de claim JSON), `professional_id`, `platform_roles` (mapper standard « rôle de realm » `oidc-usermodel-realm-role-mapper`, multivalué : porte **tous** les rôles du realm, le filtrage sur les quatre rôles de plateforme est fait par les services à la Task 5).
- **Profil utilisateur déclaratif** : `patient_id`, `establishments` et `professional_id` en **lecture et écriture réservées à l'administrateur** (D5) ; `phone_number` modifiable par l'administrateur seulement ; l'action requise `VERIFY_PROFILE` est désactivée dans `patients` (pas d'e-mail ni de nom pour un compte créé par OTP).
- **Flux** : `patients` : flux `sms-browser` (cookie SSO ou sous-flux avec `healthy-sms-otp`) ; `professionals` : `pro-browser` (cookie ou mot de passe, puis deux sous-flux conditionnels : TOTP **obligatoire** si le rôle `mfa_required` est détenu, TOTP **demandé s'il est configuré** sinon). `platform_admin` et `verifier` sont des rôles **composites** qui incluent `mfa_required` ; `establishment_admin` étant un rôle d'établissement porté par le claim, `mfa_required` lui est attribué directement (D6, utilisateur `pro-estab-admin`).
- **Utilisateurs de développement** (mots de passe de développement : `e2e-dev-password`, `recette-dev-password`, `pro-dev-password`) : patient `+2250700000000` (`patient_id` `bbbbbbbb-…`) ; `e2e-admin` (rôle hérité `admin`), `recette-user` (aucun rôle hérité : il remplace l'utilisateur sans droits, le rôle `user` disparaissant), `pro-multi` (praticien dans l'établissement `11111111-…` et secrétaire dans `22222222-…`), `pro-estab-admin`, `platform-admin`, `platform-verifier`, `platform-support`.

### Step 2 : image, compose, E2E, claims et TOTP

- `docker/keycloak/Dockerfile` : construction Maven par le wrapper (image `eclipse-temurin:21-jdk` épinglée par empreinte) puis image Keycloak 25.0 épinglée avec le JAR dans `/opt/keycloak/providers` et `kc.sh build` ; `.dockerignore` : `**/target`. `docker-compose.yml` : service `keycloak` construit depuis ce Dockerfile, import des deux realms, `KC_SPI_SMS_SENDER_PROVIDER=simulator`, healthcheck sur `/realms/professionals`. `docker-compose.full.yml` : émetteur par défaut `…/realms/professionals` (voir écart 1) ; le back-office reçoit `DASHBOARD_KEYCLOAK_REALM=professionals` et le client `healthy-backoffice` (idem `environment*.ts` et `40-env.sh`).
- `Healthy.E2E` : jeton obtenu sur `professionals` par le client `healthy-e2e` (*password grant*, utilisateur `e2e-admin`) ; `README` mis à jour.
- Tests d'intégration ajoutés (`RealmClaimsIT`, CT-11-009 et CT-11-015) : jeton d'un professionnel de deux établissements (claims `establishments`, `professional_id`, audience, rôles), `platform_roles` d'un administrateur de la plateforme (contient `platform_admin`), flux par mot de passe **refusé** sur `healthy-backoffice`, jeton patient par OTP (`patient_id`, audience), **modification des attributs par l'API de compte sans effet** (statut 204 ou 400, valeurs inchangées), TOTP exigé pour `platform_admin`, `verifier` et `establishment_admin`, non exigé pour un professionnel ordinaire.

### Step 3 : CI

`.github/workflows/ci.yml` : job `keycloak` (Ubuntu, JDK 21 préinstallé, cache `~/.m2`, `./mvnw -B verify`, rapports en artefact) ; le job `e2e` construit déjà la pile complète, donc l'image avec le fournisseur et les deux realms. `.github/dependabot.yml` : entrée `maven` (les artefacts `org.keycloak:*` sont **ignorés** : la version suit l'image, voir le README). **Non exécuté ici** (CI) : le job `keycloak` et la construction de l'image par la CI.

### Step 4 : validations

| Commande | Résultat |
| --- | --- |
| `./mvnw -B verify` (WSL) | voir Task 3 : 34 + 14 tests verts |
| `docker compose -p hy-it11 -f docker-compose.yml -f docker-compose.full.yml up -d --build` (WSL, `POSTGRES_PORT=5442`, `REDIS_PORT=6390`) | pile complète démarrée, `GET /health` de la Gateway : 200, tous les services `Healthy` |
| `dotnet test Healthy.E2E/Healthy.E2E.slnx` (WSL, `COMPOSE_PROJECT_NAME=hy-it11`) | **23 tests verts** avec le realm `professionals` (les deux tests de résilience pilotent `docker compose` et exigent le nom de projet) |
| `npx ng test backoffice --watch=false` (Windows) | 176 tests verts (inchangé) |

Pile arrêtée ensuite (`down -v`, projet `hy-it11` seulement) ; conteneurs de l'utilisateur non touchés (`oceean_db`, `redis-extranet`, `OranoDb`, `docker-my-rock-db-1` toujours `Up`). Premier essai de pile : échec de construction de l'image du back-office parce que la copie rsync excluait `Healthy.DesignSystem/dist` (le motif `--exclude dist` est trop large : utiliser `--exclude /Healthy.Web/dist`, corrigé dans le README et le cahier).

### Écarts et points d'attention (Task 4)

1. **Un seul émetteur dans les services à ce point d'arrêt** : le plan liste « émetteurs des deux realms » pour `docker-compose.full.yml`, mais le code ne valide qu'un émetteur avant la Task 5 (D7) ; l'`Authority` par défaut est donc `realms/professionals`, le realm `patients` sera ajouté avec les deux schémas JWT à la Task 5.
2. ~~E2E sur `healthy-backoffice`~~ : remplacé par le client dédié `healthy-e2e` (décision du 07/12/2026).
3. **`recette-user`** n'a plus le rôle `user` (supprimé) : il garde un compte sans rôle hérité.
4. **Navigateur** : la connexion manuelle au back-office, à `patient-web` et à `pro-portal` n'est pas constatée à ce point d'arrêt (`patient-web` et `pro-portal` n'ont pas encore d'authentification, Task 8 ; le back-office est couvert par l'E2E, mais pas par une session de navigateur).
5. Les URL fictives `…/realms/healthy` des tests .NET (Gateway, Billing, Shared) sont inchangées : ce sont des valeurs sans effet (Task 5).
6. Le job `keycloak` doit être ajouté aux checks obligatoires de `develop` par l'utilisateur après la fusion (D15). L'image Keycloak du dépôt n'est pas ajoutée à `images.yml` (non demandé).
7. Documentation générale (`README.md`, `CLAUDE.md`, `docs/SECURITE.md`, `docs/RUNBOOKS.md`, `docs/FRONTEND_ARCHITECTURE.md`, `environnement-recette-locale.md`) : **inchangée à ce point d'arrêt** (Task 11) ; ils mentionnent encore le realm `healthy`.

## Corrections du point d'arrêt 1 (décisions de l'utilisateur du 07/12/2026)

1. **`PlatformRolesMapper` retiré** (classe, `PlatformRoles`, test `PlatformRolesTest`, enregistrement `META-INF/services/org.keycloak.protocol.ProtocolMapper`, ligne du README). `platform_roles` vient du mapper standard `oidc-usermodel-realm-role-mapper` (claim `platform_roles`, multivalué, jeton d'accès) : le claim porte **tous** les rôles du realm ; le filtrage sur `platform_admin`, `verifier`, `support`, `moderator` se fait côté services (Task 5, non implémenté ici). **Adaptation de `RealmClaimsIT`** : le test de `platform_roles` vérifie seulement que le claim est présent et contient `platform_admin` pour l'administrateur de la plateforme ; il ne vérifie plus l'absence des autres rôles ni la taille du claim, car le mapper standard ne filtre pas ; l'assertion « aucun rôle de plateforme » du test du professionnel à deux établissements est retirée pour la même raison. Aucune assertion n'est affaiblie au-delà de ce que le nouveau comportement impose (le filtrage sera testé à la Task 5).
2. **Client `healthy-e2e`** (public, `directAccessGrantsEnabled`, standard flow désactivé, mapper d'audience `healthy-api`) : seul client autorisé au flux par mot de passe. `healthy-backoffice` n'a plus que le code d'autorisation avec PKCE. `Healthy.E2E` (fixture, `appsettings.E2E.json`, README) et `RealmClaimsIT` (jetons par mot de passe) utilisent `healthy-e2e` ; nouveau test `Given_BackOfficeClient_When_PasswordGrantAttempted_Then_Refused`. CT-11-009 et CT-11-014 : cahier inchangé sur le fond (le CT-11-014 reste « E2E + navigateur »).

**Revalidation après corrections** (07/12/2026) : `./mvnw -B test` (Windows) 31 tests verts ; `./mvnw -B clean verify` (WSL, copie resynchronisée) BUILD SUCCESS, 31 unitaires + 15 d'intégration (`RealmClaimsIT` 9, `SmsOtpFlowIT` 6) ; pile complète `hy-it11` puis `dotnet test Healthy.E2E/Healthy.E2E.slnx` : 23 tests verts avec `healthy-e2e` ; pile arrêtée (`down -v`, projet `hy-it11`), conteneurs de l'utilisateur intacts. Deux incidents de revalidation : (a) la copie WSL gardait un `target/` périmé (rsync exclut `target`, `--delete` ne le nettoie pas) avec l'enregistrement du mapper retiré : Keycloak sortait en code 1 au `ServiceLoader` ; **utiliser `./mvnw -B clean verify` sous WSL** ; (b) `healthy-e2e` doit porter les mêmes mappers de claims que les autres clients `professionals` (premier essai : claims absents).

## Avancement Task 5 : validation des jetons des deux realms, identité de développement (D7, D16)

Livré (tests rouges d'abord : les tests de `Healthy.Shared.Infrastructure.Tests/Authentication/` ne compilaient pas puis échouaient avant le code) :

- **Deux schémas JWT Bearer** (`AuthenticationServiceExtensions.AddKeycloakJwtAuthentication`, signature inchangée) : `Patients` et `Professionals`, un par émetteur configuré (`Authentication:Realms:Patients:Authority`, `Authentication:Realms:Professionals:Authority`), audience commune `Authentication:Audience` (obligatoire dès qu'un émetteur est renseigné, AN-07-09), derrière un schéma de politique nommé `Bearer` dont le `ForwardDefaultSelector` lit `iss` du jeton (sans validation) et choisit le schéma de l'émetteur correspondant ; jeton absent, illisible ou d'un émetteur inconnu : confié au premier schéma configuré, qui le refuse. Un seul émetteur configuré : un seul schéma. Garde d'environnement inchangée : hors `Development`, aucun émetteur fait échouer le démarrage (message : « At least one token issuer is required outside Development… ») ; sans émetteur en `Development`, schéma `Development`.
- **`ICurrentUser`** (`Healthy.Shared.Application.Identity`) et **`CurrentUser`** (Infrastructure, `IHttpContextAccessor` + `IEstablishmentContext`) : `IsAuthenticated`, `Subject` (`sub` ou `NameIdentifier`), `PatientId`, `ProfessionalId`, `RealmRoles`, `PlatformRoles` (filtré), `ActiveEstablishmentRoles`. Enregistré par `AddHealthyAuthorizationPolicies` (donc par les 7 API et la Gateway).
- **`KeycloakRoleClaimsTransformation`** : lecture des rôles inchangée ; ne retient dans `platform_roles` que `platform_admin`, `verifier`, `support`, `moderator` (D5 : le claim porte tous les rôles du realm, aucun mapper Java) et ajoute ces rôles retenus aux claims de rôle ; idempotente. `patient_id`, `professional_id` et `establishments` sont lus tels quels depuis le jeton (`EstablishmentClaims.GetProfessionalId`, `GetRoles`, `ParseMemberships`).
- **Identité de développement (D16)** : `Authentication:Development:PatientId`, `ProfessionalId` (UUID, démarrage en échec sinon) et `Establishments` au format JSON du claim (`[{"id":"…","roles":["secretary"]}]`) ou à l'ancien format (UUID séparés par des virgules, sans rôle) ; `ParseEstablishments` renvoie maintenant des `EstablishmentMembership` (identifiant et rôles).
- **Constantes de rôles** (`Roles`) : `Patient`, `Professional`, `PlatformAdmin`, `Verifier`, `Support`, `Moderator`, `Practitioner`, `Replacement`, `Secretary`, `Reception`, `EstablishmentBilling`, `EstablishmentAdmin` et l'ensemble `PlatformRoles`.
- **Configuration** : `appsettings.json` des 7 API et de la Gateway (clés `Authentication:Realms:*:Authority` vides à la place de `Authentication:Authority`) ; `docker-compose.full.yml` : les services valident les **deux** émetteurs (`HEALTHY_AUTH_AUTHORITY` pour `professionals`, nouvelle variable `HEALTHY_AUTH_AUTHORITY_PATIENTS` pour `patients`). `Healthy.E2E/README.md` : le mode Development exige maintenant les deux variables vides.
- **Tests** : `MultiRealmAuthenticationTests` (jeton signé par chaque émetteur accepté avec des clés RSA locales sans réseau ; émetteur inconnu, autre audience, jeton forgé avec un émetteur annoncé mais la clé de l'autre realm, jeton illisible : refusés ; hors `Development` sans émetteur : exception ; `platform_roles` filtré), `CurrentUserTests`, `KeycloakRoleClaimsTransformationTests`, `DevelopmentIdentityTests`, `Healthy.Gateway.Tests/Authentication/GatewayTwoRealmsTests` (CT-11-010 côté Gateway).

**Adaptations de tests existants** (aucun supprimé ni affaibli ; la clé de configuration et le message changent, les assertions de fond sont conservées) :

1. `AuthenticationServiceExtensionsTests` : clé `Authentication:Authority` → `Authentication:Realms:Professionals:Authority` ; messages attendus « At least one token issuer is required outside Development » et « Authentication:Audience is required when a token issuer is set » ; le test de validation du jeton (REV-08-001) lit les options du schéma `Professionals` (le schéma `Bearer` est désormais un schéma de politique sans options JWT). Mêmes assertions (audience, émetteur, durée de vie validés).
2. `EstablishmentClaimsTests` (`Given_CommaSeparatedUuids_When_ParsingEstablishments_Then_ReturnsThem`) : `ParseEstablishments` renvoie des appartenances ; l'assertion compare les `Id` et ajoute que les rôles sont vides.
3. Tests de la Gateway (`GatewayAuthenticationTests`, `ContractCoverageTests`, `EstablishmentHeaderMiddlewareTests`, `GatewayHealthEndpointsTests`, `CorrelationIdForwardingTests`, `StatusCodeProblemDetailsTests`), de `Healthy.Shared.Web.Tests` (`ApiDefaultsExtensionsTests`, `StatusCodeProblemDetailsTests`), `ContractCoverageHost` (Shared.Testing) et de Billing (`AuthorizationModeTests`, `TestAuthenticationKitTests`, tests d'intégration non rejoués ici) : clé de configuration renommée, message de démarrage adapté. Aucune assertion modifiée sur le fond.

Écarts et points d'attention (Task 5) :

1. **Clé `Authentication:Authority` supprimée** (pas d'alias) : D7 nomme les deux clés `Realms:*`. Toute surcharge d'environnement ou de déploiement de l'ancienne clé est ignorée ; à repasser dans `docs/RUNBOOKS.md`, `README.md` et `docs/SECURITE.md` (Task 11, qui mentionnent encore `Authentication:Authority`).
2. **Sélection par `iss` : égalité exacte avec l'`Authority` configurée** (barre finale ignorée, casse ignorée). Un Keycloak dont l'émetteur annoncé diffère de l'`Authority` (nom d'hôte interne contre public) serait refusé comme il l'était déjà par la validation de l'émetteur (D24 : hôte unique).
3. **`healthy.slnx` ne contient que les API** : `dotnet test healthy.slnx --filter …` (commande du plan) ne lance aucun test. Les tests sont exécutés par solution de service (voir « Validations » plus bas).

## Avancement Task 6 : politiques POL-1xx et `IAccessGuard` (D8, D9)

Livré (tests rouges d'abord : `PolicyCatalogueTests` et `AccessGuardTests` ne compilaient pas avant le code) :

- **`Policies`** : une constante par politique du catalogue (sécurité § 4), **valeur = identifiant** (`Policies.PatientSelf = "POL-120"`), à côté des six politiques héritées, inchangées. Les 25 `x-policy` de `openapi.yaml` ont tous une constante (test `Given_RealContract_When_ReadingPolicies_…` : aucun `x-policy` absent du catalogue, aucune opération sans `x-policy`).
- **`Roles`** : rôles des deux realms et rôles d'établissement (voir Task 5).
- **Exigences** : `EstablishmentRoleRequirement(params string[] roles)` + `EstablishmentRoleHandler` (rôle lu dans le claim `establishments` pour l'établissement actif de `IEstablishmentContext`) ; `AnyOfRequirement` + `AnyOfHandler` pour POL-150, 151, 152 et 161 (alternatives limitées aux rôles de realm et aux rôles d'établissement, vérifié à la construction). POL-100 et POL-101 acceptent l'anonyme (assertion vraie ; le filtre de signature de POL-101 arrive à l'itération 17) ; POL-102 : utilisateur authentifié ; POL-110, 120, 140, 160, 190 à 193 : rôles de realm (`RequireRole`).
- **Enregistrement** : dans `AddHealthyAuthorizationPolicies` (tous les modes d'authentification), avec `ICurrentUser`, `IAccessGuard` (scoped) et `IGuardianshipReader` (`NoGuardianshipReader` par défaut, aucune délégation jusqu'à l'itération 13).
- **`IAccessGuard`** (`Healthy.Shared.Application.Identity`) : `IsSelf`, `IsSelfProfessional`, `IsSelfOrGuardianAsync`, `IsActiveEstablishment`, chacune renvoyant un `Result` ; l'échec est `AccessGuardErrors.OutOfScope` (`access.out_of_scope`, catégorie `NotFound` : le handler répond 404). Un utilisateur anonyme n'a aucune portée.
- **Règle d'architecture 11.A.1** (`AuthorizationRules.AccessGuardIsUsedOnlyByApplicationHandlers`, Shared.Testing) : `IAccessGuard` n'est utilisé que par des types `*Handler` de la couche Application (constructeurs, champs, propriétés, signatures, par réflexion). Prouvée par des types fautifs (`Healthy.Shared.ArchitectureTests`, `AuthorizationRulesTests`), appliquée à Shared et ajoutée à l'`ArchitectureTests` des 7 services (un test chacun).
- **Tests** : matrice rôles de realm et rôles d'établissement pour chacune des 25 politiques (accordé ; rôle détenu dans un autre établissement seulement : refusé ; sans établissement actif : refusé ; anonyme : `Challenge` (401) sauf POL-100 et 101 ; utilisateur sans rôle : `Forbid` (403) sauf POL-102) via `IPolicyEvaluator` ; `IAccessGuard` : chaque condition accordée et refusée (CT-11-011, CT-11-012).

Écarts et points d'attention (Task 6) :

1. **`IsSelfOrGuardianAsync`** (suffixe `Async`) : D9 nomme `IsSelfOrGuardian(patientId)` ; la délégation étant lue par un port potentiellement distant (service Patient), la méthode est asynchrone ; les trois autres restent synchrones.
2. **Conditions `care-relationship` et `own-agenda`** : non livrées (itérations 15 et 16, D9). Les politiques POL-141, 153, 154, 156 ne portent que leur exigence de rôle d'établissement ; l'ABAC `own-agenda` sera appelé dans les handlers.
3. **POL-130, POL-151 (ABAC)** : « patient lié à l'établissement par un rendez-vous » est une condition de ressource (`care-relationship` / rendez-vous), hors de la politique.
4. Aucune politique du catalogue ne s'est révélée intraduisible en exigence : toutes les colonnes « Rôles acceptés » sont réalisées.

## Avancement Task 7 : égalité entre la politique d'une route et son `x-policy` (D10)

Livré (tests rouges d'abord : `PolicyCoverageTests` ne compilait pas, puis les cas échouaient) :

- **`OpenApiContractCoverage.VerifyPolicies`** (Shared.Testing) : pour chaque route exposée du service présente au contrat (`x-service`) et hors `legacy-endpoints.txt`, la politique de l'action (`IAuthorizeData`, contrôleur et action confondus, API minimale comprise) doit être **exactement** son `x-policy` ; sinon l'écart nomme la route, la politique trouvée et la politique attendue. POL-100 et POL-101 exigent en plus `[AllowAnonymous]` ; toute autre politique refuse `[AllowAnonymous]` (il contournerait la politique). Les routes d'une API de test sont prouvées par une fixture (contrôleurs de premier niveau, car ASP.NET Core ne découvre pas un contrôleur imbriqué, et API minimale) : politique égale, autre politique, absente, `[Authorize]` sans politique, politique héritée, POL-100 sans `[AllowAnonymous]`, `[AllowAnonymous]` sans politique, `[AllowAnonymous]` sur route protégée, route du `legacy-endpoints.txt`, route d'un autre service.
- **Interprétation de D10** : « POL-100 : `[AllowAnonymous]` et politique `POL-100` » est lu comme : `[AllowAnonymous]` obligatoire (POL-100 et POL-101) et, si l'action déclare une politique, elle doit être `POL-100` (resp. `POL-101`) ; l'attribut `[Authorize(Policy = …)]` y est facultatif car l'analyseur ASP0026 signale un `[Authorize]` neutralisé par `[AllowAnonymous]` (variante littérale essayée puis écartée pour cette raison). À confirmer par l'utilisateur.
- **Branchement** : `ContractCoverageHost.Verify(service, legacyCeiling, legacyPoliciesCeiling = 0)` ajoute les écarts de politique à ceux de la couverture, donc les `ContractCoverageTests` des 7 services en bénéficient sans autre changement ; `Healthy.Gateway.Tests` appelle `VerifyPolicies` (routes du proxy YARP exclues).
- **Décision de l'utilisateur du 07/12/2026 : `Contract/legacy-policies.txt`.** Premier passage : la vérification stricte a fait échouer 4 projets (Patient, Appointment, Billing, Notification) : 11 routes sont **au contrat** (donc ne sont pas dans `legacy-endpoints.txt`) mais encore servies par les contrôleurs hérités sous une politique héritée. Elles sont inscrites dans une seconde liste figée par projet, `Contract/legacy-policies.txt` (même syntaxe que `legacy-endpoints.txt`, en-tête en français) : la route reste soumise à la couverture du contrat mais échappe à l'égalité de politique jusqu'à sa migration. La liste ne fait que décroître : plafond écrit en constante dans le test du service (`LegacyPoliciesCeiling`, comme `LegacyEndpointCeiling`) ; liste triée sans doublon ; **une entrée qui ne correspond plus à une route exposée et présente au contrat fait échouer le test** (entrée morte). Le fichier est copié dans le dossier de sortie du projet de tests (`csproj`) ; absent, la liste est vide (Staff, Inventory, MedicalRecords, Gateway : aucune route en écart).

| Service | Route | `operationId` | `x-policy` | Politique héritée appliquée |
| --- | --- | --- | --- | --- |
| Patient | `GET /api/patients` | `searchEstablishmentPatients` | POL-130 | `RequireReceptionistOrAbove` |
| Patient | `GET /api/patients/{}` | `getEstablishmentPatient` | POL-130 | `RequireReceptionistOrAbove` |
| Patient | `POST /api/patients` | `registerPatientForEstablishment` | POL-131 | `RequireReceptionistOrAbove` |
| Appointment | `GET /api/appointments/{}` | `getAppointment` | POL-151 | `RequireReceptionistOrAbove` |
| Appointment | `POST /api/appointments` | `bookAppointment` | POL-150 | `RequireReceptionistOrAbove` |
| Appointment | `POST /api/appointments/{}/cancel` | `cancelAppointment` | POL-152 | `RequireReceptionistOrAbove` |
| Appointment | `POST /api/appointments/{}/complete` | `completeAppointment` | POL-156 | `RequireReceptionistOrAbove` |
| Appointment | `POST /api/appointments/{}/no-show` | `markNoShow` | POL-156 | `RequireReceptionistOrAbove` |
| Billing | `GET /api/invoices` | `listInvoices` | POL-170 | `RequireBillingStaff` |
| Notification | `GET /api/notifications` | `listMyNotifications` | POL-102 | `RequireStaffMember` |
| Notification | `PATCH /api/notifications/{}/read` | `markNotificationRead` | POL-102 | `RequireStaffMember` |

Plafonds : Patient 3, Appointment 5, Billing 1, Notification 2.

- **Mutation (CT-11-013)** : voir « Mutation » ci-dessous.

Écarts et points d'attention (Task 7) :

1. La commande du plan `dotnet test healthy.slnx --filter "FullyQualifiedName~ContractCoverage"` **ne lance aucun test** : `healthy.slnx` ne référence que les projets d'API. La vérification a été faite par solution de service (`Healthy.<Service>.slnx`).
2. Le plafond de `legacy-policies.txt` est un paramètre de `ContractCoverageHost.Verify` (valeur par défaut 0).
3. `legacy-policies.txt` est lu avec `ReadLegacyEndpoints` (mêmes commentaires `#`).

### Mutation de CT-11-013 (07/12/2026)

Dans la fixture (`PolicyFixtureControllers.cs`, `GoodController.PatientSelf`), `Policies.PatientSelf` (POL-120, égal au `x-policy`) a été remplacé par `Policies.ManageEstablishment` (POL-111) : `PolicyCoverageTests` passe de 20 verts à **3 rouges** (`Given_ActionsWithThePolicyOfTheContract_When_Verified_Then_NoFailure` et deux cas d'entrée de `legacy-policies.txt` qui s'appuient sur la même route). Mutation retirée (fichier restauré) : 20 verts.

### Correctif : sélection du schéma par le chemin de l'émetteur (pile Docker, D24)

**Constat** (passe E2E du point d'arrêt 2 : 17 échecs sur 23) : dans `docker-compose.full.yml`, `Authority` est l'URL interne (`http://keycloak:8080/realms/professionals`) alors que les jetons portent `iss = http://localhost:8080/realms/professionals` (`KC_HOSTNAME`, D24 de l'itération 10). Le `JwtBearer` valide l'émetteur d'après les métadonnées de découverte (qui annoncent `localhost:8080`), donc cela fonctionnait ; mon sélecteur comparait `iss` à la chaîne `Authority`, ne trouvait rien et confiait le jeton au premier schéma, qui le refusait. Les tests unitaires ne le voyaient pas : ils utilisaient `Authority == iss` (point d'attention 2 de la Task 5, qui l'avait pressenti sans le tester).

**Correction** (test rouge d'abord : `PublicIssuerAuthenticationTests`, cas professionals rouge) : le sélecteur compare le **chemin** de `iss` à celui de l'`Authority` (`/realms/<nom>`, barre finale et casse ignorées), sans tenir compte de l'hôte ni du port. Il ne fait que router ; la validation reste stricte dans le schéma choisi (émetteur issu des métadonnées, signature par les clés du realm, audience, durée). `iss` inconnu, non URL ou illisible : comportement inchangé (premier schéma, qui refuse). Tests : jeton `professionals` et jeton `patients` à émetteur public acceptés par leur schéma (`Ticket.AuthenticationScheme`) ; chemin de `patients` signé par une autre clé : refusé ; chemin connu mais hôte inattendu (`evil.test`) : refusé par la validation d'émetteur des métadonnées ; chemin inconnu : refusé.

**Raison du choix** plutôt qu'une clé `Issuer` supplémentaire : aucune configuration ajoutée (une clé de plus par realm et par déploiement, à tenir synchrone avec Keycloak), l'émetteur reste validé par les métadonnées comme avant ; le routage par chemin ne peut pas accorder d'accès, il ne choisit que les clés de vérification. Pas de test supplémentaire côté Gateway : elle utilise le même code (`GatewayTwoRealmsTests` couvre l'égalité `Authority == iss`).

## Avancement Task 8 : connexion des applications web et sélecteur d'établissement (D11)

Livré (tests rouges d'abord : les specs ne compilaient pas avant le code) :

- **`AuthService`** (`shared/auth`) : signal `establishments` (claim `establishments` du jeton, forme D5 `[{"id","roles"}]`, tableau ou chaîne JSON ; entrées sans identifiant et doublons ignorés), lu à l'initialisation et au rafraîchissement du jeton ; création du client Keycloak isolée dans `createKeycloak(config)` (remplaçable en test : le constructeur réel redirige le navigateur). `parseEstablishmentsClaim` exportée. Configuration par application : `AUTH_CONFIG` fourni par `environment.keycloak` (`patient-web` : realm `patients`, client `healthy-patient-web` ; `pro-portal` : `professionals`, `healthy-pro-web` ; back-office : `professionals`, `healthy-backoffice`, déjà en place). `environment.development.ts` active Keycloak (`http://localhost:8080`) ; `environment.ts` (production) le désactive par défaut et lit `window.__env.keycloak` (comme le back-office).
- **`AccountMenuComponent`** (`app-account-menu`, `shared/auth`) : nom de l'utilisateur et déconnexion, ou bouton de connexion ; rien quand Keycloak est désactivé.
- **Sélecteur** (`EstablishmentSelectorComponent`, `app-establishment-selector`, `shared/establishment`) : rien sans établissement, établissement affiché sans choix s'il est seul, liste (avec choix vide et rôles de chaque établissement) sinon ; le choix passe par `ActiveEstablishmentService.set`, d'où l'en-tête `X-Establishment-Id` (CT-11-008 : test de bascule de bout en bout avec `establishmentInterceptor`). `ActiveEstablishmentService.reconcile` : aucun établissement, aucun choix ; un seul, choisi automatiquement ; plusieurs, choix mémorisé conservé s'il en fait partie, sinon effacé. `initEstablishmentContext(auth, active)` l'applique après `initKeycloak()` (initialiseur de `pro-portal`) ; sans Keycloak, l'établissement préchoisi est conservé.
- **`patient-web`** : initialisation Keycloak, intercepteur Bearer (`authBearerInterceptor`, pas d'`establishmentInterceptor`, D10), garde `authGuard` sur la coque, menu de compte dans l'en-tête, bloc « Compte créé, profil à compléter » (D17) sur l'accueil quand une session est ouverte (clés `home.pendingTitle` et `home.pendingText`, `fr` et `en`). **`pro-portal`** : idem, plus le sélecteur dans la coque et le contexte d'établissement.
- **Messages** : `errors.establishment.not_member` existait déjà dans le dictionnaire partagé et dans les ressources du mobile (itération 10) ; tests ajoutés (traduction `fr` et `en` dans `shared-translations.spec.ts`). Nouvelles clés partagées `auth.*` et `establishmentSelector.*` (`fr` et `en`, test de parité) ; aucune clé `errors.*` ajoutée, donc aucune modification de `Healthy.Mobile.Core`.

Validations (Windows, 07/12/2026) :

| Commande | Résultat |
| --- | --- |
| `npx ng test shared --watch=false --coverage` | 23 fichiers, 182 tests verts ; lignes 99,24 %, branches 93,37 % |
| `npx ng test backoffice --watch=false --coverage` | 17 fichiers, 176 tests verts ; lignes 87,7 %, branches 75,36 % |
| `npx ng test patient-web --watch=false --coverage` | 6 fichiers, 16 tests verts ; lignes 92,3 %, branches 100 % |
| `npx ng test pro-portal --watch=false --coverage` | 5 fichiers, 15 tests verts ; lignes 92,85 %, branches 100 % |
| `npx ng lint` | vert (quatre projets) |
| `npx ng build` (production puis `--configuration development`) des trois applications | vert |
| `check-hardcoded-colors.sh`, `check-web-favicon.sh` | verts |
| `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` | 41 verts |

**Seuils de couverture** (`Healthy.Web/angular.json`, cliquet) : `patient-web` et `pro-portal` lignes 91 → **92** (branches 100 inchangé) ; `shared` lignes 93 → **99**, branches 90 → **93** ; back-office inchangé (87 / 75). Les seuils web sont dans `angular.json` et non dans `.github/coverage-thresholds.json` (réservé au backend et à Mobile.Core).

Écarts et points d'attention (Task 8) :

1. **Préfixe `app-`** des sélecteurs de composants de `shared` (règle ESLint de la bibliothèque) : `app-account-menu` et `app-establishment-selector` (et non `hy-`).
2. **Libellé du sélecteur** : le claim ne porte que l'identifiant et les rôles de l'établissement (pas de nom) ; la liste affiche donc l'identifiant suivi des rôles. Un libellé lisible viendra avec l'annuaire des établissements (itération 12).
3. **Aucun établissement choisi avec plusieurs appartenances** tant que l'utilisateur n'a pas choisi : pas de choix par défaut (D11 ne le prévoit pas) ; les appels partent sans `X-Establishment-Id`.
4. **Page « profil à compléter »** : bloc de l'accueil de `patient-web` (visible une fois connecté) et non route dédiée : la page définitive est l'écran de l'itération 13 (D17).
5. **Les specs existantes** des coques et des routes de `patient-web` et `pro-portal` fournissent désormais `AUTH_CONFIG` (Keycloak désactivé) : seule la mise en place change, aucune assertion n'est modifiée ni supprimée.
6. Le jeton rafraîchi ne relance pas `initEstablishmentContext` : un changement d'appartenance en cours de session n'est pris en compte qu'au rechargement (les appartenances seront alimentées par Staff à l'itération 12).

## Avancement Task 9 : pile complète avec les nouveaux realms (D1, D7, D11)

Livré (`Healthy.E2E/`) :

- **`IdentityE2ETests`** (3 cas, mode Keycloak exigé) : (1) **CT-11-007** : `GET /api/patients` avec un vrai jeton `professionals` de `pro-multi` (client `healthy-e2e`, claim `establishments` de deux établissements) et `X-Establishment-Id` hors du claim : `403` problem+json de code `establishment.not_member` ; (2) même jeton avec un établissement du claim : ni `401`, ni `400`, ni `establishment.not_member` ; (3) **jeton patient par le flux OTP** : `PatientOtpLogin` joue par HTTP le flux d'autorisation du realm `patients` (client `healthy-patient-web`, PKCE, numéro fictif aléatoire `+225` et 10 chiffres, code lu par `GET /realms/patients/sms-simulator/messages?phone=…`, échange du code), même mécanique que `SmsOtpFlowIT` ; le jeton obtenu est accepté par la Gateway (`403` : authentifié, mais la route héritée exige un rôle de personnel ; le même jeton altéré donne `401`).
- **`GatewayE2EFixture`** : `RequestProfessionalTokenAsync(username, password)` (le jeton de `e2e-admin` en dépend) et `KeycloakBaseUrl` (`E2E:KeycloakBaseUrl`).
- Aucun test E2E existant modifié.

Passe sous WSL (07/12/2026, copie `~/hs-it11`, projet compose `hy-it11`, `POSTGRES_PORT=5442`, `REDIS_PORT=6390`, SDK `~/.dotnet`) : `docker compose -p hy-it11 -f docker-compose.yml -f docker-compose.full.yml up -d --build --wait` (Gateway `/health` 200) puis `dotnet test Healthy.E2E/Healthy.E2E.slnx` : **26 tests verts sur 26** (23 existants + 3 nouveaux, 1 min 1 s). Pile arrêtée (`down -v`, projet `hy-it11` seulement) ; les conteneurs étrangers (`docker-my-rock-db-1`, `oceean_db`, `redis-extranet`, `OranoDb`) n'ont pas été touchés.

**Constat navigateur : à faire par l'utilisateur.** L'agent n'a pas de navigateur : la connexion au back-office, à `patient-web` (code lu par le simulateur) et à `pro-portal` (bascule d'établissement) n'est pas constatée. Pas-à-pas dans [recette/iteration-11.md](../recette/iteration-11.md) (« CT-11-008 et CT-11-014 : connexion web »).

Écarts et points d'attention (Task 9) :

1. Le cas patient attend `403` sur `/api/patients` : aucune route du contrat n'est encore servie sous une politique de patient (POL-120 arrive avec les routes de l'itération 13) ; la preuve est la distinction `401` (jeton refusé) / `403` (jeton accepté, rôle insuffisant).
2. Les cas d'identité lèvent une exception en mode `Development` (pas de jeton Keycloak) : la CI et la passe sous WSL utilisent le mode Keycloak.
3. Chaque exécution crée un compte `patients` (numéro aléatoire) : sans effet sur une pile éphémère ; sur une pile de développement durable, les comptes s'accumulent (limite de 5 envois par heure par numéro, donc pas de collision).
