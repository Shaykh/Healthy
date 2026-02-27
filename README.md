# Healthy - Hospital Management System

A microservices-based hospital management system built with .NET.

## Architecture Overview

This system follows a microservices architecture where each microservice is an independent .NET solution. The presentation layer is included in the main `healthy` solution for local development and testing purposes.

### Architecture Principles

- **Microservices**: Each business domain is implemented as a separate microservice with its own solution
- **Independent Deployability**: Each microservice can be developed, tested, and deployed independently
- **Service Boundaries**: Services communicate via well-defined APIs (REST/HTTP)
- **Local Development**: The presentation layer in the `healthy` solution allows for local integration testing

## Solution Structure

```txt
Healthy/
├── healthy.slnx                    # Root solution (API Gateway + all service API projects)
├── Healthy.Gateway/                # YARP reverse proxy – single entry point to all APIs
├── Healthy.Shared/                 # Shared libraries (Domain, Application, Infrastructure, IntegrationEvents)
├── Healthy.Patient/                # Patient management microservice
├── Healthy.Appointment/            # Appointment scheduling microservice
├── Healthy.MedicalRecords/         # Medical records management microservice
├── Healthy.Billing/                # Billing and payment microservice
├── Healthy.Staff/                  # Staff and employee management microservice
├── Healthy.Inventory/              # Medical inventory management microservice
│
└── README.md                       # This file
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or later
- [Visual Studio 2026](https://visualstudio.microsoft.com/) or [Visual Studio Code](https://code.visualstudio.com/) with C# extension
- [Docker Desktop](https://www.docker.com/products/docker-desktop) (optional, for containerized services)
- [PostgreSQL](https://www.postgresql.org/download/) or [SQL Server](https://www.microsoft.com/sql-server/sql-server-downloads) (for database services)

## Getting Started

### 1. Clone the Repository

```bash
git clone <repository-url>
cd Healthy
```

### 2. Restore Dependencies

For the main solution:

```bash
dotnet restore healthy.slnx
```

For individual microservices:

```bash
cd Healthy.Patient
dotnet restore
cd ..
```

### 3. Run the API Gateway (Optional – Single Entry Point)

The API Gateway (YARP) forwards requests to the backend services. Start the gateway and the backend APIs you need:

```bash
# From repository root: build the root solution (includes Gateway + all APIs)
dotnet build healthy.slnx

# Run the gateway
cd Healthy.Gateway
dotnet run
```

- **Gateway**: `https://localhost:7011` or `http://localhost:5160`
- **Health check**: `https://localhost:7011/health`

