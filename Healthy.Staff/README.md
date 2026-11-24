# Healthy.Staff

Staff management microservice for the Healthy hospital management system. Staff are composed of **medical members** (doctors, nurses, technicians, etc.) and **non-medical members** (receptionists, administrators, maintenance, etc.). Each staff member has a `StaffType` (Medical or NonMedical), a role, and contact info. **Department** represents the service the staff is assigned to (e.g. Emergency, Surgery) and is required for medical staff. Medical staff can have multiple **specialties** (e.g. Cardiology, Pediatrics). **Staff services are managed according to a schedule**: each staff member can have recurring weekly **schedule** slots (e.g. Monday 09:00–17:00, Wednesday 14:00–22:00). Schedule entries use `DayOfWeek` (0=Sunday … 6=Saturday), `StartTime`, and `EndTime`.

## Structure

- **Healthy.Staff.Api** – Web API (controllers, health checks)
- **Healthy.Staff.Application** – CQRS à décorateurs (journalisation, validation, nouvelle tentative), commands, queries, DTOs, validators, domain event handlers
- **Healthy.Staff.Domain** – Staff aggregate, domain events, repository interface
- **Healthy.Staff.Infrastructure** – EF Core, PostgreSQL, repository implementation, RabbitMQ publisher

## Running the service

```bash
cd Healthy.Staff
dotnet restore
cd src/Healthy.Staff.Api
dotnet run
```

- **HTTP**: <http://localhost:5168>
- **HTTPS**: <https://localhost:7010>
- **Swagger**: <http://localhost:5168/swagger>

## Database

Uses PostgreSQL. Configure the connection in `src/Healthy.Staff.Api/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=HealthyStaff;Username=postgres;Password=postgres",
    "RabbitMQ": "amqp://guest:guest@localhost:5672/"
  },
  "RabbitMQ": { "ExchangeName": "healthy.exchange" }
}
```

Apply migrations:

```bash
cd Healthy.Staff/src/Healthy.Staff.Api
dotnet ef database update --project ../Healthy.Staff.Infrastructure/Healthy.Staff.Infrastructure.csproj
```

## API

| Method | Endpoint | Description |
| -------- | ---------- | ------------- |
| GET | `/api/staff/{id}` | Get staff member by ID |
| GET | `/api/staff` | List staff (optional `search`, `staffType` 0=Medical/1=NonMedical, `role`, `page`, `pageSize`) |
| POST | `/api/staff` | Create staff member |
| PUT | `/api/staff/{id}` | Update staff member |
| DELETE | `/api/staff/{id}` | Soft delete staff member |

Each staff member has: **EmployeeNumber** (auto-generated, e.g. EMP-2025-00001), **StaffType** (Medical or NonMedical), **FirstName**, **LastName**, **Role** (e.g. Doctor, Nurse, Receptionist), **Department** (the service, e.g. Emergency, Surgery; required for medical staff), **Specialties** (array of strings for medical; e.g. Cardiology, Pediatrics), **Schedule** (array of recurring weekly slots: `dayOfWeek` 0–6, `startTime`, `endTime`; e.g. Monday 09:00–17:00), **Email**, **PhoneNumber**.

## Tests

```bash
cd Healthy.Staff
dotnet test
```
