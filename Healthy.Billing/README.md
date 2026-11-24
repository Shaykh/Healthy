# Healthy.Billing

Billing microservice for the Healthy hospital management system. Manages **invoices** for patients: each invoice has a patient ID, auto-generated invoice number (e.g. INV-2025-00001), status (Draft, Issued, Paid, Cancelled), amount, currency, issue/due dates, and description. Domain events (InvoiceCreated, InvoiceUpdated) are published to RabbitMQ for integration with other services.

## Structure

- **Healthy.Billing.Api** – Web API (controllers, health checks)
- **Healthy.Billing.Application** – CQRS (gestionnaires injectés et décorateurs Logging, Validation, Retry), commands, queries, DTOs, validators, domain event handlers
- **Healthy.Billing.Domain** – Invoice aggregate, domain events, repository interface
- **Healthy.Billing.Infrastructure** – EF Core, PostgreSQL, repository implementation, RabbitMQ publisher

## Running the service

```bash
cd Healthy.Billing
dotnet restore
cd src/Healthy.Billing.Api
dotnet run
```

- **HTTP**: <http://localhost:5170>
- **HTTPS**: <https://localhost:7012>
- **Swagger**: <http://localhost:5170/swagger>

## Database

Uses PostgreSQL. Configure the connection in `src/Healthy.Billing.Api/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=HealthyBilling;Username=postgres;Password=postgres",
    "RabbitMQ": "amqp://guest:guest@localhost:5672/"
  },
  "RabbitMQ": { "ExchangeName": "healthy.exchange" }
}
```

Apply migrations:

```bash
cd Healthy.Billing/src/Healthy.Billing.Api
dotnet ef database update --project ../Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj
```

## API

| Method | Endpoint | Description |
| ------ | -------- | ----------- |
| GET | `/api/invoices/{id}` | Get invoice by ID |
| GET | `/api/invoices` | List invoices (optional `patientId`, `status` 0–3, `page`, `pageSize`) |
| POST | `/api/invoices` | Create invoice |
| PUT | `/api/invoices/{id}` | Update invoice |
| DELETE | `/api/invoices/{id}` | Soft delete invoice |

Invoice fields: **PatientId**, **InvoiceNumber** (auto-generated INV-{year}-{D5}), **Status** (Draft=0, Issued=1, Paid=2, Cancelled=3), **Amount**, **Currency**, **IssueDate**, **DueDate**, **Description**.

## Tests

```bash
cd Healthy.Billing
dotnet test
```
