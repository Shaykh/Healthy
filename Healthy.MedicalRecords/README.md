# Healthy.MedicalRecords

Medical records management microservice for the Healthy hospital management system. Handles diagnoses, treatments, notes, and patient history.

## Structure

- **Healthy.MedicalRecords.Api** – Web API (controllers, health checks)
- **Healthy.MedicalRecords.Application** – CQRS à décorateurs, commands, queries, DTOs, validators, domain event handlers
- **Healthy.MedicalRecords.Domain** – MedicalRecord aggregate, domain events, repository interface
- **Healthy.MedicalRecords.Infrastructure** – EF Core, PostgreSQL, repository implementation, RabbitMQ publisher

## Running the service

```bash
cd Healthy.MedicalRecords
dotnet restore
cd src/Healthy.MedicalRecords.Api
dotnet run
```

- **HTTP**: <http://localhost:5167>  
- **HTTPS**: <https://localhost:7009>  
- **Swagger**: <http://localhost:5167/swagger>

## Database

Uses PostgreSQL. Configure the connection in `src/Healthy.MedicalRecords.Api/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=HealthyMedicalRecords;Username=postgres;Password=postgres",
    "RabbitMQ": "amqp://guest:guest@localhost:5672/"
  },
  "RabbitMQ": { "ExchangeName": "healthy.exchange" }
}
```

Apply migrations:

```bash
cd Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api
dotnet ef database update --project ../Healthy.MedicalRecords.Infrastructure/Healthy.MedicalRecords.Infrastructure.csproj
```

## API

| Method | Endpoint | Description |
|-------- | ---------- | ------------- |
| GET | `/api/medicalrecords/{id}` | Get record by ID |
| GET | `/api/medicalrecords/patient/{patientId}` | List records for patient (optional `recordType`, `page`, `pageSize`) |
| POST | `/api/medicalrecords` | Create record |
| PUT | `/api/medicalrecords/{id}` | Update record |
| DELETE | `/api/medicalrecords/{id}` | Soft delete record |

Each record has: **PatientId**, **RecordType** (e.g. Diagnosis, Treatment, Note), **Title**, **Content**, **RecordDate**.

## Tests

```bash
cd Healthy.MedicalRecords
dotnet test
```
