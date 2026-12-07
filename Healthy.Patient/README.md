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

Le service publie deux événements, écrits dans l'outbox par les handlers d'événements de domaine (`IOutboxWriter`) ; il n'en consomme aucun. Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md), § 2.1 et § 4.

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
