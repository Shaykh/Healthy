# Healthy.Billing

Microservice de facturation du système de gestion hospitalière Seneya (nom de code `Healthy`). Il gère les **factures** des patients : identifiant du patient, numéro généré (`INV-{année}-{numéro sur 5 chiffres}`, par exemple `INV-2026-00001`), statut, montant, devise, dates d'émission et d'échéance, description et, le cas échéant, rendez-vous d'origine (`AppointmentId`). Il consomme les événements de rendez-vous terminé et annulé pour créer ou annuler la facture brouillon correspondante, et publie des événements à la création et à la mise à jour d'une facture.

## Structure

```text
Healthy.Billing/
├── Healthy.Billing.slnx
├── src/
│   ├── Healthy.Billing.Api/             # Contrôleur, configuration, health checks
│   ├── Healthy.Billing.Application/     # CQRS à décorateurs : commandes, requêtes, DTO, validateurs, handlers d'événements de domaine et d'intégration
│   ├── Healthy.Billing.Domain/          # Agrégat Invoice, statuts, règles monétaires, événements de domaine
│   └── Healthy.Billing.Infrastructure/  # EF Core, PostgreSQL, repository, outbox, consommateur RabbitMQ
└── tests/
    ├── Healthy.Billing.Domain.Tests/
    ├── Healthy.Billing.Application.Tests/
    ├── Healthy.Billing.Infrastructure.Tests/
    ├── Healthy.Billing.Api.Tests/
    ├── Healthy.Billing.ArchitectureTests/
    └── Healthy.Billing.IntegrationTests/   # Docker requis (Testcontainers)
```

Les conventions communes (pipeline CQRS à décorateurs, outbox, `Result` / `Error`) sont décrites dans le [README racine](../README.md) et dans `CLAUDE.md`.

## Exécution

```bash
dotnet run --project Healthy.Billing/src/Healthy.Billing.Api/Healthy.Billing.Api.csproj
```

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5170> |
| HTTPS | <https://localhost:7012> |
| Swagger (environnement `Development` uniquement) | <http://localhost:5170/swagger> |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5170 (le conteneur écoute sur 8080) |

L'infrastructure (PostgreSQL, RabbitMQ) doit tourner : `docker compose up -d` à la racine du dépôt.

## Configuration

Fichier `src/Healthy.Billing.Api/appsettings.json` :

- `ConnectionStrings:DefaultConnection` : base PostgreSQL `HealthyBilling` (`localhost:5432` par défaut) ;
- `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` (`healthy.exchange`) : publication et consommation des événements ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5 ;
- `Billing:DraftInvoice:Currency` (`XOF`) et `Billing:DraftInvoice:DefaultAmount` (`0`) : devise et montant de la facture brouillon créée à la fin d'un rendez-vous (validés au démarrage).

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, outbox, magasin des messages traités) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyBilling`. Appliquer les migrations depuis `Healthy.Billing/src/Healthy.Billing.Api` :

```bash
dotnet ef database update --project ../Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données). Un index unique impose **une seule facture par rendez-vous**, tous statuts confondus (catalogue des événements, § 2.3).

## API

Routes de `InvoicesController`, disponibles sous `/api/invoices` et `/api/v1/invoices`. Toutes exigent la politique `RequireBillingStaff` (rôles `admin` et `billing_staff`) ; le catalogue des politiques est dans [docs/SECURITE.md](../docs/SECURITE.md), § 2.

| Méthode | Route | Description |
| --- | --- | --- |
| GET | `/api/invoices/{id}` | Obtient une facture par identifiant |
| GET | `/api/invoices` | Liste paginée (paramètres de requête facultatifs : `patientId`, `status`, `page` à 1 par défaut, `pageSize` à 20 par défaut) |
| POST | `/api/invoices` | Crée une facture ; 409 si une facture existe déjà pour l'`AppointmentId` |
| PUT | `/api/invoices/{id}` | Met à jour une facture |
| DELETE | `/api/invoices/{id}` | Suppression logique |

Statuts de facture (`status`) : `Draft` (0), `Issued` (1), `Paid` (2), `Cancelled` (3).

## Événements d'intégration

Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md).

**Publiés** (écrits dans l'outbox par les handlers d'événements de domaine, `IOutboxWriter`) :

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `billing.invoice.created` | Création d'une facture | Notification |
| `billing.invoice.updated` | Mise à jour d'une facture | aucun |

**Consommés** (catalogue, § 2.2) :

| File | Routing key | Effet |
| --- | --- | --- |
| `billing.appointment.completed` | `appointment.completed` | Crée une facture brouillon pour le patient, si le rendez-vous n'en a pas déjà une |
| `billing.appointment.cancelled` | `appointment.cancelled` | Annule la facture brouillon liée au rendez-vous, s'il y en a une |

Chaque file a une file de messages en échec (dead-letter queue, DLQ) `<file>.dlq` ; l'idempotence repose sur le magasin durable des messages traités (table `ProcessedIntegrationMessages`) et sur l'`AppointmentId`. Procédures d'exploitation (inspection et rejeu de la DLQ) : [docs/RUNBOOKS.md](../docs/RUNBOOKS.md).

## Tests

```bash
dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Billing/Healthy.Billing.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).
