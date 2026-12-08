# Healthy.Keycloak

Extension Keycloak de Seneya : seule partie en Java du dépôt (guide de conception A.13, DAT § 4). Elle contient le fournisseur `healthy-keycloak-sms-otp` ; les realms et l'image sont dans [docker/keycloak/](../docker/keycloak/).

## Contenu de `healthy-keycloak-sms-otp/`

| Élément | Rôle |
| --- | --- |
| `SmsOtpAuthenticator` (id `healthy-sms-otp`) | Flux `browser` du realm `patients` : saisie du numéro (RG-001 : `+225` suivi de 10 chiffres, normalisé en E.164), envoi du code, saisie du code. Le compte est **créé après la vérification** du code (nom d'utilisateur = numéro, rôle `patient`) ; un numéro déjà inscrit est simplement connecté |
| `OtpService`, `OtpPolicy` | Règles de RG-002 : code à 6 chiffres, 5 minutes, 3 essais (au-delà, nouveau code exigé), 5 envois par heure et par numéro (au-delà, refus d'une heure avec l'heure de nouvel essai). Sans dépendance à Keycloak, testé unitairement |
| `KeycloakOtpStateStore` | Compteurs et empreintes des codes dans le `SingleUseObjectProvider` de Keycloak (partagé entre les nœuds, durée de vie bornée). Le code n'est jamais stocké en clair ni journalisé ; l'empreinte SHA-256 sans sel d'un code à 6 chiffres **n'est pas une protection** (retrouvable en une fraction de seconde par qui lit l'entrée) : seules la durée de vie de 5 minutes et le stockage interne protègent. La vérification retire l'entrée de façon atomique (`take`) : 3 essais au plus, même en parallèle |
| SPI `sms-sender` (`SmsSender`, `SmsSenderProvider`) | Port d'envoi de SMS, choisi par `--spi-sms-sender-provider=<id>` (variable `KC_SPI_SMS_SENDER_PROVIDER`). Seul **`simulator`** est livré (D4), **inactif par défaut** : il n'est enregistré qu'avec `--spi-sms-sender-simulator-enabled=true` (variable `KC_SPI_SMS_SENDER_SIMULATOR_ENABLED`, REV-11-001) ; l'adaptateur HTTP de l'agrégateur arrivera avec son contrat (avant la recette de l'itération 13) |
| `SmsSimulatorResource` | `GET /realms/patients/sms-simulator/messages?phone=%2B2250700000001` : derniers messages du numéro, du plus ancien au plus récent. N'est enregistrée que si le simulateur est explicitement activé (`KC_SPI_SMS_SENDER_SIMULATOR_ENABLED=true`) : sinon `404`. **Développement, CI et recette uniquement** (aucune authentification) |
| Thème de connexion `seneya` | Gabarits FreeMarker `sms-phone.ftl` et `sms-code.ftl`, messages `fr` et `en` ; hérite du thème `keycloak` |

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

Le fournisseur est compilé contre **la version exacte de l'image** (`keycloak.version` = 25.0.6, image `quay.io/keycloak/keycloak:25.0@sha256:82c5b7a1…`) : l'API des SPI n'est stable qu'à version donnée. La montée de version de Keycloak se fait en une fois (POM, `docker/keycloak/Dockerfile`, `docker-compose.yml`) et est testée par le job CI `keycloak` ; Dependabot ne propose donc pas `org.keycloak:*`.

Dépendances, toutes **hors du JAR livré** (portée `provided` ou `test`) :

| Dépendance | Portée | Licence |
| --- | --- | --- |
| `org.keycloak:keycloak-core`, `-server-spi`, `-server-spi-private`, `-services` 25.0.6 | provided | Apache-2.0 |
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

## Image

`docker/keycloak/Dockerfile` (contexte : racine du dépôt) construit le JAR avec le wrapper puis l'ajoute à l'image Keycloak (`/opt/keycloak/providers`, `kc.sh build`). `docker-compose.yml` l'utilise et importe les deux realms ; le simulateur y est activé explicitement (`KC_SPI_SMS_SENDER_PROVIDER=simulator` et `KC_SPI_SMS_SENDER_SIMULATOR_ENABLED=true`).
