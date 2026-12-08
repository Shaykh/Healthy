# Healthy.MedicalRecords

Microservice des dossiers médicaux du système de gestion hospitalière Seneya (nom de code `Healthy`). Il gère les entrées du dossier d'un patient (diagnostics, traitements, notes…) : chaque entrée a un `PatientId`, un type (`RecordType`, texte libre de 50 caractères au plus), un titre, un contenu et une date. Il consomme l'événement de création d'un patient pour ouvrir le dossier initial de type `Registration`, et publie un événement à la création et à la mise à jour d'une entrée.

## Structure

```text
Healthy.MedicalRecords/
├── Healthy.MedicalRecords.slnx
├── src/
│   ├── Healthy.MedicalRecords.Api/             # Contrôleur, configuration, health checks
│   ├── Healthy.MedicalRecords.Application/     # CQRS à décorateurs : commandes, requêtes, DTO, validateurs, handlers d'événements de domaine et d'intégration
│   ├── Healthy.MedicalRecords.Domain/          # Agrégat MedicalRecord, événements de domaine
│   └── Healthy.MedicalRecords.Infrastructure/  # EF Core, PostgreSQL, repository, outbox, consommateur RabbitMQ
└── tests/
    ├── Healthy.MedicalRecords.Domain.Tests/
    ├── Healthy.MedicalRecords.Application.Tests/
    ├── Healthy.MedicalRecords.Infrastructure.Tests/
    ├── Healthy.MedicalRecords.Api.Tests/
    ├── Healthy.MedicalRecords.ArchitectureTests/
    └── Healthy.MedicalRecords.IntegrationTests/   # Docker requis (Testcontainers)
```

Les conventions communes (pipeline CQRS à décorateurs, outbox, `Result` / `Error`) sont décrites dans le [README racine](../README.md) et dans `CLAUDE.md`.

## Exécution

```bash
dotnet run --project Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api/Healthy.MedicalRecords.Api.csproj
```

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5167> |
| HTTPS | <https://localhost:7009> |
| Swagger (environnement `Development` uniquement) | <http://localhost:5167/swagger> (ouvert par le profil de lancement) |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5167 (le conteneur écoute sur 8080) |

L'infrastructure (PostgreSQL, RabbitMQ) doit tourner : `docker compose up -d` à la racine du dépôt.

## Configuration

Fichier `src/Healthy.MedicalRecords.Api/appsettings.json` :

- `ConnectionStrings:DefaultConnection` : base PostgreSQL `HealthyMedicalRecords` (`localhost:5432` par défaut) ;
- `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` (`healthy.exchange`) : publication et consommation des événements ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5.

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, outbox, magasin des messages traités) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyMedicalRecords`. Appliquer les migrations depuis `Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api` :

```bash
dotnet ef database update --project ../Healthy.MedicalRecords.Infrastructure/Healthy.MedicalRecords.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données). Un index unique impose **un seul dossier de type `Registration` par patient** (catalogue des événements, § 2.3).

## API

Routes de `MedicalRecordsController`, disponibles sous `/api/medicalrecords` et `/api/v1/medicalrecords`. Toutes exigent la politique `RequireMedicalRecords` (rôles `admin`, `doctor`, `nurse`) ; le catalogue des politiques est dans [docs/SECURITE.md](../docs/SECURITE.md), § 2.

| Méthode | Route | Description |
| --- | --- | --- |
| GET | `/api/medicalrecords/{id}` | Obtient une entrée par identifiant |
| GET | `/api/medicalrecords/patient/{patientId}` | Liste paginée des entrées d'un patient (paramètres de requête facultatifs : `recordType`, `page` à 1 par défaut, `pageSize` à 20 par défaut) |
| POST | `/api/medicalrecords` | Crée une entrée ; 409 pour un second dossier `Registration` d'un même patient |
| PUT | `/api/medicalrecords/{id}` | Met à jour le titre, le contenu et la date (le type n'est pas modifiable) |
| DELETE | `/api/medicalrecords/{id}` | Suppression logique |

## Événements d'intégration

Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md).

**Publiés** (écrits dans l'outbox par les handlers d'événements de domaine, `IOutboxWriter`) :

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `medicalrecords.record.created` | Création d'une entrée | aucun |
| `medicalrecords.record.updated` | Mise à jour d'une entrée | aucun |

**Consommé** (catalogue, § 2.2) :

| File | Routing key | Effet |
| --- | --- | --- |
| `medicalrecords.patient.created` | `patient.created` | Crée le dossier initial de type `Registration`, s'il n'existe pas déjà pour le patient |

La file a une file de messages en échec (dead-letter queue, DLQ) `medicalrecords.patient.created.dlq` ; l'idempotence repose sur le magasin durable des messages traités (table `ProcessedIntegrationMessages`) et sur la clé métier `PatientId` et type `Registration`. Procédures d'exploitation (inspection et rejeu de la DLQ) : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Tests

```bash
dotnet test Healthy.MedicalRecords/Healthy.MedicalRecords.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.MedicalRecords/Healthy.MedicalRecords.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.MedicalRecords/Healthy.MedicalRecords.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).
