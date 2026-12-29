# Healthy.E2E

Tests de bout en bout exécutés contre la **pile complète** (Gateway et neuf API en conteneurs, au-dessus de l'infrastructure). Ils détectent les problèmes de configuration et de contrat que les tests unitaires ne voient pas. Le projet n'a aucune référence vers la Gateway ni vers les API : les tests appellent la pile en HTTP.

## Prérequis

- [SDK .NET 10](https://dotnet.microsoft.com/download) (version fixée par `global.json`) ;
- [Docker](https://www.docker.com/) avec la commande `docker compose` : la pile complète est construite par Compose, et les tests de résilience pilotent Compose eux-mêmes (`docker compose stop`, `pause`…) ;
- port 5160 (Gateway) et port 8080 (Keycloak) libres sur l'hôte.

## Exécution (pile complète, recommandée)

Depuis la **racine du dépôt** :

```bash
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
dotnet test Healthy.E2E/Healthy.E2E.slnx                      # mode Keycloak (par défaut)
```

Attendre que `http://localhost:5160/health` réponde 200 avant de lancer les tests (la CI l'attend jusqu'à 450 s). Pour le mode Development (aucun jeton) : redémarrer la pile avec une autorité vide, puis lancer les tests dans ce mode.

```bash
HEALTHY_AUTH_AUTHORITY= HEALTHY_AUTH_AUTHORITY_PATIENTS= docker compose -f docker-compose.yml -f docker-compose.full.yml up -d
E2E__AuthMode=Development dotnet test Healthy.E2E/Healthy.E2E.slnx
```

Les deux modes d'authentification et l'utilisateur de développement sont décrits dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#pile-complète-en-conteneurs-compose--full-) et [docs/SECURITE.md](../docs/SECURITE.md), § 5.

**Pas d'exécution avec des processus hôte.** Les tests exigent que les **sept** backends soient sains (`GET /health` répond 200 avec chaque cluster `Healthy`) et que le nom de service Compose `billing-api` existe : lancer seulement la Gateway et l'API Billing avec `dotnet run` ne suffit plus. Sous Windows, si Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).

## Configuration

Les réglages se lisent, par ordre de priorité : variable d'environnement `E2E__<nom>`, puis `tests/Healthy.E2E.Tests/appsettings.E2E.json` (section `E2E`), puis la valeur par défaut.

- **URL de la Gateway** (`E2E:GatewayBaseUrl` ou `E2E__GatewayBaseUrl`) : `http://localhost:5160` par défaut ; `https://localhost:7011` est possible pour une Gateway lancée hors conteneur (les certificats auto-signés sont acceptés).
- **Mode d'authentification** (`E2E:AuthMode` ou `E2E__AuthMode`) : `Keycloak` (par défaut) ou `Development`. Il doit correspondre à la pile (`HEALTHY_AUTH_AUTHORITY`) ; chaque test attend **un** statut selon le mode.
  - `Keycloak` : le jeton est obtenu **par le processus de test** (la fixture), par *password grant* sur le realm `professionals` (client `healthy-e2e`, seul client autorisé au flux par mot de passe), avec l'utilisateur de développement `e2e-admin` (mot de passe dans `docker/keycloak/realm-professionals.json`) ; il est envoyé en `Authorization: Bearer`. Une requête sans jeton valide reçoit 401. Réglages : `E2E:KeycloakTokenUrl`, `E2E:KeycloakClientId`, `E2E:KeycloakUsername`, `E2E:KeycloakPassword` ; `E2E:BearerToken` (ou `E2E__BearerToken`) impose un jeton déjà obtenu.
  - `Development` : aucun jeton n'est nécessaire (identité de développement de rôle `admin`) ; une requête sans jeton reçoit 200.
- **Parcours de paiement** (`PaymentJourneyE2ETests`, itération 17) : la pile doit être démarrée avec `HEALTHY_PAYMENT_HOLD_MINUTES=2` et `HEALTHY_SIMULATOR_LATE_SUCCESS_SECONDS=210` (défauts de la pile : 15 et 960), sinon le test échoue aussitôt avec ce rappel. Comme le job `e2e` et `scripts/ci-local/ci-local-wsl.sh`.
- **Jeu de recette** : il se connecte par mot de passe seul et s'arrête, avant toute écriture, si un compte qu'il utilise à chaque passage a enregistré un second facteur.
- **Scénarios pilotés par Docker** : les tests de résilience exécutent `docker compose stop|pause|start|unpause billing-api` depuis la racine du dépôt (fichiers `docker-compose.yml` et `docker-compose.full.yml`). `E2E__ComposeProject` fixe le nom du projet Compose s'il diffère du nom du dossier.

## Ce qui est testé

Tous les tests s'exécutent séquentiellement (une seule collection, une fixture partagée), sur la pile complète.

- Santé de la Gateway : `GET /health` répond 200 et chaque backend est `Healthy` ; `GET /health/live` répond 200.
- Relais Gateway vers API (requêtes authentifiées) : `GET /api/invoices`, `/api/v1/invoices`, `/api/patients`, `/api/staff`, `/api/items`, `/api/medicalrecords/patient/{id}` et `/api/v1/notifications` répondent 200 en JSON (MedicalRecords n'a pas de liste à la racine) ; `GET /api/v1/appointments/mine` répond 200 en JSON avec un jeton du realm `patients` (itération 16).
- Route inconnue (par exemple `GET /api/nonexistent`) : 404.
- Forme de la réponse des factures : le JSON a les propriétés `items`, `page`, `pageSize` et `totalCount`.
- ProblemDetails : un patient inconnu donne 404 `application/problem+json` avec `status` et `detail`.
- Identifiant de corrélation : `X-Correlation-ID` envoyé est renvoyé identique dans la réponse.
- Authentification : sans jeton, 401 (Keycloak) ou 200 (Development) ; jeton invalide, 401 (Keycloak) ou 200 (Development) ; jeton valide, 200.
- CRUD patient : POST, GET par identifiant, PUT, DELETE, puis GET 404.
- Parcours inter-services (itération 16) : praticien publié par l'API (compte, profil, justificatifs, établissement, site, acte), plage, attente de la publication de la fiche dans la projection `listings` d'Appointment (D8, sondage borné), patient inscrit par code SMS, réservation `POST /api/v1/appointments`, puis lecture par `GET /api/v1/appointments/mine`.
- Réservation complète (itération 16, `BookingJourneyE2ETests`, CT-16-027) : recherche, fiche, conditions, réservation avec `Idempotency-Key`, SMS (lu dans Mailpit par `MailpitSms`) et notification, Mes rendez-vous, agenda du professionnel, déplacement, annulation, offre à l'inscrit de la liste d'attente puis réservation de l'offre. Praticien et patients neufs.
- Second facteur (itération 16, `SecondFactorSessionE2ETests`) : un compte connecté par mot de passe seul qui devient administrateur d'établissement voit son ancien jeton de rafraîchissement refusé. Mode Keycloak exigé.
- Jeu de recette (catégorie `Seed`, ignorée par défaut) : agenda (itération 15) et réservation (itération 16, `BookingSeedTests`) ; procédure dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).
- Plateforme (itération 12, CT-12-022) : parcours 3.2 de bout en bout (`PlatformJourneyE2ETests`) : compte créé dans le realm `professionals` par le client `healthy-staff-admin`, profil, claims `professional_id` et `establishments` rafraîchis par la synchronisation de Staff, justificatifs déposés par la Gateway vers Compliance (MinIO), vérification par `platform-verifier`, établissement, site, acte, vérification de l'établissement jusqu'à l'état `published`, e-mails lus par l'API de Mailpit (`E2E:MailpitBaseUrl`, `http://localhost:8025` par défaut ; `E2E:StaffAdminSecret` pour le secret de développement) ; routes de la plateforme sans jeton : 401.
- Résilience : `docker compose stop billing-api` donne `/health` 503, puis 200 après `start` ; `pause billing-api` (backend lent) donne 504 après le délai d'activité du cluster (30 s), puis la pile est rétablie par `unpause`.

## Intégration continue

Le job `e2e` de `.github/workflows/ci.yml` construit et démarre la pile complète, attend `http://localhost:5160/health` (jusqu'à 450 s), puis exécute `dotnet test Healthy.E2E/Healthy.E2E.slnx` en mode Keycloak (`E2E__AuthMode: Keycloak`). Il publie les résultats (`trx-e2e`) et, en cas d'échec, les journaux des conteneurs (`e2e-compose-logs`). Voir [docs/CHAINE_CI_CD.md](../docs/CHAINE_CI_CD.md).

## Pistes de tests supplémentaires

Idées non implémentées :

- **Pagination** : `GET /api/invoices?page=2&pageSize=5` (ou une autre liste) et les filtres facultatifs (`patientId`, `status`).
- **Lecture par identifiant** : `GET /api/invoices/{id}` ou `GET /api/patients/{id}` avec un identifiant valide (200 et champs attendus) puis inexistant (404 et ProblemDetails).
- **400 et ProblemDetails** : `POST /api/patients` avec un corps vide ou invalide, ou une requête de liste invalide (`page=0`, `pageSize=101`).
- **Autres routes versionnées** : `GET /api/v1/patients`, `GET /api/v1/staff`, etc.
- **Swagger** : `GET /swagger` (environnement `Development`) et `GET /swagger/docs/{cluster}.json` (par exemple `billing-api`) : 200 et document OpenAPI valide.
- **Méthode non autorisée** : méthode non prise en charge sur une route connue, 405 le cas échéant.
- **CORS** : `OPTIONS /api/invoices` avec CORS activé et en-têtes `Access-Control-*` attendus.
- **CRUD facture** : POST, GET par identifiant, PUT, DELETE, puis GET 404.
- **Création d'article ou de membre du personnel** : `POST /api/items` ou `POST /api/staff` avec un corps minimal valide.
- **Résilience** : circuit breaker (échecs répétés, 503 de la Gateway), autres backends arrêtés ou lents.

## Structure

- `Healthy.E2E.slnx` : solution qui référence seulement le projet de tests ;
- `tests/Healthy.E2E.Tests/` : projet xUnit (`GatewayE2EFixture`, `GatewayE2ETests`, `GatewayResilienceE2ETests`, `ComposeRunner`, les parcours par domaine (identité, comptes patients, plateforme, agenda, réservation, second facteur) et le dossier `Seed/`).
