# Healthy.Keycloak

Extension Keycloak de Seneya : seule partie en Java du dépôt (guide de conception A.13, DAT § 4). Elle contient le fournisseur `healthy-keycloak-sms-otp` (OTP SMS des patients, thèmes de connexion, proposition de clé d'accès des professionnels) ; les realms et l'image sont dans [docker/keycloak/](../docker/keycloak/).

## Contenu de `healthy-keycloak-sms-otp/`

| Élément | Rôle |
| --- | --- |
| `SmsOtpAuthenticator` (id `healthy-sms-otp`) | Flux `browser` du realm `patients` : saisie du numéro (RG-001 : `+225` suivi de 10 chiffres, normalisé en E.164), envoi du code, saisie du code. Le compte est **créé après la vérification** du code (nom d'utilisateur = numéro, rôle `patient`) ; un numéro déjà inscrit est simplement connecté |
| `OtpService`, `OtpPolicy` | Règles de RG-002 : code à 6 chiffres, 5 minutes, 3 essais (au-delà, nouveau code exigé), 5 envois par heure et par numéro (au-delà, refus d'une heure avec l'heure de nouvel essai). Sans dépendance à Keycloak, testé unitairement |
| `ClientAddressResolver` | Adresse IP du client pour le plafond par adresse (REV-11-011) : `X-Forwarded-For` n'est lu que si le pair TCP est un **proxy de confiance** (adresses ou blocs CIDR), sinon l'en-tête est ignoré (un client le forgerait) ; dans une chaîne, la première entrée non fiable en partant de la droite. Aucune résolution DNS |
| `KeycloakOtpStateStore` | Compteurs et empreintes des codes dans le `SingleUseObjectProvider` de Keycloak (partagé entre les nœuds, durée de vie bornée). Le code n'est jamais stocké en clair ni journalisé ; l'empreinte SHA-256 sans sel d'un code à 6 chiffres **n'est pas une protection** (retrouvable en une fraction de seconde par qui lit l'entrée) : seules la durée de vie de 5 minutes et le stockage interne protègent. La vérification retire l'entrée de façon atomique (`take`) : 3 essais au plus, même en parallèle |
| SPI `sms-sender` (`SmsSender`, `SmsSenderProvider`) | Port d'envoi de SMS, choisi par `--spi-sms-sender-provider=<id>` (variable `KC_SPI_SMS_SENDER__PROVIDER`). Seul **`simulator`** est livré (D4), **inactif par défaut** : il n'est enregistré qu'avec `--spi-sms-sender-simulator-enabled=true` (variable `KC_SPI_SMS_SENDER__SIMULATOR__ENABLED`, REV-11-001) ; l'adaptateur HTTP de l'agrégateur arrivera avec son contrat (avant la recette de l'itération 13) |
| `SmsSimulatorResource` | `GET /realms/patients/sms-simulator/messages?phone=%2B2250700000001` : derniers messages du numéro, du plus ancien au plus récent. N'est enregistrée que si le simulateur est explicitement activé (`KC_SPI_SMS_SENDER__SIMULATOR__ENABLED=true`) : sinon `404`. **Développement, CI et recette uniquement** (aucune authentification) |
| Thème de connexion `seneya` | Gabarits FreeMarker `sms-phone.ftl` et `sms-code.ftl`, messages `fr` et `en` ; hérite du thème `keycloak` (realm `patients`) |
| Thème de connexion `seneya-pro` (itération 16, D15) | Realm `professionals`, hérite de `keycloak.v2` aux couleurs et polices de la charte : les jetons et les polices sont copiés de `Healthy.DesignSystem` à la construction (`pom.xml`, `Dockerfile`). `login-config-totp.ftl` est une copie du gabarit de Keycloak 26.8.4 qui ajoute, sur écran étroit, le bouton `otpauth://` et la clé de secours : **à recaler à chaque montée de version** |
| `ProposePasskeyAuthenticator` (id `healthy-propose-passkey`) | Dernière étape du flux `pro-browser` : après mot de passe et TOTP, demande l'action `webauthn-register-passwordless` avec bouton « Annuler », une fois par navigateur (cookie `SENEYA_PASSKEY_PROPOSED_<empreinte>`). Il n'accorde rien et réussit toujours |

## Connexion des professionnels : clés d'accès et second facteur (itération 16, D16)

Flux du realm `professionals` (`docker/keycloak/realm-professionals.json`) :

- `pro-browser` : session existante, sinon identifiant et mot de passe **ou** clé d'accès (bouton et saisie assistée de la page de connexion). Puis, **seulement si la connexion n'a pas utilisé de clé d'accès** (condition `conditional-credential` sur les identifiants de *cette* connexion, jamais sur ce que le compte possède) : TOTP obligatoire pour `mfa_required`, demandé sinon quand le compte en a un. Puis la proposition de clé d'accès.
- `pro-reset-credentials` (« mot de passe oublié ») : e-mail, puis le même second facteur que ci-dessus, puis le nouveau mot de passe. Aucune réinitialisation du TOTP, aucun code de récupération.
- Rôle `mfa_required` attribué en cours de session : **Staff** ferme ensuite les sessions du compte (un jeton d'accès déjà émis reste valable 5 minutes au plus). Le realm déclare pour cela l'attribut `mfa_logout_pending`, réservé à l'administration : sans lui (realm importé avant l'itération 16), le rejeu d'une fermeture échouée ne se fait pas.
- Politique sans mot de passe : vérification de l'utilisateur requise, clé résidente, identifiant de partie de confiance `localhost` en développement et `auth.recette.seneya.local` en recette (`deploy/scripts/build-recette-realms.py`).

Retrait d'un TOTP ou d'une clé perdue par le support : [RUNBOOKS](../docs/RUNBOOKS.md), « Téléphone perdu d'un professionnel ».

**Traces** : le realm `professionals` persiste les événements d'**administration** (sans contenu, `adminEventsExpiration` = 157766400 s, soit 5 ans) ; les événements de connexion restent désactivés. Les synchronisations de `healthy-staff-admin` en produisent aussi. La base Keycloak des piles locales et de recette n'étant pas persistante, la durée n'y est pas tenue.

Tests : `ProPasskeyFlowIT` (authentificateur WebAuthn logiciel `SoftwareAuthenticator`, sans navigateur ni dépendance ajoutée), `ResetPasswordMfaIT`, `ProRealmConfigurationIT`, `TotpEnrolmentPageIT`.

## Construire et tester

Maven n'est **pas installé** : on utilise le wrapper versionné (`mvnw`, `mvnw.cmd`, `.mvn/wrapper/`), qui télécharge Maven 3.9.11 dans `~/.m2/wrapper` au premier appel. JDK 21 requis.

```powershell
cd Healthy.Keycloak/healthy-keycloak-sms-otp
./mvnw -v            # vérifie le wrapper
./mvnw -B test       # tests unitaires (JUnit 5), sans Docker
./mvnw -B verify     # + tests d'intégration *IT (Testcontainers : Docker requis, donc WSL sur ce poste)
```

Les tests d'intégration démarrent l'image Keycloak épinglée (propriété `keycloak.image` de la POM), chargent le fournisseur depuis `target/classes`, importent les realms de `docker/keycloak/` et rejouent le flux de connexion par HTTP (`SmsOtpFlowIT`, `RealmClaimsIT`). Sous WSL :

```bash
rsync -a --delete --exclude .git --exclude bin --exclude obj --exclude node_modules --exclude /Healthy.Web/dist --exclude .angular --exclude coverage --exclude target /mnt/c/Cheick/healthy/ ~/hs-it11/
cd ~/hs-it11/Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify
```

## Versions et licences

Le fournisseur est compilé contre **la version exacte de l'image** (`keycloak.version` = 26.8.4, image `quay.io/keycloak/keycloak:26.8.4@sha256:d6fa62cd…`) : l'API des SPI n'est stable qu'à version donnée. La montée de version de Keycloak se fait en une fois (POM, `docker/keycloak/Dockerfile`, `docker-compose.yml`) et est testée par le job CI `keycloak` ; Dependabot ne propose donc pas `org.keycloak:*`.

Dépendances, toutes **hors du JAR livré** (portée `provided` ou `test`) :

| Dépendance | Portée | Licence |
| --- | --- | --- |
| `org.keycloak:keycloak-core`, `-server-spi`, `-server-spi-private`, `-services` 26.8.4 | provided | Apache-2.0 |
| `org.jboss.logging:jboss-logging` | provided | Apache-2.0 |
| `jakarta.ws.rs:jakarta.ws.rs-api` | provided | EPL-2.0 / GPL-2.0 avec exception classpath (fournie par Keycloak) |
| `org.junit.jupiter:junit-jupiter` | test | EPL-2.0 |
| `org.assertj:assertj-core` | test | Apache-2.0 |
| `org.testcontainers:junit-jupiter` | test | MIT |
| `com.github.dasniko:testcontainers-keycloak` | test | Apache-2.0 |
| `com.fasterxml.jackson.core:jackson-databind` | test | Apache-2.0 |

## Utilisateurs de la plateforme

Les clients de ce fournisseur sont les applications du realm `patients` : `patient-web` (navigateur) et l'application Seneya mobile (navigateur du système par `WebAuthenticator`, client `healthy-patient-mobile`, redirection `ci.healthy.seneya.patient://callback`, jeton hors ligne de 90 jours glissants). Lecture du code en développement et révocation d'une session : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md), section « Identité ».

**Limites propres aux realms de développement exportés** (`docker/keycloak/`) : le client `healthy-e2e` (flux par mot de passe, realm `professionals`) **contourne le TOTP obligatoire** (le flux « direct grant » ne demande un OTP qu'à un utilisateur qui en a déjà configuré un) et ne doit exister dans aucun realm hors développement ; le realm `professionals` ne délivre aucun jeton hors ligne (`offline_access` retiré, session de 12 h) et verrouille temporairement un compte après 5 mots de passe erronés.

## Plafonds d'envoi de SMS (REV-11-011)

En plus des 5 envois par heure et par numéro (RG-002), l'authenticator limite le pompage de SMS (coût, abus) par deux plafonds horaires (fenêtre glissante fixe d'une heure, compteurs dans le `SingleUseObjectProvider`, donc partagés entre les nœuds). Le refus réutilise le message de RG-002 (« Trop de codes demandés… Réessayez à partir de … »). Les compteurs ne sont consommés que lorsqu'un SMS part.

| Option Keycloak (`--spi-authenticator-healthy-sms-otp-…`) | Variable d'environnement | Défaut | Rôle |
| --- | --- | --- | --- |
| `max-sends-per-number` | `KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_PER_NUMBER` | 5 | envois par numéro et par heure (RG-002) ; **ne pas le relever en production** |
| `max-sends-per-address` | `KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_PER_ADDRESS` | 20 | envois par adresse IP du client et par heure, tous numéros confondus |
| `max-sends-global` | `KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__MAX_SENDS_GLOBAL` | 1000 | envois par heure pour tout le realm |
| `trusted-proxies` | `KC_SPI_AUTHENTICATOR__HEALTHY_SMS_OTP__TRUSTED_PROXIES` | vide | adresses ou blocs CIDR (séparés par des virgules) des proxys dont l'en-tête `X-Forwarded-For` est cru ; vide : l'en-tête est ignoré et l'adresse du pair TCP est comptée |

**Format des options (Keycloak 26).** Une option d'un fournisseur s'écrit `--spi-<spi>--<fournisseur>--<option>` (séparateur `--`), et la variable d'environnement `KC_SPI_<SPI>__<FOURNISSEUR>__<OPTION>` (séparateur `__`, tirets remplacés par des soulignés). L'ancien format (`KC_SPI_SMS_SENDER_SIMULATOR_ENABLED`) est ambigu quand un nom contient un tiret : Keycloak 26 le signale par un avertissement (`legacy format`) et ne le traite pas comme option de construction. Les variables de ce dépôt sont toutes au nouveau format.

Derrière la Gateway ou un Ingress, renseigner `trusted-proxies` avec l'adresse de ce proxy, sinon toutes les requêtes comptent pour la même adresse. Le proxy doit **ajouter** l'adresse du client à la fin de `X-Forwarded-For` (comportement par défaut de Traefik, nginx et YARP). La pile de développement (`docker-compose.yml`) relève le plafond par adresse à 200 (`HEALTHY_SMS_MAX_SENDS_PER_ADDRESS`), car navigateurs locaux et tests E2E partagent une adresse, et le plafond par numéro à 50 (`HEALTHY_SMS_MAX_SENDS_PER_NUMBER`), pour les campagnes de recette manuelles. Tests : `OtpServiceTest`, `SmsOtpAuthenticatorFactoryTest`, `ClientAddressResolverTest`, `SendCeilingsIT`.

## Client d'administration du realm `patients` (itération 13, D6)

Le client confidentiel `healthy-patient-admin` (flux `client_credentials`, secret `HEALTHY_KC_PATIENT_ADMIN_SECRET`, valeur de développement `healthy-patient-admin-dev-secret`) est le pendant de `healthy-staff-admin` : son compte de service n'a que les rôles `view-users` et `manage-users` de `realm-management` du realm `patients` (attribut `patient_id`, nom d'utilisateur et téléphone, fermeture des sessions, suppression d'un compte) et aucun droit sur `professionals` ni sur la configuration du realm. Test : `PatientAdminClientIT`. **Le secret du realm exporté n'est valable qu'en développement** ; en recette et en production, il est créé par le script de secrets.

## Image

`docker/keycloak/Dockerfile` (contexte : racine du dépôt) construit le JAR avec le wrapper puis l'ajoute à l'image Keycloak (`/opt/keycloak/providers`, `kc.sh build`). `docker-compose.yml` l'utilise et importe les deux realms ; le simulateur y est activé explicitement (`KC_SPI_SMS_SENDER__PROVIDER=simulator` et `KC_SPI_SMS_SENDER__SIMULATOR__ENABLED=true`).
