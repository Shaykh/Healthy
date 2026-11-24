# Healthy.Inventory

Medical inventory management microservice for the Healthy hospital management system. Handles medical supplies, equipment, and inventory tracking (items, quantities, categories, low-stock thresholds).

## Structure

- **Healthy.Inventory.Api** – Web API (controllers, health checks)
- **Healthy.Inventory.Application** – CQRS à décorateurs (journalisation, validation, nouvelle tentative), commands, queries, DTOs, validators, domain event handlers
- **Healthy.Inventory.Domain** – InventoryItem aggregate, domain events, repository interface
- **Healthy.Inventory.Infrastructure** – EF Core, PostgreSQL, repository implementation, RabbitMQ publisher

## Running the service

```bash
cd Healthy.Inventory
dotnet restore
cd src/Healthy.Inventory.Api
dotnet run
```

- **HTTP**: <http://localhost:5166>  
- **HTTPS**: <https://localhost:7008>  
- **Swagger**: <http://localhost:5166/swagger> (when running with http profile)

## Database

Uses PostgreSQL. Configure the connection in `src/Healthy.Inventory.Api/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=HealthyInventory;Username=postgres;Password=postgres",
    "RabbitMQ": "amqp://guest:guest@localhost:5672/"
  },
  "RabbitMQ": {
    "ExchangeName": "healthy.exchange"
  }
}
```

Apply migrations (from repo root):

```bash
cd Healthy.Inventory/src/Healthy.Inventory.Api
dotnet ef database update --project ../Healthy.Inventory.Infrastructure/Healthy.Inventory.Infrastructure.csproj
```

## API

| Method | Endpoint | Description |
| -------- | ---------- | ------------- |
| GET | `/api/items` | List items (optional `search`, `category`, `page`, `pageSize`) |
| GET | `/api/items/{id}` | Get item by ID |
| POST | `/api/items` | Create item |
| PUT | `/api/items/{id}` | Update item |
| PATCH | `/api/items/{id}/quantity` | Adjust quantity (body: `{ "quantityDelta": number }` — positive restock, negative consumption) |
| DELETE | `/api/items/{id}` | Soft delete item |

Each item has: **ItemCode** (unique), **Name**, **Description**, **Category**, **Quantity**, **Unit**, **MinimumQuantity**. Responses include **IsLowStock** when quantity ≤ minimum.

## Tests

```bash
cd Healthy.Inventory
dotnet test
```
