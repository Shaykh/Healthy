# Healthy.Patient

Patient management microservice for the Healthy hospital management system. Handles patient registration, profiles, and patient information.

## Structure

- **Healthy.Patient.Api** – Web API (controllers, health checks)
- **Healthy.Patient.Application** – CQRS à décorateurs (journalisation, validation, nouvelle tentative), commands, queries, DTOs, validators, domain event handlers
- **Healthy.Patient.Domain** – Patient aggregate, domain events, repository interface
- **Healthy.Patient.Infrastructure** – EF Core, PostgreSQL, repository implementation, RabbitMQ publisher

## Running the service

```bash
cd Healthy.Patient
dotnet restore
cd src/Healthy.Patient.Api
dotnet run
```

- **HTTP**: <http://localhost:5165>  
- **HTTPS**: <https://localhost:7007>  
- **Swagger**: <https://localhost:7007/swagger> (when running with https profile)

## Database

Uses PostgreSQL. Configure the connection in `src/Healthy.Patient.Api/appsettings.json`:

```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=HealthyPatient;Username=postgres;Password=postgres"
}
```

Apply migrations (from repo root):

```bash
cd Healthy.Patient/src/Healthy.Patient.Api
dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj
```

## API

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/patients` | List patients (optional `search`, `page`, `pageSize`) |
| GET | `/api/patients/{id}` | Get patient by ID |
| POST | `/api/patients` | Create patient |
| PUT | `/api/patients/{id}` | Update patient |
| DELETE | `/api/patients/{id}` | Soft delete patient |

Patient numbers are generated as `PAT-{Year}-{Sequence}` (e.g. `PAT-2025-00001`).

## Tests

```bash
cd Healthy.Patient
dotnet test
```
