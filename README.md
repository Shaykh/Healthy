# Seneya - Système de gestion hospitalière

[![ci](https://github.com/Shaykh/Healthy/actions/workflows/ci.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/ci.yml) [![code-security](https://github.com/Shaykh/Healthy/actions/workflows/code-security.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/code-security.yml) [![images](https://github.com/Shaykh/Healthy/actions/workflows/images.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/images.yml) [![release](https://github.com/Shaykh/Healthy/actions/workflows/release.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/release.yml)

> Dépôt privé : les badges ne s'affichent que pour les comptes ayant accès au dépôt. La chaîne CI/CD est décrite dans [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md).

Système de gestion hospitalière en microservices, construit avec .NET 10, une Gateway YARP, un Dashboard Angular, RabbitMQ pour la messagerie et PostgreSQL pour la persistance.

> **Évolution en cours** : Seneya (nom de code `Healthy`) évolue vers une plateforme de santé numérique ouverte aux patients et à plusieurs établissements, pour la Côte d'Ivoire. La cible est décrite par le [cahier des besoins](docs/besoins/cahier-besoins-plateforme-sante-ci.md) ; l'[analyse d'écarts et les hypothèses de cadrage](docs/besoins/analyse-ecarts-et-hypotheses.md) (H1 à H8) préparent le cadrage, prochaine étape. La charte graphique commune à toutes les interfaces est dans [Healthy.DesignSystem](Healthy.DesignSystem/README.md) ([ADR 0003](docs/adr/0003-charte-graphique-et-jetons-de-design.md)).

## Vue d'ensemble de l'architecture

Chaque microservice est une solution .NET indépendante. La solution racine `healthy.slnx` regroupe la Gateway et les projets d'API de tous les services pour le développement local.

### Principes d'architecture

- **Microservices** : chaque domaine métier est un microservice avec sa propre solution et sa propre base de données.
- **Déploiement indépendant** : chaque microservice se développe, se teste et se déploie séparément (la bibliothèque `Healthy.Shared` est référencée par `ProjectReference`, voir [ADR 0001](docs/adr/0001-shared-en-project-reference.md)).
- **Frontières de services** : les services communiquent par des API (REST/HTTP) et par des événements d'intégration (RabbitMQ).
- **Développement local** : la Gateway et les API se lancent depuis la solution racine ; l'infrastructure (PostgreSQL, RabbitMQ, Redis, Keycloak) tourne dans Docker.
- **Structure d'un service** : `Healthy.<Service>/src/` contient les couches `Domain`, `Application`, `Infrastructure` et `Api` ; les tests sont dans `Healthy.<Service>/tests/`.

## Structure de la solution

```txt
Healthy/
├── healthy.slnx                    # Solution racine (Gateway + projets d'API de tous les services)
├── Healthy.Gateway/                # Reverse proxy YARP : point d'entrée unique vers les API
├── Healthy.E2E/                    # Tests de bout en bout (contre une pile en marche ; voir [README de Healthy.E2E](Healthy.E2E/README.md))
├── Healthy.Shared/                 # Bibliothèques partagées (Domain, Application, Infrastructure, IntegrationEvents, Web, HealthChecks)
├── Healthy.Patient/                # Microservice de gestion des patients
├── Healthy.Appointment/            # Microservice de réservation des rendez-vous et agenda des disponibilités (itérations 15 à 17)
├── Healthy.MedicalRecords/         # Microservice des dossiers médicaux
├── Healthy.Billing/                # Microservice de facturation et de paiement
├── Healthy.Payment/                # Microservice du paiement en ligne (itération 17 ; simulateur d'agrégateur seul ; voir [README](Healthy.Payment/README.md))
├── Healthy.Staff/                  # Microservice du personnel et des employés
├── Healthy.Directory/              # Microservice de l'annuaire : établissements, sites (PostGIS), paramètres versionnés, référentiels (itération 12), projection de recherche et fiches publiques (itération 14)
├── Healthy.Compliance/             # Microservice de conformité : justificatifs de vérification (MinIO), journal d'audit des actions administratives (itération 12)
├── Healthy.Inventory/              # Microservice de l'inventaire médical (gelé : hors du cahier des besoins, hypothèse H3)
├── Healthy.Notification/           # Microservice de notifications (consomme les événements d'intégration)
├── Healthy.Web/                    # Workspace Angular 22 ; projet `backoffice` (ex-Dashboard : SPA d'administration, Angular Material, n'appelle que la Gateway ; voir [README de Healthy.Web](Healthy.Web/README.md))
├── Healthy.Mobile/                 # Applications .NET MAUI Seneya (patient) et Seneya Pro (professionnel) : Core, UI, tests ; client d'API généré (Kiota) ; hors de `healthy.slnx` (voir [README](Healthy.Mobile/README.md))
├── Healthy.Keycloak/               # Authenticator Keycloak « OTP SMS » (Java 21, Maven Wrapper) et simulateur SMS, thème de connexion `seneya` (voir [README](Healthy.Keycloak/README.md))
├── Healthy.DesignSystem/          # Charte graphique « Vitalité » : jetons de design, polices, logos ; sorties CSS, SCSS, Angular Material et .NET MAUI (voir [README](Healthy.DesignSystem/README.md))
├── Healthy.Tools/                  # Outils annexes (anonymisation)
├── docker/                         # Fichiers de support Docker (init PostgreSQL, realms et image Keycloak, image des migrations)
├── docs/                           # Documentation ([risques](docs/RISKS_AND_IMPROVEMENTS.md), [runbooks](docs/RUNBOOKS.md), [architecture du Dashboard](docs/FRONTEND_ARCHITECTURE.md), [sécurité](docs/SECURITE.md), [CI/CD](docs/CHAINE_CI_CD.md), [événements](docs/events/catalogue-evenements.md), [besoins et hypothèses de cadrage](docs/besoins/analyse-ecarts-et-hypotheses.md))
│
└── README.md                       # Ce fichier
```

## Prérequis

- [SDK .NET 10](https://dotnet.microsoft.com/download) : la version est fixée par `global.json` (10.0.403, avec montée vers les versions de correctif plus récentes) et lue par la CI.
- [Docker](https://www.docker.com/products/docker-desktop) (Docker Desktop ou Docker Engine) : requis pour l'environnement de développement standard (PostgreSQL, RabbitMQ, Redis, Keycloak) et pour les tests d'intégration.
- [Node.js](https://nodejs.org/) 24, version utilisée par la CI et par l'image Docker, pour **Healthy.Web** (frontal Angular).
- Pour **Healthy.Mobile** (facultatif, hors de `healthy.slnx`) : charge de travail `dotnet workload install maui-android` (10.0.110), SDK Android (`ANDROID_HOME`) et JDK 21 (`JAVA_HOME`), installés par le développeur ; la cible iOS n'est construite que par la CI (`mobile-ios.yml`). Procédure et versions : [Healthy.Mobile/README.md](Healthy.Mobile/README.md).
- [Visual Studio 2026](https://visualstudio.microsoft.com/) ou [Visual Studio Code](https://code.visualstudio.com/) avec l'extension C# (facultatif).

## Démarrage rapide (première installation)

Depuis la racine du dépôt, dans l'ordre :

```bash
git clone <repository-url>
cd Healthy

dotnet restore healthy.slnx
dotnet build healthy.slnx

cp .env.example .env
docker compose up -d
```

Attendre environ 30 secondes que PostgreSQL, RabbitMQ et Redis soient prêts. Installer l'outil EF Core si nécessaire (`dotnet tool install --global dotnet-ef`), puis appliquer les migrations de tous les services. Elles s'exécutent sous le rôle `healthy_migrator` (propriétaire des tables), les services tournent sous `healthy_app` (itération 09, D2) ; les deux mots de passe de développement sont dans `.env.example` :

```bash
export HEALTHY_DB_MIGRATOR_PASSWORD=healthy_migrator_dev   # valeur de .env.example ; adapter si .env a été modifié
cd Healthy.Patient/src/Healthy.Patient.Api && dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyPatient;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Staff/src/Healthy.Staff.Api && dotnet ef database update --project ../Healthy.Staff.Infrastructure/Healthy.Staff.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyStaff;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Billing/src/Healthy.Billing.Api && dotnet ef database update --project ../Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyBilling;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Inventory/src/Healthy.Inventory.Api && dotnet ef database update --project ../Healthy.Inventory.Infrastructure/Healthy.Inventory.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyInventory;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api && dotnet ef database update --project ../Healthy.MedicalRecords.Infrastructure/Healthy.MedicalRecords.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyMedicalRecords;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Appointment/src/Healthy.Appointment.Api && dotnet ef database update --project ../Healthy.Appointment.Infrastructure/Healthy.Appointment.Infrastructure.csproj --context AppointmentDbContext --connection "Host=localhost;Port=5432;Database=HealthyAppointment;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Notification/src/Healthy.Notification.Api && dotnet ef database update --project ../Healthy.Notification.Infrastructure/Healthy.Notification.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyNotification;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
cd Healthy.Payment/src/Healthy.Payment.Api && dotnet ef database update --project ../Healthy.Payment.Infrastructure/Healthy.Payment.Infrastructure.csproj --context PaymentDbContext --connection "Host=localhost;Port=5432;Database=HealthyPayment;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD" && cd ../../..
```

Lancer une API et la Gateway pour vérifier (depuis la racine du dépôt) :

```bash
dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj
# Dans un autre terminal :
dotnet run --project Healthy.Billing/src/Healthy.Billing.Api/Healthy.Billing.Api.csproj
```

- Gateway : `https://localhost:7011` ou `http://localhost:5160`
- API Billing via la Gateway : `https://localhost:7011/api/invoices`
- Swagger de Billing : `https://localhost:7012/swagger`

**Authentification en local.** Sans émetteur (`Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` vides), **dans l'environnement `Development` uniquement** (Keycloak n'est pas nécessaire), chaque requête est authentifiée comme une **identité de développement** dont les rôles viennent de `Authentication:Development:Roles` (séparés par des virgules, `admin` par défaut) ; les **mêmes politiques d'autorisation** qu'en production s'appliquent (voir [Autorisation (RBAC)](#autorisation-rbac)). Hors `Development`, l'application refuse de démarrer sans au moins un émetteur. Pour valider de vrais jetons JWT, renseigner `Authentication:Realms:Professionals:Authority` (par exemple `http://localhost:8080/realms/professionals`) et/ou `Authentication:Realms:Patients:Authority` (`http://localhost:8080/realms/patients`), Keycloak est déjà dans `docker compose`, **et** `Authentication:Audience` : l'audience est **obligatoire** dès qu'un émetteur est renseigné, sinon le démarrage échoue ; les `appsettings.json` des API et de la Gateway déclarent déjà `healthy-api`. Le détail des modes est dans [docs/SECURITE.md](docs/SECURITE.md), § 5.

## Démarrage rapide avec la pile complète (compose « full »)

Les dix API, la Gateway, le back-office et les migrations tournent en conteneurs, au-dessus de l'infrastructure de `docker-compose.yml` (PostgreSQL/PostGIS, RabbitMQ, Redis, Keycloak, MinIO, Mailpit). Prérequis : Docker seulement (ni SDK .NET ni Node.js).

```bash
cp .env.example .env   # facultatif : surcharge des valeurs par défaut
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health   # 200 quand les dix backends sont sains
```

- Gateway : <http://localhost:5160> ; back-office : <http://localhost:4300> ; Keycloak : <http://localhost:8080> ; boîte e-mail de développement (Mailpit) : <http://localhost:8025> ; console MinIO : <http://localhost:9001>. Le portail pro n'est pas conteneurisé : `cd Healthy.Web && npx ng serve pro-portal` (<http://localhost:4202>, port du lien d'invitation par défaut).
- **Conteneurs à nom fixe** (`healthy-postgres`, `healthy-minio`, `healthy-mailpit`, ...) : un seul projet compose par poste, voir [docs/RUNBOOKS.md](docs/RUNBOOKS.md). Variables propres à l'itération 12 (`.env.example`) : `MINIO_ROOT_USER`, `MINIO_ROOT_PASSWORD`, `MINIO_KMS_SECRET_KEY`, `HEALTHY_KC_STAFF_ADMIN_SECRET`, `HEALTHY_INVITATIONS_BASE_URL`.
- Authentification : mode **Keycloak** par défaut (utilisateurs de développement documentés dans [docs/RUNBOOKS.md](docs/RUNBOOKS.md)) ; mode **Development** (identité de développement, sans jeton) avec `HEALTHY_AUTH_AUTHORITY= HEALTHY_AUTH_AUTHORITY_PATIENTS= docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` : `HEALTHY_AUTH_AUTHORITY` porte l'émetteur du realm `professionals` (défaut `http://keycloak:8080/realms/professionals`) et `HEALTHY_AUTH_AUTHORITY_PATIENTS` celui du realm `patients` (défaut `http://keycloak:8080/realms/patients`) ; **les deux vides** donnent le mode Development.
- Connexion d'un patient par SMS : le code envoyé est lu par le **simulateur** (`curl "http://localhost:8080/realms/patients/sms-simulator/messages?phone=%2B2250700000000"`, ressource absente hors développement) ; voir [docs/RUNBOOKS.md](docs/RUNBOOKS.md) et [Healthy.Keycloak/README.md](Healthy.Keycloak/README.md). Authenticator : `cd Healthy.Keycloak/healthy-keycloak-sms-otp && ./mvnw -B verify` (JDK 21, aucune installation de Maven ; Docker pour le test d'intégration).
- Arrêt : `docker compose -f docker-compose.yml -f docker-compose.full.yml down` (`-v` supprime aussi les volumes).
- Images publiées : `ghcr.io/shaykh/healthy-<composant>` (paquets privés), voir [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md).
- **Environnement de recette (itération 13)** : cluster k3s à un nœud, manifestes Kustomize dans `deploy/k8s/` (images par digest), déploiement continu par Flux CD sur la branche `deploy/recette`, applications web `patient-web` (port 4201) et `pro-portal` (port 4202) également présentes dans la pile complète ; procédure dans [docs/RUNBOOKS.md](docs/RUNBOOKS.md) et [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md).
- Intégration continue : la CI (`.github/workflows/ci.yml`) construit, teste (unitaires, architecture, intégration, E2E sur cette même pile), contrôle le formatage, la couverture et les vulnérabilités ; les workflows d'analyse de sécurité, de publication d'images et de release sont décrits dans [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md).

## Démarrage détaillé

### 1. Cloner et compiler

```bash
git clone <repository-url>
cd Healthy
dotnet restore healthy.slnx
dotnet build healthy.slnx
```

### 2. Démarrer l'infrastructure (Docker)

```bash
cp .env.example .env   # facultatif : surcharge des valeurs par défaut
docker compose up -d
```

| Service | Port(s) | Rôle |
| --- | --- | --- |
| **PostgreSQL** | 5432 | Une instance (image PostGIS 19) ; bases HealthyDirectory (extensions `postgis`, `unaccent`, `pg_trgm`), HealthyCompliance et HealthyPayment (rôle de supervision `healthy_payment_system`) en plus des sept existantes : HealthyPatient, HealthyStaff, HealthyBilling, HealthyInventory, HealthyMedicalRecords, HealthyAppointment, HealthyNotification, créées par `docker/postgres/init.sh` avec les rôles `healthy_migrator` (migrations) et `healthy_app` (services). |
| **MinIO** | 9000 (API S3), 9001 (console) | Stockage objet des justificatifs de vérification (seau privé `healthy-verification-documents`, chiffrement côté serveur, liens signés de 5 minutes). Image construite depuis les sources (`docker/minio/Dockerfile`). |
| **Mailpit** | 1025 (SMTP), 8025 (boîte web et API) | E-mails de développement de Keycloak (vérification d'adresse) et de Notification. |
| **RabbitMQ** | 5672 (AMQP), 15672 (console de management) | Événements d'intégration. |
| **Redis** | 6379 | Cache distribué. Utilisé par la Gateway (et par tout service qui appelle `AddRedisDistributedCache`) quand `Redis:ConnectionString` est renseigné (par exemple `localhost:6379`). |
| **Keycloak** | 8080 | Authentification. Image construite par `docker/keycloak/Dockerfile` (Keycloak 26.8 et fournisseur « OTP SMS » compilé par Maven) ; realms **`patients`** (connexion par numéro de téléphone et code SMS) et **`professionals`** importés au premier démarrage (`docker/keycloak/realm-patients.json`, `realm-professionals.json`) ; le simulateur SMS est actif (D4). Administration : <http://localhost:8080> (admin / admin par défaut). |

Les chaînes de connexion de chaque `appsettings.json` d'API pointent déjà vers `localhost:5432` et `amqp://guest:guest@localhost:5672/`. Renseigner `Redis:ConnectionString` (par exemple `localhost:6379`) dans la Gateway (ou dans un service) pour activer le cache Redis ; le laisser vide pour fonctionner sans Redis.

### 3. Lancer les migrations de bases de données

Depuis la racine du dépôt, une fois par service (ou avec le bloc du [démarrage rapide](#démarrage-rapide-première-installation)) :

```bash
cd Healthy.Patient/src/Healthy.Patient.Api
dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj --connection "Host=localhost;Port=5432;Database=HealthyPatient;Username=healthy_migrator;Password=$HEALTHY_DB_MIGRATOR_PASSWORD"
cd ../../..
# Répéter pour Staff, Billing, Inventory, MedicalRecords, Appointment, Notification (bloc complet dans le démarrage rapide).
```

### 4. Lancer la Gateway (facultatif)

Point d'entrée unique vers les API backend :

```bash
dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj
```

- **Gateway** : `https://localhost:7011` ou `http://localhost:5160`
- **Santé** : `https://localhost:7011/health` (agrégée : sonde le `/health` de chaque backend ; répond 503 si l'un d'eux est indisponible) ; `/health/ready` en est un alias ; `/health/live` est une sonde de vivacité sans dépendance (toujours 200 tant que le processus répond)
- **Swagger** (`Development` uniquement) : `https://localhost:7011/swagger`, avec une liste déroulante pour consulter le document OpenAPI de chaque API backend

Les services backend doivent tourner pour que les appels relayés fonctionnent (ports dans [Microservices](#microservices)).

### 5. Lancer les microservices

Depuis la **racine du dépôt** (un terminal par service) :

```bash
dotnet run --project Healthy.Patient/src/Healthy.Patient.Api/Healthy.Patient.Api.csproj
dotnet run --project Healthy.Staff/src/Healthy.Staff.Api/Healthy.Staff.Api.csproj
dotnet run --project Healthy.Billing/src/Healthy.Billing.Api/Healthy.Billing.Api.csproj
# ... ou depuis le dossier d'un service :
cd Healthy.Patient && dotnet run --project src/Healthy.Patient.Api/Healthy.Patient.Api.csproj
```

Les ports et les URL de Swagger sont listés dans [Microservices](#microservices).

## Flux de développement

1. **Démarrer l'infrastructure** (une fois) : `docker compose up -d`
2. **Lancer les migrations** (une fois par service, ou à chaque changement) : voir [Lancer les migrations de bases de données](#3-lancer-les-migrations-de-bases-de-données).
3. **Lancer la Gateway** (facultatif) : `dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj`
4. **Lancer les API** nécessaires dans des terminaux séparés (depuis la racine) :
   `dotnet run --project Healthy.<Service>/src/Healthy.<Service>.Api/Healthy.<Service>.Api.csproj`
5. **Accéder aux API** : Gateway sur `https://localhost:7011`, ou chaque API sur son port (voir [Microservices](#microservices)). Swagger : `https://localhost:<port>/swagger`.
6. **Back-office d'administration** (facultatif) : depuis la racine, `cd Healthy.Web && npm install && npm start` (`ng serve backoffice`) ; l'application est servie sur `http://localhost:4200` (Angular Material, connexion Keycloak, i18n Transloco ; `gatewayUrl` et `keycloak` se règlent dans `projects/backoffice/src/environments/`). Voir le [README de Healthy.Web](Healthy.Web/README.md) et [docs/FRONTEND_ARCHITECTURE.md](docs/FRONTEND_ARCHITECTURE.md).

## Microservices

### Healthy.Web (workspace Angular, projet `backoffice`)

- **Rôle** : interface web d'**administration du système**, qui appelle uniquement la **Gateway** (aucune URL de service directe). Architecture décrite dans [docs/FRONTEND_ARCHITECTURE.md](docs/FRONTEND_ARCHITECTURE.md).
- **Pile** : Angular 22 (composants standalone, sans Zone, `OnPush`), **Angular Material** et CDK (choix justifié par l'[ADR 0002](docs/adr/0002-bibliotheque-composants-dashboard.md)), icônes **Material Symbols** auto-hébergées, **keycloak-js** (OIDC avec PKCE), **@jsverse/transloco** (i18n à l'exécution, `projects/backoffice/public/i18n/*.json`), tests **Vitest**.
- **Serveur de développement** : `npm start` (`ng serve backoffice`) dans `Healthy.Web`, sur `http://localhost:4200`.
- **Configuration** : `projects/backoffice/src/environments/environment.development.ts` pour le développement (`gatewayUrl`, `http://localhost:5160` par défaut ; **Keycloak** : `enabled`, `url`, `realm`, `clientId`). Dans l'image Docker, la configuration vient des variables `DASHBOARD_*` (voir [docs/RUNBOOKS.md](docs/RUNBOOKS.md)). Les gardes de routes reprennent les noms des politiques du backend ; interface en anglais et en français, langue mémorisée.
- **Autres projets** : `patient-web` (port 4201) et `pro-portal` (port 4202), qui portent la réservation et l'agenda (itération 16) puis le paiement en ligne (itération 17) ; voir le [README de Healthy.Web](Healthy.Web/README.md).

### Healthy.Mobile (applications .NET MAUI)

- **Rôle** : applications mobiles **Seneya** (patients, `ci.healthy.seneya.patient`) et **Seneya Pro** (professionnels, `ci.healthy.seneya.pro`) ; socle de l'itération 10 : coque (Accueil, Paramètres, et **Compte** pour Seneya), charte Vitalité (clair et sombre), français par défaut et anglais. **Itération 11 : l'application Seneya (patient) se connecte** par numéro de téléphone et code SMS (OIDC, PKCE, `WebAuthenticator`), puis se déverrouille par la biométrie ou le code de l'appareil pendant 90 jours glissants sans nouvel OTP, et appelle `GET /health` de la Gateway ; **itération 15 : Seneya Pro se connecte** (client `healthy-pro-mobile`, TOTP par la page Keycloak, session de 12 heures), choisit son établissement actif et lit l'agenda en jour et en semaine (lecture seule, cache daté), l'authentification étant **mutualisée dans `Healthy.Mobile.UI`** ; l'application Patient montre les créneaux des fiches praticien. **Itération 16 : l'application Patient réserve, déplace et annule** (Mes rendez-vous avec copie chiffrée hors connexion, liste d'attente, notifications, préférences), et Seneya Pro affiche les rendez-vous dans l'agenda. **Itération 17 : paiement en ligne** (choix du mode, écran de paiement, « Mes paiements ») ; Seneya Pro ouvre le « Prochain rendez-vous ». Trafic en clair vers `10.0.2.2` autorisé en **Debug seulement** (REV-10-013).
- **Structure** : `Healthy.Mobile.Core` (`net10.0`, sans MAUI : client d'API généré par **Kiota** sur `IHttpClientFactory`, `ApiProblem` lu depuis problem+json, règle de décision connexion / déverrouillage / OTP, localisation, ViewModels), `Healthy.Mobile.UI` (ressources de la charte liées depuis `Healthy.DesignSystem`), `Healthy.Mobile.Patient` et `Healthy.Mobile.Pro` (Android API 26 minimum, iOS en CI), tests dans `Healthy.Mobile/tests/`.
- **Commandes** : `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests`, `dotnet build Healthy.Mobile/src/Healthy.Mobile.Patient -f net10.0-android -c Release` (idem `Pro`), `pwsh Healthy.Mobile/scripts/generate-api.ps1` (client généré depuis `docs/api-reference/openapi.yaml`, versionné et contrôlé par la CI). Depuis l'émulateur Android, la Gateway est `http://10.0.2.2:5160` et Keycloak `http://10.0.2.2:8080` (pile démarrée avec `HEALTHY_KC_HOSTNAME=http://10.0.2.2:8080`, voir [Healthy.Mobile/README.md](Healthy.Mobile/README.md)).

### Healthy.Gateway (YARP)

- **Rôle** : reverse proxy / gateway d'API, point d'entrée unique vers les API backend.
- **Ports** : 5160 (HTTP), 7011 (HTTPS)
- **Routes** : `/api/patients` et `/api/v1/patients` vers Patient ; même schéma pour `staff`, `invoices`, `items` et `medicalrecords` (les chemins non versionnés et `v1` sont tous deux pris en charge). Itération 16, en `v1` seulement : `/api/v1/appointments`, `/api/v1/waitlist` et `/api/v1/booking-conditions` vers Appointment ; `/api/v1/notifications` et `/api/v1/notification-preferences` vers Notification. Itération 15 : `/api/v1/slots` (anonyme, limitée en débit par adresse IP), `/api/v1/slots/block`, `/api/v1/agenda`, `/api/v1/agenda/resources` et `/api/v1/availability-rules` vers Appointment. Itération 17 : `/api/v1/payments` et `/api/v1/admin/payments` vers Payment, `POST /api/v1/payments/webhooks/{provider}` (anonyme, corps limité, débit limité) et `/api/v1/support/accounts/{patientId}/appointments` vers Appointment.
- **Santé** : `/health` est anonyme et agrège la santé des backends (il sonde le `/health` de chaque service) ; quand Redis est configuré, une sonde Redis est incluse. Le `/health` de chaque API backend inclut PostgreSQL et, quand `ConnectionStrings:RabbitMQ` est renseigné, une sonde RabbitMQ (état `Degraded` si RabbitMQ est injoignable). La réponse est 200 si tout est sain, 503 sinon (le JSON détaille l'état par backend). `/health/ready` est un alias de `/health` (sur la Gateway et sur chaque API) ; `/health/live` n'exécute aucune sonde et répond 200 tant que le processus répond. La sonde RabbitMQ ouvre sa propre connexion de façon asynchrone (délai de 5 s) : une API démarre et répond `Degraded` quand RabbitMQ est arrêté.
- **Swagger** (`Development`) : `/swagger` sert une interface unique avec une liste déroulante pour consulter la spécification OpenAPI de chaque backend (récupérée par la Gateway auprès des backends).
- **Rate limiting** : les routes d'API relayées sont limitées (fenêtre fixe par adresse IP du client ou par utilisateur authentifié). **Chaque API backend applique aussi la même limitation** : les appels directs à un service (qui contournent la Gateway) sont donc limités eux aussi. Configuration par application dans la section `RateLimiting` : `Default:PermitLimit`, `Default:WindowSeconds` ; `Disabled: true` la désactive. `/health` et `/swagger` ne sont pas limités.
- **Cache** : cache distribué Redis facultatif. Renseigner `Redis:ConnectionString` (par exemple `localhost:6379`) et, au besoin, `Redis:InstanceName` dans `appsettings.json` ; laisser vide pour fonctionner sans Redis. Utilise `Healthy.Shared.Infrastructure.Caching.RedisCacheExtensions.AddRedisDistributedCache`.
- **Circuit breaker** : les requêtes vers chaque cluster backend passent par un circuit breaker Polly (un par cluster). Quand un backend échoue de façon répétée (erreurs de connexion, délais dépassés ou réponses 5xx), le circuit s'ouvre et la Gateway répond 503 pour ce cluster jusqu'à la fin de la durée d'ouverture. Configuration facultative, section `CircuitBreaker` : `FailureRatio`, `MinimumThroughput`, `SamplingDurationSeconds`, `BreakDurationSeconds`, `ConnectTimeoutSeconds`.
- **Délais d'attente** : chaque cluster a un délai d'activité (YARP `HttpRequest:ActivityTimeout`, 30 s) ; le délai de connexion se règle par `CircuitBreaker:ConnectTimeoutSeconds` (10 s par défaut). Voir le [README de la Gateway](Healthy.Gateway/README.md#configuration).
- **Configuration** : `Healthy.Gateway/src/Healthy.Gateway/appsettings.json` (sections `ReverseProxy`, `RateLimiting`, `Redis` et `CircuitBreaker`, cette dernière facultative). Les services backend doivent tourner sur leurs ports configurés pour que la Gateway les atteigne.

### Healthy.Patient

- **Rôle** : gère les informations, l'enregistrement et les profils des patients.
- **Ports** : 5165 (HTTP), 7007 (HTTPS)
- **Base de données** : PostgreSQL (HealthyPatient)
- **API** : CRUD REST sur `/api/patients` (lecture par identifiant, liste, création, mise à jour, mise à jour de la date de dernière activité, suppression)
- **Comptes patients (itération 13)** : profil, couvertures déclaratives, proches (deux responsables au plus), suppression de compte à +30 jours, support (recherche par téléphone, changement de numéro) sous `/api/v1/patients/me` et `/api/v1/support/accounts` ; synchronisation Keycloak par le client `healthy-patient-admin` (`HEALTHY_KC_PATIENT_ADMIN_SECRET`). Détail : [Healthy.Patient/README.md](Healthy.Patient/README.md).

### Healthy.Appointment

- **Rôle** : planification, disponibilité et réservation des rendez-vous.
- **Ports** : 5164 (HTTP), 7006 (HTTPS)
- **Base de données** : PostgreSQL (HealthyAppointment)
- **API** : en `v1` seulement : conditions et réservation (`/api/v1/booking-conditions`, `/api/v1/appointments`), annulation, déplacement, liste d'attente (`/api/v1/waitlist`) ; agenda, plages, blocages et créneaux (voir le [README du service](Healthy.Appointment/README.md)). L'ancien agrégat et ses routes `/api/appointments` sont retirés (itération 16).
- **Paiement en ligne (itération 17)** : retenue du créneau 15 minutes (`pending_payment`), confirmation au résultat du paiement, expiration ; désactivé par défaut (`Booking:OnlinePaymentEnabled`). Voir le [README du service](Healthy.Appointment/README.md).
- **Agenda et disponibilités (itération 15)** : plages récurrentes, blocages, créneaux libres **calculés à la demande** (`GET /api/v1/slots`, **anonyme**), agenda et ressources de l'établissement actif (`GET /api/v1/agenda`, `/agenda/resources`), prochaine disponibilité publiée vers l'annuaire (`appointment.slots-changed`, **au changement seulement**, tâche horaire `Agenda:NextAvailability:Enabled`). Tables sous RLS, contrainte d'exclusion des périodes occupées sur tous les établissements, deux vues système lues par le rôle **`healthy_appointment_system`** (`HEALTHY_DB_APPOINTMENT_SYSTEM_PASSWORD` ; à créer à la main sur un volume PostgreSQL déjà initialisé : [docs/RUNBOOKS.md](docs/RUNBOOKS.md)). Les migrations d'Appointment (comme celles de Directory) portent `--context <Service>DbContext`.

### Healthy.MedicalRecords

- **Rôle** : gère les dossiers médicaux, les diagnostics, les traitements et l'historique des patients.
- **Ports** : 5167 (HTTP), 7009 (HTTPS)
- **Base de données** : PostgreSQL (HealthyMedicalRecords)
- **API** : CRUD REST sur `/api/medicalrecords` (lecture par identifiant, lecture par patient, création, mise à jour, suppression)

### Healthy.Billing

- **Rôle** : facturation des patients (cycle de vie d'une facture : brouillon, émise, payée, annulée).
- **Ports** : 5170 (HTTP), 7012 (HTTPS)
- **Base de données** : PostgreSQL (HealthyBilling)
- **API** : CRUD REST sur `/api/invoices` (lecture par identifiant, liste par patient, statut et pagination, création, mise à jour, suppression)

### Healthy.Payment

- **Rôle** : paiement en ligne des rendez-vous et remboursements (itération 17), **simulateur d'agrégateur seul** (refusé en `Production`) ; confirmation après notification signée et vérification serveur. Détail : [Healthy.Payment/README.md](Healthy.Payment/README.md).
- **Port** : 5174 (HTTP) ; base PostgreSQL `HealthyPayment` (RLS), rôle de supervision `healthy_payment_system`.
- **Gateway** : `/api/v1/payments`, `/api/v1/admin/payments` et le webhook anonyme.

### Healthy.Staff

- **Rôle** : gère le personnel de l'hôpital, les médecins, les infirmiers et les informations des employés.
- **Ports** : 5168 (HTTP), 7010 (HTTPS)
- **Base de données** : PostgreSQL (HealthyStaff)
- **API** : CRUD REST sur `/api/staff` (lecture par identifiant, liste avec recherche, type, rôle et pagination, création, mise à jour, suppression) ; depuis l'itération 12, routes `/api/v1` des professionnels (profil, vérification, suspension, support), des appartenances, des invitations et des actes, et synchronisation des claims Keycloak (voir [Healthy.Staff/README.md](Healthy.Staff/README.md)).

### Healthy.Directory

- **Rôle** : établissements (brouillon, vérification, publication, suspension), sites géolocalisés, paramètres versionnés (US-019), référentiels (communes, professions, spécialités, quartiers). Détail : [Healthy.Directory/README.md](Healthy.Directory/README.md).
- **Ports** : 5172 (HTTP) ; base PostgreSQL/PostGIS `HealthyDirectory` (RLS par établissement).
- **Gateway** : `/api/v1/establishments`, `/api/v1/directory`, `/api/v1/verifications/establishments`.

### Healthy.Compliance

- **Rôle** : justificatifs de vérification (PDF, JPEG, PNG de 10 Mo au plus, MinIO, liens de 5 minutes) et journal d'audit des actions administratives (ajout seul). Détail : [Healthy.Compliance/README.md](Healthy.Compliance/README.md).
- **Ports** : 5173 (HTTP) ; base `HealthyCompliance`.
- **Gateway** : `/api/v1/documents` (corps limité à 12 Mio).
- **Consentements (itération 13)** : `terms_of_use` et `data_processing` versionnés, retrait et rétablissement, projection des délégations `guardianships`, RLS par `app.patient_id` (`/api/v1/consents`).

### Healthy.Inventory

> **Gelé** depuis le 02/12/2026 (hypothèse H3 de l'[analyse d'écarts](docs/besoins/analyse-ecarts-et-hypotheses.md)) : conservé, compilé et testé en CI, sans évolution fonctionnelle ; le cahier des besoins n'en a pas l'usage.

- **Rôle** : gère les fournitures, les équipements et le suivi des stocks médicaux.
- **Ports** : 5166 (HTTP), 7008 (HTTPS)
- **Base de données** : PostgreSQL (HealthyInventory)
- **API** : CRUD REST des articles sur `/api/items` (lecture par identifiant, liste avec recherche, catégorie et pagination, création, mise à jour, suppression)

### Healthy.Notification

- **Rôle** : seul émetteur de SMS et d'e-mails. Consomme des événements d'intégration, planifie les confirmations, rappels et offres, tient les notifications de l'application et les préférences des patients ; la liste des files est dans le [catalogue des événements](docs/events/catalogue-evenements.md).
- **Ports** : 5171 (HTTP), 7013 (HTTPS)
- **Base de données** : PostgreSQL (HealthyNotification)
- **API** (patients) : `GET /api/v1/notifications`, `PATCH /api/v1/notifications/{id}/read`, `GET` et `PUT /api/v1/notification-preferences/me`
- **Gateway** : ces routes sont relayées vers l'API Notification.
- **E-mails (itération 12, D8)** : seul émetteur d'e-mails de la plateforme (port `IEmailSender`, adaptateur SMTP et simulateur, Mailpit en développement) : invitation, profil vérifié ou refusé, établissement vérifié, refusé ou suspendu, alerte de soumission.
- **SMS (itération 13, D8)** : seul émetteur de SMS ; le simulateur dépose les SMS dans Mailpit (`<numéro>@sms.seneya.local`), aucun adaptateur HTTP d'agrégateur ; journal `sms_log` sans contenu. Détail : [Healthy.Notification/README.md](Healthy.Notification/README.md).

## Documentation des API

Swagger/OpenAPI est disponible quand chaque API tourne, dans l'environnement `Development` (les documents OpenAPI sont anonymes dans cet environnement ; voir [docs/SECURITE.md](docs/SECURITE.md), § 4) :

- **Via la Gateway** : `https://localhost:7011/swagger` regroupe le document de chaque API ; un appel direct comme `https://localhost:7011/api/invoices` renvoie les données, pas la documentation.
- **Par service** : `https://localhost:<port>/swagger` (ports dans [Microservices](#microservices)).
- **Descriptions** : les descriptions des opérations et des paramètres viennent des commentaires XML (`///`) du code : `AddSharedApiDefaults` inclut les fichiers `Healthy.*.xml` générés à côté de l'exécutable. La Gateway relaie ces documents sans modification. Les commentaires sont rédigés en français, convention du dépôt.

### Versionnement des API

Les API utilisent un **versionnement par segment d'URL**, avec compatibilité ascendante :

- **Format** : `/api/v1/<ressource>` (par exemple `/api/v1/patients`, `/api/v1/invoices`). Chaque backend accepte aussi le chemin non versionné `/api/<ressource>` et le traite comme v1 (version par défaut).
- **Version par défaut** : quand la version est omise, v1 est supposée (`AssumeDefaultVersionWhenUnspecified`).
- **Gateway** : relaie `/api/<ressource>/...` et `/api/v1/<ressource>/...` vers le même cluster backend.
- **Swagger** : chaque API expose un seul document OpenAPI (v1) sur `/swagger/v1/swagger.json` ; l'interface Swagger agrégée de la Gateway affiche un document par backend.

## Tests

Quatre familles de tests .NET, plus les tests du back-office. Les commandes se lancent depuis la racine du dépôt, **solution par solution** : `healthy.slnx` ne contient aucun projet de tests, `dotnet test` sans argument n'y exécute donc rien d'utile.

| Famille | Projets | Commande | Docker |
| --- | --- | --- | --- |
| **Unitaires** | `Healthy.<Service>.Domain.Tests`, `.Application.Tests`, `.Infrastructure.Tests`, `.Api.Tests` ; pour `Healthy.Shared`, projets `Domain`, `Application`, `Infrastructure` et `Web` ; pour `Healthy.Gateway`, `Healthy.Gateway.Tests` | `dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category!=Integration"` | Non |
| **Architecture** | `Healthy.<Service>.ArchitectureTests` (un par service et un pour Shared), règles partagées dans `Healthy.Shared/tests/Healthy.Shared.Testing/Architecture/` (NetArchTest.Rules) | `dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "FullyQualifiedName~ArchitectureTests"` | Non |
| **Intégration** | `Healthy.<Service>.IntegrationTests` pour chacun des services qui en ont (cycle de vie des API et autorisation sur PostgreSQL) et `Healthy.Shared.Infrastructure.IntegrationTests` (messagerie, outbox, magasin d'idempotence) ; Testcontainers | `dotnet test Healthy.<Service>/Healthy.<Service>.slnx --filter "Category=Integration"` (pour Shared : `Healthy.Shared/Healthy.Shared.slnx`) | **Oui** |
| **Bout en bout (E2E)** | `Healthy.E2E`, contre la pile complète (Gateway et API en conteneurs, mode Keycloak par défaut) | `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` puis `dotnet test Healthy.E2E/Healthy.E2E.slnx` | **Oui** |
| **Web** | Tests Vitest sous jsdom (sans navigateur), dans `Healthy.Web/projects/` : `shared` (bibliothèques partagées), `backoffice`, `patient-web`, `pro-portal` | Depuis `Healthy.Web` : `npx ng test <projet>` ; avec couverture : `npx ng test <projet> --watch=false --coverage` ; analyse : `npx ng lint` | Non |
| **Mobile** | `Healthy.Mobile.Core.Tests` (xUnit, Shouldly) et `Healthy.Mobile.ArchitectureTests` (NetArchTest), solution `Healthy.Mobile/Healthy.Mobile.slnx` hors de `healthy.slnx` | `dotnet test Healthy.Mobile/tests/Healthy.Mobile.Core.Tests` ; `dotnet test Healthy.Mobile/tests/Healthy.Mobile.ArchitectureTests` | Non |

- **Couverture du contrat (D9)** : `ContractCoverageTests` (un par `*.Api.Tests` et pour la Gateway) compare les routes exposées à `docs/api-reference/openapi.yaml` (`x-service`) et à `Contract/legacy-endpoints.txt` ; une nouvelle route doit d'abord entrer au contrat. La liste figée est triée et ne fait que décroître.
- Les tests unitaires et d'architecture se lancent sans Docker ; le filtre `Category=Integration` désigne les tests qui ont besoin de Docker.
- **Docker sous Windows avec WSL** : si Docker n'est disponible que sous WSL, copier le dépôt hors de `/mnt/c` sans `bin`, `obj` ni `node_modules` (`rsync -a --exclude bin --exclude obj --exclude node_modules`), puis lancer les commandes d'intégration dans WSL (par exemple `wsl bash -lc 'cd ~/hs-it/Healthy.Shared && dotnet test --filter "Category=Integration"'`).
- Les E2E acceptent les deux modes d'authentification de la pile (`E2E__AuthMode`) : voir le [README de Healthy.E2E](Healthy.E2E/README.md).
- Les seuils de couverture (par solution .NET, dont `Mobile.Core`, et lignes et branches pour les quatre projets web) suivent la règle du cliquet : ils ne baissent jamais (voir [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md)).
- Tests : xUnit, Shouldly et Moq, nommage `Given_When_Then` ; les tests d'intégration portent `[Trait("Category", "Integration")]` et utilisent des noms d'exchange et de file uniques (jamais `healthy.exchange`).

## Autorisation (RBAC)

Les API appliquent un **contrôle d'accès par rôles** dans tous les modes : avec Keycloak (émetteurs renseignés), les rôles viennent du jeton ; en `Development` sans émetteur, ils viennent de `Authentication:Development:Roles` (séparés par des virgules, `admin` par défaut). La liste des rôles, le catalogue des politiques d'autorisation, la matrice complète (rôle par ressource), les endpoints anonymes et les modes d'authentification sont dans [docs/SECURITE.md](docs/SECURITE.md) ; ils ne sont pas dupliqués ici.

- **Rôles** (rôles du realm Keycloak `professionals`) : `admin`, `doctor`, `nurse`, `receptionist`, `billing_staff` (hérités, temporaires jusqu'à la migration des routes vers les politiques POL-1xx) et les rôles cibles (`professional`, `platform_admin`, `verifier`, `support`, `moderator`) ; le realm `patients` porte le rôle `patient`. Les attribuer aux utilisateurs dans l'administration de Keycloak (Realm, Users, utilisateur, Role mapping). Un compte sans rôle métier ne donne accès à aucune ressource (le rôle `user` du realm `healthy` est supprimé).
- **Jeton** : Keycloak doit inclure les rôles dans le jeton d'accès (rôles du realm dans `realm_access.roles` ou rôles du client dans `resource_access.<audience>.roles`). La transformation de claims partagée les convertit en claims `Role` d'ASP.NET Core. Vérifier que le client dispose du scope par défaut qui ajoute les rôles (par exemple `roles` ou `role_list`).
- **Audience** : `Authentication:Audience` (`healthy-api`) est obligatoire dès que `Authority` est renseignée (voir le [démarrage rapide](#démarrage-rapide-première-installation)).
- **Endpoints anonymes** : `/health` est anonyme sur toutes les API (sondes et health checks de la Gateway). Swagger et les documents OpenAPI des API sont anonymes et servis en `Development` uniquement ; le Swagger de la Gateway est soumis à la politique de repli (voir docs/SECURITE.md, § 4).

## Configuration

Chaque microservice a ses propres fichiers `appsettings.json` et `appsettings.Development.json`. Les réglages courants :

- chaînes de connexion aux bases de données ;
- Redis (facultatif) : `Redis:ConnectionString` (par exemple `localhost:6379`) et `Redis:InstanceName` (préfixe des clés). Utilisé par la Gateway et par tout service qui enregistre `AddRedisDistributedCache` de `Healthy.Shared.Infrastructure.Caching` ;
- **Établissement actif (itération 09)** : l'en-tête `X-Establishment-Id` désigne l'établissement de la requête. La Gateway le supprime sur une requête anonyme, répond `400 establishment.invalid_id` s'il n'est pas un UUID et `403 establishment.not_member` s'il est absent du claim `establishments` du jeton ; les services revérifient. En `Development`, `Authentication:Development:Establishments` (UUID séparés par des virgules) alimente ce claim. Absent, aucun établissement n'est actif (aucune ligne multi-établissements n'est visible). Voir [docs/SECURITE.md](docs/SECURITE.md), § 5 ;
- **Format des erreurs (C11)** : les erreurs des API et de la Gateway sont des `application/problem+json` avec `type` (`https://healthy.ci/problems/<code>`), `code` stable `<domaine>.<raison>`, `category` et `correlationId`, y compris pour les réponses autrefois sans corps (401, 403, 404 de routage, 405 ; 502 et 504 du proxy à la Gateway). Le message, le type et la pile d'une exception ne sont **jamais** renvoyés, quel que soit l'environnement (Development compris) : ils sont journalisés avec le `correlationId` (décision du 03/12/2026). **Limite restante** : les statuts 415, 429 (limitation de débit) et 503 du disjoncteur de la Gateway restent sans corps. Le Dashboard traduit `errors.<code>` quand la clé existe et, pour les codes génériques (`common.validation`, `common.conflict`…), ajoute le `detail` de l'API au message traduit ;
- **Idempotence des écritures** : les actions annotées `[Idempotent]` exigent l'en-tête `Idempotency-Key` (UUID) : `400 idempotency.key_required` ou `idempotency.key_invalid` sinon ; la clé est propre à l'utilisateur, à l'établissement actif (`X-Establishment-Id`), à la méthode, au chemin et à la chaîne de requête (la même clé dans un autre établissement n'est pas rejouée) ; un rejeu identique renvoie la même réponse (en-tête `Idempotency-Replayed: true`), un corps différent `422 idempotency.key_reused`, une requête identique en cours `409 idempotency.in_progress` ; les réponses 5xx et les exceptions libèrent la clé. Section `Idempotency` : `ReservationTtlSeconds` (60) et `ResponseRetentionHours` (24). Avec `Redis:ConnectionString` la réservation est partagée entre instances (`SET NX PX`), sans Redis elle est en mémoire (instance unique). Aucune action existante n'est annotée à ce jour ;
- **CORS** : section facultative `Cors`. Absente, toute origine est autorisée (rétrocompatibilité). Présente : `AllowAnyOrigin: true` pour le développement, ou `AllowAnyOrigin: false` et `AllowedOrigins: ["https://votre-frontal.example"]` en production pour que seules les origines listées puissent appeler l'API ;
- **Identifiant de corrélation** : chaque requête reçoit un identifiant de suivi. La Gateway et toutes les API utilisent l'en-tête `X-Correlation-ID` : si le client l'envoie, cette valeur est propagée, sinon un identifiant est généré. Le même identifiant est transmis aux API backend et renvoyé dans la réponse, ce qui permet de corréler les journaux de la Gateway et des services. Le code backend peut résoudre `ICorrelationIdAccessor` pour lire l'identifiant de la requête courante. **Journalisation structurée** : l'identifiant de corrélation est ajouté à la portée de journalisation de chaque requête (middleware) et figure dans les journaux de commandes et de requêtes écrits par le décorateur de journalisation et dans les journaux d'exceptions globales. Les noms standard des propriétés de journal (`CorrelationId`, `RequestName`, `RequestId`, `ElapsedMilliseconds`, `EventType`, `MessageId`) sont définis dans `Healthy.Shared.Application.Logging.LogPropertyNames` pour que les destinations (Elasticsearch, Seq, etc.) reçoivent des champs cohérents ;
- **Traçage distribué et métriques (OpenTelemetry)** : toutes les API et la Gateway utilisent OpenTelemetry pour les traces et les métriques. **Traçage** : les requêtes HTTP (entrantes et sortantes) sont instrumentées automatiquement. La publication et la consommation RabbitMQ propagent le contexte de trace W3C par les en-têtes du message : une même trace peut couvrir HTTP, l'écriture dans l'outbox, la publication par le processeur de l'outbox, RabbitMQ, la consommation et le handler. Le contexte de trace est conservé dans l'outbox à l'enregistrement et restauré à la publication. **Métriques** : l'instrumentation ASP.NET Core et HttpClient produit le nombre et la durée des requêtes (par exemple `http.server.duration`) ; l'export est le même que pour les traces (OTLP et/ou console). Réglages par application : `OpenTelemetry:ServiceName` (nom de l'API par défaut), `OpenTelemetry:DeploymentEnvironment` (facultatif ; à défaut, `ASPNETCORE_ENVIRONMENT` ou `DOTNET_ENVIRONMENT`, pour filtrer par environnement dans la destination), `OpenTelemetry:OtlpEndpoint` (par exemple `http://localhost:4318` ; renseigné, l'export console est désactivé par défaut), `OpenTelemetry:EnableConsoleExporter` (à défaut : vrai sans point de terminaison OTLP, faux avec). La table d'outbox a des colonnes facultatives `TraceParent` et `TraceState` : appliquer la migration `AddOutboxTraceContext` dans chaque contexte qui utilise l'outbox (Appointment, Billing, Patient, Staff, Inventory, MedicalRecords) ;
- points d'accès des services ;
- paramètres d'authentification et d'autorisation (`Authentication:Realms:*:Authority`, `Authentication:Audience`, `Authentication:Development:Roles`) ;
- configuration de la journalisation.

### Pipeline CQRS à décorateurs

Les commandes et les requêtes passent par un pipeline de décorateurs, sans bibliothèque de médiation. Les abstractions (`ICommand`, `ICommand<TResult>`, `IQuery<TResult>`, `ICommandHandler<,>`, `IQueryHandler<,>`, `IDomainEventHandler<>`) sont dans `Healthy.Shared.Application.Cqrs` et la méthode d'un handler est `HandleAsync`.

- **Pipeline** : Logging, puis Validation (FluentValidation), puis Retry, puis le handler pour les **commandes** ; Logging, puis Validation, puis le handler pour les **requêtes** (pas de Retry). `services.AddCqrsHandlers(assembly)` enregistre les handlers de la couche Application et les décore (un seul appel par collection de services).
- **Injection** : les handlers sont injectés sous leur forme à deux paramètres de type (`ICommandHandler<X, Result>`, même pour une commande sans résultat) et par `[FromServices]` dans les actions des contrôleurs ; chaque API a un test `FromServicesResolutionTests` qui vérifie leur résolution.
- **Nouvelles tentatives applicatives** : le décorateur de retry s'applique aux commandes uniquement. Les opérations critiques (toutes les commandes) utilisent un pipeline Polly de nouvelles tentatives au niveau applicatif, en plus de celles d'EF Core pour la base de données. Les échecs transitoires (par exemple connexion ou délai Npgsql, `DbUpdateException` à cause interne transitoire) sont retentés avec une temporisation croissante (backoff exponentiel) et une gigue. Section de configuration facultative `ApplicationRetry` : `MaxRetryAttempts` (3 par défaut), `InitialDelayMs` (500 par défaut).
- **Résultats et erreurs** : les cas d'échec métier sont des `Result` / `Error`, non des exceptions.

## Communication entre les services

Les services communiquent par :

- **API REST** : HTTP/HTTPS pour la communication synchrone ;
- **File de messages (RabbitMQ)** : pour les événements d'intégration asynchrones. Les services publient sur l'exchange `healthy.exchange` (type topic) avec des routing keys (par exemple `patient.created`, `appointment.booked`).

### Événements d'intégration

Le [catalogue des événements](docs/events/catalogue-evenements.md) est le contrat de référence : il liste les événements publiés avec leur producteur et leur routing key (§ 2.1 et § 6), les abonnements (files, handlers, § 2.2 et § 6), l'enveloppe des messages (§ 3), la fiche de chaque événement (§ 4) et les garanties de livraison avec leurs limites connues (§ 5). Il n'est pas dupliqué ici ; quelques exemples suivent.

| Événement | Consommateur | Effet |
| --- | --- | --- |
| `patient.created` | MedicalRecords | Crée un dossier médical initial « Registration » (au plus un par patient). |
| `patient.created`, `billing.invoice.created` | Notification | Deux abonnements, un par routing key : une notification est créée pour chaque événement. |

### Absence de transaction distribuée (choix de conception)

Les flux entre services n'utilisent **pas** de transaction distribuée (ni validation en deux phases, ni coordinateur de saga). C'est volontaire : chaque service valide sa propre transaction de base de données, et les effets entre services passent par la messagerie, de façon asynchrone.

**Garanties sur lesquelles on s'appuie** (détail et limites : [catalogue des événements](docs/events/catalogue-evenements.md), § 5) :

| Sujet | Mécanisme |
| --- | --- |
| **Producteur** : événement non perdu après la validation | **Outbox transactionnelle** : l'événement est écrit dans la même transaction de base de données que les données métier ; un processeur en arrière-plan le publie ensuite. La ligne n'est marquée « traitée » qu'après la **confirmation du courtier** (publisher confirms) ; un échec ou un refus laisse la ligne en attente pour une nouvelle tentative, avec le même `MessageId`. Un bail évite que deux instances publient la même ligne. |
| **Consommateur** : messages dupliqués ou rejoués | **Idempotence** : chaque message est réservé (claim d'idempotence) avant traitement, et chaque handler est idempotent par une clé métier (par exemple Notification déduplique ses envois). Une livraison au moins une fois est donc sans danger : « sans doublon d'effet ». |
| **Consommateur** : message en échec répété | **Nouvelles tentatives différées puis file de messages en échec (dead-letter queue, DLQ)** : après un nombre configuré de tentatives, le message est copié dans la DLQ pour ne pas bloquer le reste de la file ; l'exploitation peut l'inspecter, corriger la cause et le rejouer ([docs/RUNBOOKS.md](docs/RUNBOOKS.md)). |

Pour tout nouveau flux d'intégration, garder **une transaction par service** et des handlers d'événements **idempotents**, pour que ces garanties tiennent.

### Cohérence à terme (flux entre services)

Les flux qui traversent plusieurs services par événements d'intégration sont **asynchrones et cohérents à terme** : le service producteur valide son état et met l'événement en file ; le service consommateur le traite plus tard. Il ne faut pas supposer qu'un effet est immédiatement visible dans un autre service.

#### Délai attendu

- **Typique** : de quelques centaines de millisecondes à quelques secondes. Le délai est la somme de : (1) la scrutation et la publication par le processeur de l'outbox (`OutboxProcessor:IntervalSeconds`, 5 s par défaut), (2) la livraison par le courtier, (3) la prise en charge par le consommateur et l'exécution du handler.
- **Sous charge ou après une panne** : plus long (file d'attente en retard, nouvelles tentatives). La DLQ et les colonnes `Error` et `ProcessedAtUtc` de l'outbox aident à diagnostiquer les messages bloqués ou en échec.

#### Comportement attendu

| Flux | À prévoir |
| --- | --- |
| **Rendez-vous réservé, annulé ou déplacé, puis Notification** | Le rendez-vous est confirmé tout de suite par Appointment ; le SMS et la notification de l'application partent ensuite (tâche d'envoi toutes les 15 secondes). |
| **Fiche publiée, puis Appointment** | La fiche n'est réservable qu'après réception de `directory.listing-changed` par la projection `listings`. |
| **Patient créé, puis MedicalRecords** | Un dossier médical initial « Registration » est créé de façon asynchrone ; il peut ne pas être visible juste après la création du patient. |

#### Conséquences de conception

- **API et interfaces** : ne pas compter sur la visibilité d'un effet inter-services dans la même requête ou dans la suivante. Préférer l'interrogation périodique, le rafraîchissement ou un état « en attente » pour afficher des données qui dépendent du traitement d'un événement par un autre service.
- **Idempotence** : les consommateurs sont conçus pour qu'une livraison en double ne produise pas d'effet en double (par exemple un envoi déjà planifié pour le même événement n'est pas créé de nouveau).
- **Échecs** : si un consommateur échoue de façon répétée, le message est déplacé dans la DLQ (voir [Résilience de la messagerie](#résilience-de-la-messagerie-nouvelles-tentatives-et-idempotence)). L'effet inter-services n'a pas lieu tant que le message n'est pas réparé et retraité (ou republié). Surveiller les DLQ et les erreurs de l'outbox.

### Consommation d'événements (ajouter un consommateur)

Un service consomme des événements RabbitMQ en :

1. implémentant `IIntegrationEventHandler<TEvent>` (de `Healthy.Shared.Application`) pour le type d'événement d'intégration ;
2. dans le `DependencyInjection` de la couche Infrastructure du service, enregistrant le handler et appelant `AddIntegrationEventConsumer(config => config.AddSubscription<TEvent>("nom-de-file", "routing.key"))`.

**Exemple** : MedicalRecords consomme `patient.created`. Quand un patient est créé, MedicalRecords crée son dossier initial « Registration ». File : `medicalrecords.patient.created`, routing key : `patient.created`. Vérifier que `ConnectionStrings:RabbitMQ` est renseigné dans la configuration du service consommateur. Toute évolution d'un événement, d'une file ou d'une garantie est d'abord consignée dans le catalogue des événements.

### Résilience de la messagerie, nouvelles tentatives et idempotence

- **Producteur** : le producteur RabbitMQ (`RabbitMQMessagePublisher`) garde une fabrique de connexions et recrée la connexion quand elle tombe (redémarrage du courtier, partition réseau). La récupération automatique du client est activée ; à la fermeture de la connexion, le canal est invalidé puis recréé à la publication suivante. La connexion est établie à la première publication, et non au démarrage : un courtier arrêté n'empêche pas l'application de démarrer. Les publications sont retentées (Polly, temporisation croissante) en cas d'échec transitoire.
- **Outbox transactionnelle (évite la publication après validation)** : pour ne pas valider la base puis échouer à publier (ce qui laisserait le système incohérent), **ne pas publier d'événement d'intégration dans le chemin de la requête après la validation**. Utiliser l'outbox : les événements d'intégration sont écrits dans une table `OutboxMessages` dans la **même transaction** que les données métier. Le handler de commande répartit les événements de domaine puis appelle `IUnitOfWork.SaveChangesAsync()` : les handlers d'événements de domaine écrivent donc dans l'outbox par `IOutboxWriter` avant la validation unique. Un processeur en arrière-plan lit ensuite les lignes non traitées et les publie dans RabbitMQ ; si la publication échoue, l'événement n'est **pas perdu** (il reste dans l'outbox pour une nouvelle tentative). Utiliser `IOutboxWriter` dans les handlers d'événements de domaine ; ne pas y injecter `IMessagePublisher`. Le processeur s'enregistre par `AddOutboxProcessor(configuration)`.
- **Politique d'échec de l'outbox** : le processeur retente à chaque scrutation les publications en échec. `OutboxProcessor:MaxPublishAttempts` (défaut 0 = illimité) permet de plafonner : au-delà de ce nombre d'échecs par message, la ligne n'est plus retentée (elle reste avec `Error` renseigné, pour l'exploitation et la supervision). La taille du lot et l'intervalle se règlent par `OutboxProcessor:BatchSize` (50 par défaut, plafonné à 100) et `OutboxProcessor:IntervalSeconds`. Les lignes sont réservées par un bail (`OutboxProcessor:LeaseSeconds`, défaut 60, strictement positif) : plusieurs instances d'un même service peuvent tourner côte à côte (bail posé avec `FOR UPDATE SKIP LOCKED`), et une publication qui dépasse la moitié du bail est annulée, la ligne étant reprise à l'expiration du bail.
- **Consommateur : nouvelles tentatives et DLQ** : un message en échec est **retenté avec un délai** : le consommateur publie une copie confirmée dans une file de retry par palier `<file>.retry.<délai en ms>ms` (file à TTL qui renvoie le message dans la file principale), par défaut après 5 s, 30 s puis 2 min (`WithRetryDelays(...)`). Le compteur de nouvelles tentatives voyage dans l'en-tête `x-retry-count` : il survit aux redémarrages et fonctionne entre instances. `MaxRetryCount` (défaut 3) est le nombre de nouvelles tentatives **après** la première : un handler est donc appelé au plus 4 fois. Une fois les nouvelles tentatives épuisées, une copie confirmée part dans la **DLQ** `<file>.dlq` (par exemple `medicalrecords.patient.created.dlq`) avec les en-têtes `x-retry-count` et `x-last-error`, puis l'original est acquitté ; un message illisible part directement en DLQ, sans nouvelle tentative. La copie est confirmée par le courtier **avant** l'acquittement de l'original : aucun message n'est perdu entre les deux. Si la file cible a disparu, l'hôte la redéclare et retente la copie une fois (voir le catalogue). Un message de la DLQ se rejoue en le republiant (procédure dans [docs/RUNBOOKS.md](docs/RUNBOOKS.md)) ; voir [docs/events/catalogue-evenements.md](docs/events/catalogue-evenements.md), section 5. Se configure par `WithMaxRetryCount(n)`, `WithRetryDelays(...)`, `WithDeadLetterQueue(false)` ou `WithDeadLetterQueueSuffix(".dlq")` sur le builder.
- **Consommateur : idempotence** : le consommateur **réserve** chaque message (claim d'idempotence, par `MessageId` stable ou, à défaut, par empreinte du corps) avant de le traiter, pour qu'une seule instance le traite ; un message déjà **traité** est acquitté sans retraitement, alors qu'un message dont le claim est encore **en cours** (autre instance, ou instance plantée) n'est jamais acquitté sans traitement : il passe par la file de retry du premier palier sans consommer de nouvelle tentative, puis est traité quand le claim a expiré. Une indisponibilité du magasin ne perd pas le message (remise en file après un délai ; l'échec de libération d'un claim ne bloque ni la nouvelle tentative ni la DLQ). En cas d'échec du handler, le claim est retiré pour que le message puisse être redélivré. Le magasin des messages traités est **durable par défaut** : `AddIntegrationEventConsumer` enregistre `ProcessedMessageStoreEfCore` dès qu'un `IProcessedMessageStoreDbContext` est enregistré (ajouter la table `ProcessedIntegrationMessages` et lancer une migration), et échoue au démarrage sinon ; le magasin en mémoire ne sert qu'aux tests (`WithProcessedMessageStore<ProcessedMessageStoreInMemory>()`). Le claim est atomique (`INSERT … ON CONFLICT`), dure 5 minutes (`ProcessedMessages:ClaimTtlMinutes`) et est prolongé à 7 jours une fois le message traité (`ProcessedMessages:ProcessedTtlDays`) ; les lignes expirées sont purgées toutes les heures (`ProcessedMessages:PurgeIntervalMinutes`). Un handler qui lève `PermanentIntegrationEventException` envoie le message directement en DLQ, sans nouvelle tentative. L'idempotence se désactive par `WithIdempotency(false)` si nécessaire.

**Exemple (options personnalisées)** : `AddIntegrationEventConsumer(config => config.WithMaxRetryCount(5).WithIdempotency(true).AddSubscription<PatientCreatedIntegrationEvent>("medicalrecords.patient.created", "patient.created"))`.

## Directives de développement

1. **Indépendance des services** : chaque microservice doit pouvoir se déployer indépendamment.
2. **Contrats d'API** : définir des contrats d'API clairs entre les services.
3. **Gestion des erreurs** : appliquer une gestion des erreurs cohérente (`Result` / `Error` dans le domaine et l'application, ProblemDetails dans les API).
4. **Journalisation** : utiliser une journalisation structurée pour une meilleure observabilité.
5. **Tests** : écrire des tests unitaires, d'architecture et d'intégration pour chaque service (voir [Tests](#tests)).
6. **Documentation** : tenir la documentation des API à jour (commentaires XML en français).

## Liste de contrôle production et déploiement

À utiliser pour un déploiement en préproduction ou en production. Le dépôt et la configuration par défaut visent le développement local ; la production exige une configuration explicite et aucun secret dans le dépôt. Les risques restants sont listés dans [docs/RISKS_AND_IMPROVEMENTS.md](docs/RISKS_AND_IMPROVEMENTS.md).

### Secrets et configuration

| À faire | À ne pas faire |
| --- | --- |
| **Stocker les secrets hors du dépôt.** Utiliser des variables d'environnement, un gestionnaire de secrets (Azure Key Vault, HashiCorp Vault, secrets Kubernetes, etc.) ou l'injection de configuration de votre plateforme. | Valider des chaînes de connexion, mots de passe ou clés d'API dans `appsettings.json` ou `.env`. |
| **Surcharger en production** : `ConnectionStrings:DefaultConnection`, `ConnectionStrings:RabbitMQ`, `Redis:ConnectionString`, `Authentication:Realms:Patients:Authority`, `Authentication:Realms:Professionals:Authority`, `Authentication:Audience` et toute autre valeur sensible. | S'appuyer sur les valeurs par défaut (`localhost`, `postgres/postgres`, `guest:guest`) en production. |
| Utiliser des **identifiants forts** pour la base et le courtier et restreindre l'accès réseau à PostgreSQL et RabbitMQ. | Utiliser `postgres`/`postgres` ou `guest`/`guest` en production. |
| Préférer **une seule source de configuration** (par exemple les variables d'environnement) pour déployer la même image avec un environnement différent par plateforme. | Mélanger des URL de production en dur dans `appsettings` et des secrets uniquement en variables d'environnement (source d'erreurs). |

**Réglages sensibles à externaliser** : chaînes de connexion aux bases, chaîne de connexion RabbitMQ, chaîne de connexion Redis (si utilisé), URLs des autorités des deux realms (`Authentication:Realms:*:Authority`, ou d'un autre fournisseur d'identité) et audience, clés d'API et de signature éventuelles.

### CORS

| Environnement | Configuration |
| --- | --- |
| **Développement** | `Cors:AllowAnyOrigin: true`, ou omettre la section (toute origine est alors autorisée). |
| **Production** | Renseigner `Cors:AllowAnyOrigin: false` et `Cors:AllowedOrigins: ["https://votre-frontal.example", "https://admin.example"]` pour chaque API et pour la Gateway que le navigateur appelle. **Ne pas** autoriser toutes les origines (`*`) en production. |

Appliquer ces réglages à la **Gateway** (le navigateur l'appelle) et à toute API qui pourrait être appelée directement par un navigateur. Les appels de service à service (Gateway vers API) ne passent pas par le CORS du navigateur.

### Authentification et autorisation

| Point | Action |
| --- | --- |
| **Activer l'authentification en production** | Renseigner `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` avec les URLs des realms de votre Keycloak (ou fournisseur OIDC) de production (par exemple `https://auth.example/realms/professionals`) **et** `Authentication:Audience` avec l'audience de l'API (`healthy-api`) : l'audience est obligatoire dès qu'un émetteur est renseigné, sinon le démarrage échoue. Sans émetteur, et dans `Development` uniquement, les requêtes sont authentifiées comme une identité de développement (rôles de `Authentication:Development:Roles`, `admin` par défaut) avec les mêmes politiques ; hors `Development`, l'application refuse de démarrer sans au moins un émetteur. |
| **HTTPS** | Utiliser HTTPS pour la Gateway et toutes les API. Configurer Kestrel ou le reverse proxy (terminaison TLS sur le répartiteur de charge, par exemple) et rediriger HTTP vers HTTPS si nécessaire. |
| **Keycloak / fournisseur d'identité** | Créer les realms `patients` et `professionals` et leurs clients de production (clients publics avec PKCE, aucun *password grant*), déployer le fournisseur « OTP SMS » avec un adaptateur d'agrégateur SMS réel (le simulateur n'est pas activé en production) ; vérifier que les rôles figurent dans le jeton d'accès (rôles du realm ou du client) pour que les politiques d'autorisation s'appliquent. Restreindre l'administration de Keycloak, ne pas importer les realms de développement (`docker/keycloak/realm-patients.json`, `realm-professionals.json`) et éviter les identifiants par défaut. |
| **Swagger / OpenAPI** | Désactiver ou protéger Swagger en production : il n'est servi qu'en `Development` ; ne pas l'activer ailleurs, ou le placer derrière une authentification ou un VPN. |

### Découverte de services et topologie

Le système n'inclut **pas** de client de découverte de services (Consul, découverte Kubernetes, etc.). Les URL des backends sont configurées explicitement.

| Composant | À configurer |
| --- | --- |
| **Gateway** | `ReverseProxy:Clusters` dans la configuration de la Gateway : chaque cluster (par exemple `patient-api`, `billing-api`) doit avoir `Destinations:default:Address` à l'**URL de production** de l'API (par exemple `https://patient-api.example` ou `https://internal-gateway/svc/patient`). Remplacer les adresses `localhost` par les vraies. |
| **API** | Chaque API doit être joignable à l'URL que la Gateway utilise. Aucun protocole de découverte n'est nécessaire : utiliser la configuration ou l'environnement (par exemple `ReverseProxy__Clusters__patient-api__Destinations__default__Address=https://patient-api.internal`). |
| **Bases de données et RabbitMQ** | Chaque API a besoin des bons `ConnectionStrings:DefaultConnection` et `ConnectionStrings:RabbitMQ` pour l'environnement (PostgreSQL et RabbitMQ gérés, par exemple). Vérifier que le réseau et les groupes de sécurité autorisent les API à les joindre. |
| **Santé et sondes** | Le `/health` de la Gateway sonde le `/health` de chaque backend. Vérifier que les URL des backends dans la configuration de la Gateway sont celles utilisées pour les sondes (et que les endpoints de santé sont joignables depuis la Gateway). |

Pour Kubernetes ou équivalent : déployer chaque API et la Gateway comme des charges de travail séparées, injecter la configuration par ConfigMaps et secrets, et fixer les adresses des clusters sur les URL de services internes (par exemple `https://patient-api:443`).

### Autres points pour la production

- **Journalisation** : envoyer les journaux vers une destination centrale (Elasticsearch, Seq, journalisation du cloud). Utiliser la journalisation structurée et les noms de propriétés standard (voir [Configuration](#configuration)) ; régler le niveau de journalisation (`Information` ou `Warning` en production, par exemple).
- **Traçage** : renseigner `OpenTelemetry:OtlpEndpoint` avec votre collecteur OTLP (Jaeger, Grafana Tempo, etc.) pour exporter les traces ; laisser l'export console désactivé (c'est le défaut quand OTLP est renseigné).
- **Rate limiting** : revoir la section `RateLimiting` de chaque service ; ajuster `PermitLimit` et `WindowSeconds` à la charge de production, ou n'utiliser `Disabled: true` que si la limitation est faite ailleurs.
- **Migrations** : lancer les migrations EF Core dans le cadre du déploiement ou d'un job de migration dédié (le job `migrations` de `docker-compose.full.yml` en est un exemple) ; les API n'appliquent pas les migrations au démarrage.

## Dépannage

### Conflits de ports

Les ports 5432, 5672, 15672, 6379 et 8080 doivent être libres pour Docker. S'ils sont utilisés, arrêter le processus en cause ou changer le port hôte dans `docker-compose.yml`. Pour Redis, définir `REDIS_PORT` dans `.env` (par exemple `REDIS_PORT=6380`) et faire pointer `Redis:ConnectionString` vers `localhost:6380`.

### Problèmes de connexion à la base

1. Vérifier que Docker tourne et que `docker compose up -d` a été lancé.
2. Vérifier que les migrations ont été appliquées (voir [Lancer les migrations de bases de données](#3-lancer-les-migrations-de-bases-de-données)).
3. Les chaînes de connexion de chaque `appsettings.json` d'API utilisent `Host=localhost;Port=5432;Database=<ServiceDb>;Username=healthy_app;Password=healthy_app_dev`. Si `.env` a été modifié (`HEALTHY_DB_APP_PASSWORD`), vérifier que le mot de passe correspond. Une base créée avant l'itération 09 (rôles non séparés) se convertit par le runbook « Séparation des rôles PostgreSQL » de [docs/RUNBOOKS.md](docs/RUNBOOKS.md), ou en recréant le volume.

### Migrations EF Core

Installer l'outil global EF Core si nécessaire : `dotnet tool install --global dotnet-ef`. Lancer les migrations depuis le dossier du projet **Api** de chaque service, avec `--project` pointant vers le projet **Infrastructure**. Sous Windows, si le bloc de plusieurs commandes échoue, lancer chaque ligne `cd ... && dotnet ef database update ...` séparément (ou utiliser Git Bash ou WSL).

### Découverte de services et URL

En développement local, la Gateway et les `appsettings` utilisent des URL `localhost`. En production, configurer explicitement les adresses des backends (voir [Découverte de services et topologie](#découverte-de-services-et-topologie)).

## Contribuer

1. Créer une branche de fonctionnalité.
2. Faire les modifications.
3. Vérifier que tous les tests passent.
4. Soumettre une pull request.

Les conventions de travail (messages de commit en anglais au format Conventional Commits, documentation et commentaires XML en français) sont décrites dans `CLAUDE.md`.

## Licence

[À préciser]

## Contact

[À renseigner]