Then start the backend services you need (Patient, Staff, Billing, etc.). Calls to `https://localhost:7011/api/patients`, `https://localhost:7011/api/invoices`, etc. are proxied to the corresponding service (see [Microservices](#microservices) for backend ports).

### 4. Run Individual Microservices

Each microservice can be run independently (from the repository root):

```bash
# Example: Run Patient Service
cd Healthy.Patient
dotnet run

# Example: Run Appointment Service
cd Healthy.Appointment
dotnet run
```

Each microservice will run on its own port. Check the `appsettings.json` or `launchSettings.json` in each service for the configured ports.

### 5. Development Docker Environment (PostgreSQL, RabbitMQ, Keycloak)

Start the infrastructure used by all APIs (databases, message bus, auth):

```bash
# From repository root
cp .env.example .env   # optional: override defaults
docker compose up -d
```

| Service | Port(s) | Purpose |
| ------------ | ----------- | --------- |
| **PostgreSQL** | 5432 | One instance, 6 databases: HealthyPatient, HealthyStaff, HealthyBilling, HealthyInventory, HealthyMedicalRecords, HealthyAppointment (created by `docker/postgres/init.sql`). |
| **RabbitMQ** | 5672 (AMQP), 15672 (Management UI) | Integration events. |
| **Keycloak** | 8080 | Auth. Realm `healthy` and client `healthy-api` are imported on first start. Admin: `http://localhost:8080` (user/password from `.env`, default admin/admin). |

Connection strings for local dev: use `Host=localhost;Port=5432;Database=<DbName>;Username=postgres;Password=postgres` and `amqp://guest:guest@localhost:5672/` in each API’s `appsettings.Development.json` (or leave defaults if already set). To enable JWT auth, set `Authentication:Authority` to `http://localhost:8080/realms/healthy` and `Authentication:Audience` to `healthy-api`.

Apply EF migrations from each service’s Api project, for example:

```bash
cd Healthy.Patient/src/Healthy.Patient.Api
dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj
# Repeat for Staff, Billing, Inventory, MedicalRecords, Appointment.
```

## Development Workflow

### Running All Services Locally

1. **Start each microservice** in separate terminal windows:

   ```bash
   # Terminal 1
   cd Healthy.Patient
   dotnet run

   # Terminal 2
   cd Healthy.Appointment
   dotnet run

   # Terminal 3
   cd Healthy.MedicalRecords
   dotnet run

   # ... and so on for other services
   ```

2. **Start the presentation layer**:

   ```bash
   cd Healthy.Presentation
   dotnet run
   ```

3. **Access the system**:
   - Presentation Layer: `https://localhost:5001`
   - Individual services: Check their respective ports

### Using Docker Compose (Optional)

For easier local development, you can use Docker Compose to run all services:

```bash
docker-compose up
```

*Note: Docker Compose configuration will be added as services are implemented.*

## Microservices

### Healthy.Gateway (YARP)

- **Purpose**: Reverse proxy / API gateway – single entry point to all backend APIs
- **Port**: 5160 (HTTP), 7011 (HTTPS)
- **Routes**: `/api/patients` → Patient, `/api/staff` → Staff, `/api/invoices` → Billing, `/api/items` → Inventory, `/api/medicalrecords` → MedicalRecords, `/api/appointments` → Appointment
- **Config**: `Healthy.Gateway/appsettings.json` (`ReverseProxy` section). Start backend services on their configured ports for the gateway to proxy to them.

### Healthy.Patient

- **Purpose**: Manages patient information, registration, and patient profiles
- **Port**: 5165 (HTTP), 7007 (HTTPS)
- **Database**: PostgreSQL (HealthyPatient)
- **API**: REST CRUD at `/api/patients` (Get by id, List, Create, Update, UpdateLastActivityDate, Delete)

### Healthy.Appointment

- **Purpose**: Handles appointment scheduling, availability, and booking
- **Port**: 5164 (HTTP), 7006 (HTTPS)
- **Database**: PostgreSQL (HealthyAppointment)
- **API**: REST CRUD for appointments (see service README)

### Healthy.MedicalRecords

- **Purpose**: Manages medical records, diagnoses, treatments, and patient history
- **Port**: 5167 (HTTP), 7009 (HTTPS)
- **Database**: PostgreSQL (HealthyMedicalRecords)
- **API**: REST CRUD at `/api/medicalrecords` (Get by id, Get by patient, Create, Update, Delete)

### Healthy.Billing

- **Purpose**: Handles billing and invoices for patients (invoice lifecycle: Draft, Issued, Paid, Cancelled)
- **Port**: 5170 (HTTP), 7012 (HTTPS)
- **Database**: PostgreSQL (HealthyBilling)
- **API**: REST CRUD at `/api/invoices` (Get by id, List by patient/status/pagination, Create, Update, Delete)

### Healthy.Staff

- **Purpose**: Manages hospital staff, doctors, nurses, and employee information
- **Port**: 5168 (HTTP), 7010 (HTTPS)
- **Database**: PostgreSQL (HealthyStaff)
- **API**: REST CRUD at `/api/staff` (Get by id, List with search/role/pagination, Create, Update, Delete)

### Healthy.Inventory

- **Purpose**: Manages medical supplies, equipment, and inventory tracking
- **Port**: 5166 (HTTP), 7008 (HTTPS)
- **Database**: PostgreSQL (HealthyInventory)
- **API**: REST CRUD for inventory items at `/api/items` (Get by id, List with search/category/pagination, Create, Update, Delete)

## API Documentation

API documentation will be available via Swagger/OpenAPI when services are running:

- Presentation Layer: `https://localhost:5001/swagger`
- Individual Services: `https://localhost:<port>/swagger`

## Testing

### Unit Tests

```bash
dotnet test
```

### Integration Tests

```bash
# Run integration tests for a specific service
cd Healthy.Patient
dotnet test
```

## Configuration

Each microservice has its own `appsettings.json` and `appsettings.Development.json` files for configuration. Common settings include:

- Database connection strings
- Service endpoints
- Authentication/Authorization settings
- Logging configuration

## Communication Between Services

Services communicate via:

- **REST APIs**: HTTP/HTTPS for synchronous communication
- **Message Queue (RabbitMQ)**: For asynchronous integration events (e.g. Patient, Inventory, MedicalRecords publish domain events to the queue)

## Development Guidelines

1. **Service Independence**: Each microservice should be independently deployable
2. **API Contracts**: Define clear API contracts between services
3. **Error Handling**: Implement consistent error handling across services
4. **Logging**: Use structured logging for better observability
5. **Testing**: Write unit and integration tests for each service
6. **Documentation**: Keep API documentation up to date

## Troubleshooting

### Port Conflicts

If you encounter port conflicts, update the port in `launchSettings.json` or `appsettings.json` of the conflicting service.

### Database Connection Issues

Ensure your database server is running and connection strings in `appsettings.json` are correct.

### Service Discovery

For local development, services can be configured with hardcoded URLs. For production, consider implementing service discovery.

## Contributing

1. Create a feature branch
2. Make your changes
3. Ensure all tests pass
4. Submit a pull request

## License

[Specify license]

## Contact

[Add contact information]
