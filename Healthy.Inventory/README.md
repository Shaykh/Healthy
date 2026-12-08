# Healthy.Inventory

Microservice d'inventaire médical du système de gestion hospitalière Seneya (nom de code `Healthy`). Il gère les fournitures, les équipements et le suivi des stocks : un article a un code unique (`ItemCode`), un nom, une description, une catégorie, une quantité, une unité et une quantité minimale (`MinimumQuantity`) ; les réponses portent `IsLowStock`, vrai quand la quantité est inférieure ou égale à la quantité minimale. Il publie un événement à la création et à la mise à jour d'un article.

> **Gelé** depuis le 02/12/2026 (hypothèse H3 de l'[analyse d'écarts](../docs/besoins/analyse-ecarts-et-hypotheses.md)) : le cahier des besoins de la plateforme n'en a pas l'usage (WNT-004 exclut la gestion des stocks pharmaceutiques). Le service est conservé, compilé, testé et audité en CI, sans évolution fonctionnelle.

## Structure

```text
Healthy.Inventory/
├── Healthy.Inventory.slnx
├── src/
│   ├── Healthy.Inventory.Api/             # Contrôleur, configuration, health checks
│   ├── Healthy.Inventory.Application/     # CQRS à décorateurs : commandes, requêtes, DTO, validateurs, handlers d'événements de domaine
│   ├── Healthy.Inventory.Domain/          # Agrégat InventoryItem, événements de domaine
│   └── Healthy.Inventory.Infrastructure/  # EF Core, PostgreSQL, repository, outbox
└── tests/
    ├── Healthy.Inventory.Domain.Tests/
    ├── Healthy.Inventory.Application.Tests/
    ├── Healthy.Inventory.Infrastructure.Tests/
    ├── Healthy.Inventory.Api.Tests/
    ├── Healthy.Inventory.ArchitectureTests/
    └── Healthy.Inventory.IntegrationTests/   # Docker requis (Testcontainers)
```

Les conventions communes (pipeline CQRS à décorateurs, outbox, `Result` / `Error`) sont décrites dans le [README racine](../README.md) et dans `CLAUDE.md`.

## Exécution

```bash
dotnet run --project Healthy.Inventory/src/Healthy.Inventory.Api/Healthy.Inventory.Api.csproj
```

| Accès | Adresse |
| --- | --- |
| HTTP | <http://localhost:5166> |
| HTTPS | <https://localhost:7008> |
| Swagger (environnement `Development` uniquement) | <http://localhost:5166/swagger> (ouvert par le profil de lancement) |
| Pile complète en conteneurs (`docker-compose.full.yml`) | port hôte 5166 (le conteneur écoute sur 8080) |

L'infrastructure (PostgreSQL, RabbitMQ) doit tourner : `docker compose up -d` à la racine du dépôt.

## Configuration

Fichier `src/Healthy.Inventory.Api/appsettings.json` :

- `ConnectionStrings:DefaultConnection` : base PostgreSQL `HealthyInventory` (`localhost:5432` par défaut) ;
- `ConnectionStrings:RabbitMQ` et `RabbitMQ:ExchangeName` (`healthy.exchange`) : publication des événements ;
- `Authentication:Realms:Patients:Authority` et `Authentication:Realms:Professionals:Authority` (vides par défaut) et `Authentication:Audience` (`healthy-api`) : voir [docs/SECURITE.md](../docs/SECURITE.md), § 5.

Les autres sections (CORS, limitation de débit, OpenTelemetry, nouvelles tentatives applicatives, outbox) sont communes à toutes les API et décrites dans le [README racine](../README.md#configuration).

## Base de données et migrations

PostgreSQL, base `HealthyInventory`. Appliquer les migrations depuis `Healthy.Inventory/src/Healthy.Inventory.Api` :

```bash
dotnet ef database update --project ../Healthy.Inventory.Infrastructure/Healthy.Inventory.Infrastructure.csproj
```

La procédure pour tous les services (et le service `migrations` de la pile complète) est dans [docs/RUNBOOKS.md](../docs/RUNBOOKS.md#migrations-de-bases-de-données).

## API

Routes de `ItemsController`, disponibles sous `/api/items` et `/api/v1/items`. Toutes exigent la politique `RequireReceptionistOrAbove` (rôles `admin`, `doctor`, `nurse`, `receptionist`) ; le catalogue des politiques est dans [docs/SECURITE.md](../docs/SECURITE.md), § 2.

| Méthode | Route | Description |
| --- | --- | --- |
| GET | `/api/items` | Liste paginée (paramètres de requête facultatifs : `search`, `category`, `page` à 1 par défaut, `pageSize` à 20 par défaut) |
| GET | `/api/items/{id}` | Obtient un article par identifiant |
| POST | `/api/items` | Crée un article |
| PUT | `/api/items/{id}` | Met à jour un article |
| PATCH | `/api/items/{id}/quantity` | Ajuste la quantité (corps : `{ "quantityDelta": nombre }`, positif pour un réapprovisionnement, négatif pour une consommation) |
| DELETE | `/api/items/{id}` | Suppression logique |

## Événements d'intégration

Le service publie deux événements, écrits dans l'outbox par les handlers d'événements de domaine (`IOutboxWriter`) ; il n'en consomme aucun. Le contrat (enveloppe, fiche de chaque événement, garanties) est le [catalogue des événements](../docs/events/catalogue-evenements.md), § 2.1 et § 4.

| Routing key | Déclencheur | Consommateurs |
| --- | --- | --- |
| `inventory.item.created` | Création d'un article | aucun |
| `inventory.item.updated` | Mise à jour d'un article | aucun |

## Tests

```bash
dotnet test Healthy.Inventory/Healthy.Inventory.slnx --filter "Category!=Integration"            # unitaires et architecture, sans Docker
dotnet test Healthy.Inventory/Healthy.Inventory.slnx --filter "FullyQualifiedName~ArchitectureTests"   # architecture seule
dotnet test Healthy.Inventory/Healthy.Inventory.slnx --filter "Category=Integration"             # Docker requis
```

Sur un poste Windows où Docker n'est disponible que sous WSL, voir la section « Tests » du [README racine](../README.md#tests).
