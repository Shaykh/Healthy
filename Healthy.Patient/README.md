# Healthy.Patient

Microservice de gestion des patients du système de gestion hospitalière Seneya (nom de code `Healthy`). Il gère l'enregistrement, le profil et les coordonnées des patients : prénom, nom, date de naissance, e-mail, téléphone, numéro de patient généré (`PAT-{année}-{numéro sur 5 chiffres}`, par exemple `PAT-2026-00001`) et date de dernière activité. Il publie un événement à la création et à la mise à jour d'un patient.

## Structure

```text
Healthy.Patient/
├── Healthy.Patient.slnx
├── src/
│   ├── Healthy.Patient.Api/             # Contrôleur, configuration, health checks
│   ├── Healthy.Patient.Application/     # CQRS à décorateurs : commandes, requêtes, DTO, validateurs, handlers d'événements de domaine
│   ├── Healthy.Patient.Domain/          # Agrégat Patient, événements de domaine
│   └── Healthy.Patient.Infrastructure/  # EF Core, PostgreSQL, repository, outbox
└── tests/
    ├── Healthy.Patient.Domain.Tests/
    ├── Healthy.Patient.Application.Tests/
    ├── Healthy.Patient.Infrastructure.Tests/
    ├── Healthy.Patient.Api.Tests/
    ├── Healthy.Patient.ArchitectureTests/
    └── Healthy.Patient.IntegrationTests/   # Docker requis (Testcontainers)
```

Les conventions communes (pipeline CQRS à décorateurs, outbox, `Result` / `Error`) sont décrites dans le [README racine](../README.md) et dans `CLAUDE.md`.

## Exécution

```bash
dotnet run --project Healthy.Patient/src/Healthy.Patient.Api/Healthy.Patient.Api.csproj
```

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5165> |
| HTTPS | <https://localhost:7007> |
| Swagger (environnement `Development` uniquement) | <http://localhost:5165/swagger> |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5165 (le conteneur écoute sur 8080) |

L'infrastructure (PostgreSQL, RabbitMQ) doit tourner : `docker compose up -d` à la racine du dépôt.

## Configuration

Fichier `src/Healthy.Patient.Api/appsettings.json` :

- `ConnectionStrings:DefaultConnection` : base PostgreSQL `HealthyPatient` (`localhost:5432` par défaut) ;
- `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` (`healthy.exchange`) : publication des événements ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5.

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, outbox) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyPatient`. Appliquer les migrations depuis `Healthy.Patient/src/Healthy.Patient.Api` :

```bash
dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données).

## API

Routes de `PatientsController`, disponibles sous `/api/patients` et `/api/v1/patients`. Toutes exigent la politique `RequireReceptionistOrAbove` (rôles `admin`, `doctor`, `nurse`, `receptionist`) ; le catalogue des politiques est dans [docs/SECURITE.md](../docs/SECURITE.md), § 2.

| Méthode | Route | Description |
| --- | --- | --- |
| GET | `/api/patients` | Liste paginée (paramètres de requête facultatifs : `search`, `page` à 1 par défaut, `pageSize` à 20 par défaut) |
| GET | `/api/patients/{id}` | Obtient un patient par identifiant |
| POST | `/api/patients` | Crée un patient |
| PUT | `/api/patients/{id}` | Met à jour un patient |
| PATCH | `/api/patients/{id}/last-activity` | Met à jour la date de dernière activité |
| DELETE | `/api/patients/{id}` | Suppression logique |

## Événements d'intégration

Le service publie les deux événements hérités ci-dessous (les événements des comptes patients sont listés en fin de document), écrits dans l'outbox par les handlers d'événements de domaine (`IOutboxWriter`) ; il consomme ses propres événements pour la synchronisation Keycloak (voir « Comptes patients »). Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md), § 2.1 et § 4.

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `patient.created` | Création d'un patient | Notification, MedicalRecords |
| `patient.updated` | Mise à jour d'un patient | aucun |

## Tests

```bash
dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Patient/Healthy.Patient.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).

## Comptes patients (itération 13)

Le service porte désormais le **compte patient** (D6) : la table héritée `Patients` est étendue (sexe, adresse, code commune, contact d'urgence, `KeycloakUserId`, statut, dates de suppression), avec `Coverages` (couvertures déclaratives, `verified = false`, RG-006), `Dependencies` (proches, deux responsables au plus, RG-004) et `DeletionRequests`. Les routes et événements hérités ci-dessus ne changent pas.

- **Routes `self`** (POL-120, `/api/v1/patients/me`) : profil (`GET`/`PUT`, création au premier appel, `patient.underage` sous 18 ans, `missingFields`), proches (`GET`, `POST`, `PUT`/`DELETE` par identifiant, `POST …/{dependentId}/guardians`) et `POST deletion-request`. `[Idempotent]` sur les créations.
- **Support** (POL-193) : `supportSearchAccounts`, `supportGetAccount`, `supportChangePatientPhone`, lus par la vue `support_patient_accounts` (téléphone masqué sauf les deux derniers chiffres) ; chaque consultation et changement publie `patient.admin-action-recorded`.
- **Isolation** : RLS par `app.patient_id` ; accès système à `Patients` par le paramètre de session `app.patient_system` (portée `IPatientSystemAccess`, motifs fermés, jamais actif par défaut).
- **Synchronisation Keycloak** : port `IPatientIdentityAdmin` (adaptateur sur le client confidentiel `healthy-patient-admin` du realm `patients`, secret `HEALTHY_KC_PATIENT_ADMIN_SECRET` ; simulateur pour les tests) déclenché par ses propres événements (files `patient.identity-sync.*`, rejouables depuis la DLQ) : claim `patient_id`, changement de numéro, révocation des sessions, suppression du compte.
- **Suppression de compte** (D10) : effective à +30 jours, annulée par la première requête authentifiée suivante ; tâche de fond horaire `AccountDeletionHostedService` (`FOR UPDATE SKIP LOCKED`) qui anonymise puis publie `patient.account-deleted`.
- **Favoris** (itération 14, D8, US-027) : `listMyFavorites` (`GET /api/v1/patients/me/favorites`), `addFavorite` (`POST`, `[Idempotent]`) et `removeFavorite` (`DELETE /favorites/{favoriteId}`), politique `PatientSelf` (POL-120, `self`). Table `favorites` sous **RLS par `app.patient_id`** (test croisé entre deux patients), unique par cible, **50 au plus** (`409` `patient.favorite_limit_reached`), doublon refusé (`409` `patient.favorite_already_exists`), favori absent ou d'un autre patient : `404` `patient.favorite_not_found`, cible inconnue ou non publiée : `404` `directory.not_found` ; anonymisés avec le compte. Le nom affiché et la disponibilité viennent de la projection **`directory_listings`** (données publiques, hors RLS), alimentée par `directory.listing-changed` ; un favori dont la fiche n'est plus publiée est renvoyé avec `available = false` (RG-028).
- **Événement consommé** (annuaire) : `directory.listing-changed` (projection `directory_listings`).
- **Événements publiés** : `patient.registered`, `patient.profile-updated`, `patient.dependent-*`, `patient.phone-changed`, `patient.deletion-requested`, `patient.deletion-cancelled`, `patient.account-deleted`, `patient.admin-action-recorded` (statut « Réalisé (itération 13) » au [catalogue](../docs/events/catalogue-evenements.md)). Le téléphone ne figure que dans `patient.registered` et `patient.phone-changed` (règle 6.3).
- **Exploitation** : rejeu de la synchronisation et tâche de suppression dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).
