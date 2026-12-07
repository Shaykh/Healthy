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
