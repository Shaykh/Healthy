# Healthy.Appointment

Appointment scheduling microservice for the Healthy Hospital Management System.

## Overview

The Appointment Service handles all appointment-related operations including scheduling, availability management, booking, rescheduling, and cancellation of appointments.

## Architecture

This service is built following **Domain-Driven Design (DDD)** principles, emphasizing:

- **Ubiquitous Language**: Domain terminology used consistently throughout the codebase
- **Bounded Context**: Clear boundaries for the appointment domain
- **Aggregates**: Domain entities grouped into aggregates with clear consistency boundaries
- **Domain Model**: Rich domain models with business logic encapsulated in entities and value objects
- **Layered Architecture**: Separation of concerns across Domain, Application, Infrastructure, and Presentation layers

## Purpose

- **Appointment Scheduling**: Create and manage patient appointments
- **Availability Management**: Track and manage doctor/staff availability
- **Booking**: Handle appointment bookings with validation
- **Rescheduling**: Allow appointment time/date changes
- **Cancellation**: Process appointment cancellations
- **Query Operations**: Search and retrieve appointment information

## Solution Structure

```txt
Healthy.Appointment/
├── Healthy.Appointment.slnx        # Solution file
├── README.md                        # This file
├── src/                            # Source code projects
│   ├── Healthy.Appointment.Domain/        # Domain layer (entities, value objects, domain services)
│   ├── Healthy.Appointment.Application/   # Application layer (use cases, DTOs, application services)
│   ├── Healthy.Appointment.Infrastructure/# Infrastructure layer (data access, external services)
│   └── Healthy.Appointment.Api/           # Presentation layer (controllers, API models)
└── tests/                          # Test projects
    ├── Healthy.Appointment.Domain.Tests/
    ├── Healthy.Appointment.Application.Tests/
    └── Healthy.Appointment.Api.Tests/
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or later
- [Visual Studio 2026](https://visualstudio.microsoft.com/) or [Visual Studio Code](https://code.visualstudio.com/) with C# extension
- Database (TBD - PostgreSQL/SQL Server)

## Getting Started

### 1. Restore Dependencies

```bash
cd Healthy.Appointment
dotnet restore
```

### 2. Run the Service

```bash
dotnet run
```

The service will be available at the configured port (check `appsettings.json` or `launchSettings.json`).

### 3. API Documentation

Once running, API documentation is available via Swagger/OpenAPI:

```txt
https://localhost:<port>/swagger
```

## Configuration

Configuration is managed through:

- `appsettings.json` - Production settings
- `appsettings.Development.json` - Development settings

### Common Settings

- **Database Connection String**: Connection to the appointment database
- **Service Port**: Port on which the service listens
- **Service Endpoints**: URLs for other microservices (if needed)
- **Logging**: Logging configuration

## API Endpoints

API endpoints will be documented here as they are implemented.

### Planned Endpoints

- `GET /api/appointments` - Get all appointments (with filtering)
- `GET /api/appointments/{id}` - Get appointment by ID
- `POST /api/appointments` - Create new appointment
- `PUT /api/appointments/{id}` - Update appointment
- `DELETE /api/appointments/{id}` - Cancel appointment
- `GET /api/appointments/availability` - Check availability
- `GET /api/appointments/patient/{patientId}` - Get appointments for a patient
- `GET /api/appointments/staff/{staffId}` - Get appointments for staff member

## Database

- **Database Type**: TBD
- **Connection String**: Configured in `appsettings.json`

### Database Schema

Database schema will be documented here as it is implemented.

## Testing

### Unit Tests

```bash
dotnet test
```

### Integration Tests

```bash
dotnet test --filter Category=Integration
```

## Dependencies

### External Services

This service may communicate with:

- **Healthy.Patient**: To validate patient information
- **Healthy.Staff**: To validate staff/doctor availability
- **Healthy.MedicalRecords**: To link appointments with medical records

## Development

### Architecture Layers

The service follows Domain-Driven Design with the following layers:

#### Domain Layer (`Healthy.Appointment.Domain`)

- **Entities**: Core domain entities (e.g., `Appointment`, `Availability`)
- **Value Objects**: Immutable domain concepts (e.g., `AppointmentTime`, `AppointmentStatus`)
- **Aggregates**: Aggregate roots and aggregate boundaries
- **Domain Services**: Domain logic that doesn't naturally fit in entities
- **Repository Interfaces**: Domain-defined contracts for data access
- **Domain Events**: Events that represent domain occurrences

#### Application Layer (`Healthy.Appointment.Application`)

- **Use Cases/Commands**: Application use cases (e.g., `CreateAppointmentCommand`, `CancelAppointmentCommand`)
- **Queries**: Read operations (e.g., `GetAppointmentQuery`, `GetAvailabilityQuery`)
- **DTOs**: Data transfer objects for API communication
- **Application Services**: Orchestration of domain logic
- **Interfaces**: Application service contracts

#### Infrastructure Layer (`Healthy.Appointment.Infrastructure`)

- **Repository Implementations**: Concrete implementations of domain repositories
- **Data Access**: Entity Framework/Dapper configurations and DbContext
- **External Services**: Clients for communicating with other microservices
- **Persistence**: Database migrations and data access logic
- **Cross-cutting Concerns**: Logging, caching, etc.

#### Presentation Layer (`Healthy.Appointment.Api`)

- **Controllers**: REST API endpoints
- **API Models**: Request/Response models for API
- **Middleware**: Cross-cutting concerns (authentication, error handling)
- **Configuration**: Startup, dependency injection setup

### Code Style

- Follow C# coding conventions
- Use async/await for I/O operations
- Implement proper error handling
- Add XML documentation for public APIs

## Deployment

Deployment instructions will be added here.

## Troubleshooting

### Common Issues

**Port Conflicts**: Update the port in `launchSettings.json` or `appsettings.json`

**Database Connection**: Ensure the database server is running and connection string is correct

**Service Communication**: Verify that dependent services are running and accessible

## Contributing

1. Create a feature branch
2. Make your changes
3. Ensure all tests pass
4. Submit a pull request

## License

[Specify license]

## Contact

[Add contact information]
