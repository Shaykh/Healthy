# Healthy - Hospital Management System

[![ci](https://github.com/Shaykh/Healthy/actions/workflows/ci.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/ci.yml) [![code-security](https://github.com/Shaykh/Healthy/actions/workflows/code-security.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/code-security.yml) [![images](https://github.com/Shaykh/Healthy/actions/workflows/images.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/images.yml) [![release](https://github.com/Shaykh/Healthy/actions/workflows/release.yml/badge.svg)](https://github.com/Shaykh/Healthy/actions/workflows/release.yml)

> Dépôt privé : les badges ne s'affichent que pour les comptes ayant accès au dépôt. La chaîne CI/CD est décrite dans [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md).

A microservices-based hospital management system built with .NET.

## Architecture Overview

This system follows a microservices architecture where each microservice is an independent .NET solution. The root `healthy.slnx` includes the API Gateway and all service API projects for local development.

### Architecture Principles

- **Microservices**: Each business domain is implemented as a separate microservice with its own solution
- **Independent Deployability**: Each microservice can be developed, tested, and deployed independently
- **Service Boundaries**: Services communicate via well-defined APIs (REST/HTTP)
- **Local Development**: The API Gateway and service APIs can be run from the root solution; infrastructure (PostgreSQL, RabbitMQ, Redis, Keycloak) runs in Docker

## Solution Structure

```txt
Healthy/
├── healthy.slnx                    # Root solution (API Gateway + all service API projects)
├── Healthy.Gateway/                # YARP reverse proxy – single entry point to all APIs
├── Healthy.E2E/                    # End-to-end tests (run against live stack; see [Healthy.E2E README](Healthy.E2E/README.md))
├── Healthy.Shared/                 # Shared libraries (Domain, Application, Infrastructure, IntegrationEvents)
├── Healthy.Patient/                # Patient management microservice
├── Healthy.Appointment/            # Appointment scheduling microservice
├── Healthy.MedicalRecords/         # Medical records management microservice
├── Healthy.Billing/                # Billing and payment microservice
├── Healthy.Staff/                  # Staff and employee management microservice
├── Healthy.Inventory/              # Medical inventory management microservice
├── Healthy.Notification/           # Notification microservice (consumes integration events)
├── Healthy.Dashboard/              # Angular admin SPA (PrimeNG; calls API Gateway only — see [Healthy.Dashboard README](Healthy.Dashboard/README.md))
├── docs/                           # Additional documentation ([Risks and improvements](docs/RISKS_AND_IMPROVEMENTS.md), [Runbooks](docs/RUNBOOKS.md), [Frontend architecture](docs/FRONTEND_ARCHITECTURE.md))
│
└── README.md                       # This file
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or later
- [Docker Desktop](https://www.docker.com/products/docker-desktop) (required for the standard dev environment: PostgreSQL, RabbitMQ, Keycloak)
- [Node.js](https://nodejs.org/) LTS (required for **Healthy.Dashboard** — Angular frontend)
- [Visual Studio 2026](https://visualstudio.microsoft.com/) or [Visual Studio Code](https://code.visualstudio.com/) with C# extension (optional)

## Quick start (first-time setup)

From the repository root, in order:

```bash
git clone <repository-url>
cd Healthy

dotnet restore healthy.slnx
dotnet build healthy.slnx

cp .env.example .env
docker compose up -d
```

Wait ~30 seconds for PostgreSQL, RabbitMQ, and Redis to be ready. Install the EF Core tool if needed: `dotnet tool install --global dotnet-ef`. Then run migrations for all services:

```bash
cd Healthy.Patient/src/Healthy.Patient.Api && dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj && cd ../../..
cd Healthy.Staff/src/Healthy.Staff.Api && dotnet ef database update --project ../Healthy.Staff.Infrastructure/Healthy.Staff.Infrastructure.csproj && cd ../../..
cd Healthy.Billing/src/Healthy.Billing.Api && dotnet ef database update --project ../Healthy.Billing.Infrastructure/Healthy.Billing.Infrastructure.csproj && cd ../../..
cd Healthy.Inventory/src/Healthy.Inventory.Api && dotnet ef database update --project ../Healthy.Inventory.Infrastructure/Healthy.Inventory.Infrastructure.csproj && cd ../../..
cd Healthy.MedicalRecords/src/Healthy.MedicalRecords.Api && dotnet ef database update --project ../Healthy.MedicalRecords.Infrastructure/Healthy.MedicalRecords.Infrastructure.csproj && cd ../../..
cd Healthy.Appointment/src/Healthy.Appointment.Api && dotnet ef database update --project ../Healthy.Appointment.Infrastructure/Healthy.Appointment.Infrastructure.csproj && cd ../../..
cd Healthy.Notification/src/Healthy.Notification.Api && dotnet ef database update --project ../Healthy.Notification.Infrastructure/Healthy.Notification.Infrastructure.csproj && cd ../../..
```

Run one API and the gateway to verify (from repo root):

```bash
dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj
# In another terminal:
dotnet run --project Healthy.Billing/src/Healthy.Billing.Api/Healthy.Billing.Api.csproj
```

- Gateway: `https://localhost:7011` or `http://localhost:5160`
- Billing API via gateway: `https://localhost:7011/api/invoices`
- Billing Swagger: `https://localhost:7012/swagger`

Without `Authentication:Authority`, **in the `Development` environment only** (no Keycloak required), every request is authenticated as a **development identity** whose roles come from `Authentication:Development:Roles` (comma-separated, `admin` by default), and the **same authorization policies** as in production apply (see [Authorization (RBAC)](#authorization-rbac)). Any other environment fails at startup unless `Authentication:Authority` is set. To use real JWT validation, set `Authentication:Authority` to `http://localhost:8080/realms/healthy` in the API or Gateway config; Keycloak is already in `docker compose`.

## Démarrage rapide avec la pile complète (compose « full »)

Les sept API, la Gateway, le Dashboard et les migrations tournent en conteneurs, au-dessus de l'infrastructure de `docker-compose.yml` (PostgreSQL, RabbitMQ, Redis, Keycloak). Prérequis : Docker seulement (ni SDK .NET ni Node.js).

```bash
cp .env.example .env   # facultatif : surcharge des valeurs par défaut
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
curl http://localhost:5160/health   # 200 quand les sept backends sont sains
```

- Gateway : <http://localhost:5160> ; Dashboard : <http://localhost:4300> ; Keycloak : <http://localhost:8080>.
- Authentification : mode **Keycloak** par défaut (utilisateur de développement documenté dans [docs/RUNBOOKS.md](docs/RUNBOOKS.md)) ; mode **Development** (identité de développement, sans jeton) avec `HEALTHY_AUTH_AUTHORITY= docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build`.
- Arrêt : `docker compose -f docker-compose.yml -f docker-compose.full.yml down` (`-v` supprime aussi les volumes).
- Images publiées : `ghcr.io/shaykh/healthy-<composant>` (paquets privés), voir [docs/CHAINE_CI_CD.md](docs/CHAINE_CI_CD.md).

## Getting Started (detailed)

### 1. Clone and build

```bash
git clone <repository-url>
cd Healthy
dotnet restore healthy.slnx
dotnet build healthy.slnx
```

### 2. Start infrastructure (Docker)

```bash
cp .env.example .env   # optional: override defaults
docker compose up -d
```

|Service|Port(s)|Purpose|
|------------|---------|---------|
|**PostgreSQL**|5432|One instance, 7 databases: HealthyPatient, HealthyStaff, HealthyBilling, HealthyInventory, HealthyMedicalRecords, HealthyAppointment, HealthyNotification (see `docker/postgres/init.sql`).|
|**RabbitMQ**|5672 (AMQP), 15672 (Management UI)|Integration events.|
|**Redis**|6379|Distributed cache. Used by the Gateway (and any service that calls `AddRedisDistributedCache`) when `Redis:ConnectionString` is set (e.g. `localhost:6379`).|
|**Keycloak**|8080|Auth. Realm `healthy` and client `healthy-api` imported on first start. Admin: <http://localhost:8080> (default admin/admin).|

Connection strings in each API’s `appsettings.json` already point to `localhost:5432` and `amqp://guest:guest@localhost:5672/`. Set `Redis:ConnectionString` (e.g. `localhost:6379`) in the Gateway (or any service) to enable Redis caching; leave empty to run without Redis.

### 3. Run database migrations

From the repository root, run once per service (or use the block from [Quick start](#quick-start-first-time-setup)):

```bash
cd Healthy.Patient/src/Healthy.Patient.Api
dotnet ef database update --project ../Healthy.Patient.Infrastructure/Healthy.Patient.Infrastructure.csproj
cd ../../..
# Repeat for Staff, Billing, Inventory, MedicalRecords, Appointment (see Quick start for full block).
```

### 4. Run the API Gateway (optional)

Single entry point for all backend APIs:

```bash
dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj
```

- **Gateway**: `https://localhost:7011` or `http://localhost:5160`
- **Health**: `https://localhost:7011/health` (aggregated: probes all backend `/health` endpoints; returns 503 if any backend is down); `/health/ready` is an alias, `/health/live` is a dependency-free liveness probe (always 200 while the process answers)
- **Swagger** (Development only): `https://localhost:7011/swagger` – dropdown to view each backend API’s OpenAPI doc

Backend services must be running for proxied calls to work (see [Microservices](#microservices) for ports).

### 5. Run microservices

Run from the **repository root** (one terminal per service):

```bash
dotnet run --project Healthy.Patient/src/Healthy.Patient.Api/Healthy.Patient.Api.csproj
dotnet run --project Healthy.Staff/src/Healthy.Staff.Api/Healthy.Staff.Api.csproj
dotnet run --project Healthy.Billing/src/Healthy.Billing.Api/Healthy.Billing.Api.csproj
# ... or run from a service folder:
cd Healthy.Patient && dotnet run --project src/Healthy.Patient.Api/Healthy.Patient.Api.csproj
```

Ports and Swagger URLs are listed in [Microservices](#microservices).

## Development Workflow

1. **Start infrastructure** (once): `docker compose up -d`
2. **Run migrations** (once per service, or when changed): see [Run database migrations](#3-run-database-migrations).
3. **Run the Gateway** (optional): `dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj`
4. **Run the APIs** you need in separate terminals (from repo root):  
   `dotnet run --project Healthy.<Service>/src/Healthy.<Service>.Api/Healthy.<Service>.Api.csproj`
5. **Access**: Gateway at `https://localhost:7011`, or each API at its port (see [Microservices](#microservices)). Swagger: `https://localhost:<port>/swagger`.
6. **Admin dashboard** (optional): from the repo root, `cd Healthy.Dashboard && npm install && npm start` — SPA at `http://localhost:4200` (PrimeNG + Keycloak sign-in + Transloco i18n; configure `gatewayUrl` and `keycloak` in `src/environments/`). See [Healthy.Dashboard README](Healthy.Dashboard/README.md).

## Microservices

### Healthy.Dashboard (Angular)

- **Purpose**: Browser UI for **system administration** — calls the **API Gateway** only (no direct service URLs). Aligns with [docs/FRONTEND_ARCHITECTURE.md](docs/FRONTEND_ARCHITECTURE.md).
- **Stack**: Angular 19, **PrimeNG** 19, **PrimeIcons**, **@primeuix/themes** (Aura), **keycloak-js** (OIDC + PKCE), **@ngneat/transloco** (runtime i18n, `public/i18n/*.json`).
- **Dev server**: `npm start` in `Healthy.Dashboard` → `http://localhost:4200`.
- **Config**: `src/environments/environment.development.ts` — `gatewayUrl` (default `http://localhost:5160`), optional **Keycloak** (`enabled`, `url`, `realm`, `clientId`). RBAC route guards mirror backend policy names; translations: English / French with persisted language.

### Healthy.Gateway (YARP)

- **Purpose**: Reverse proxy / API gateway – single entry point to all backend APIs
- **Port**: 5160 (HTTP), 7011 (HTTPS)
- **Routes**: `/api/patients` and `/api/v1/patients` → Patient; same pattern for staff, invoices, items, medicalrecords, appointments, notifications (both unversioned and v1 paths are supported).
- **Health**: `/health` is anonymous and aggregates backend health (probes each service’s `/health`); when Redis is configured, a Redis check is included. Each backend API's `/health` includes PostgreSQL and, when `ConnectionStrings:RabbitMQ` is set, a RabbitMQ check (reported as Degraded if RabbitMQ is unreachable). Responds with 200 when all are healthy, 503 otherwise (JSON includes per-backend status). `/health/ready` is an alias of `/health` (on the Gateway and on every API); `/health/live` runs no check and returns 200 as long as the process answers. The RabbitMQ probe opens its own connection asynchronously (5 s timeout), so an API starts and answers `Degraded` when RabbitMQ is down.
- **Swagger** (Development): `/swagger` serves a single UI with a dropdown to view each backend’s OpenAPI spec (fetched from backends via gateway).
- **Rate limiting**: Proxied API routes are rate limited (fixed window per client IP or per authenticated user). **Each backend API also applies the same rate limiting** so direct calls to a service (bypassing the gateway) are limited too. Configure per app in the `RateLimiting` section: `Default:PermitLimit`, `Default:WindowSeconds`; set `Disabled: true` to turn off. `/health` and `/swagger` are not limited.
- **Caching**: Optional Redis distributed cache. Set `Redis:ConnectionString` (e.g. `localhost:6379`) and optionally `Redis:InstanceName` in `appsettings.json`; leave empty to run without Redis. Uses `Healthy.Shared.Infrastructure.Caching.RedisCacheExtensions.AddRedisDistributedCache`.
- **Circuit breaker**: Proxy requests to each backend cluster go through a Polly circuit breaker (per cluster). When a backend fails repeatedly (connection errors, timeouts, or 5xx responses), the circuit opens and the gateway returns 503 for that cluster until the break duration elapses. Config (optional): `CircuitBreaker` section – `FailureRatio`, `MinimumThroughput`, `SamplingDurationSeconds`, `BreakDurationSeconds`, `ConnectTimeoutSeconds`.
- **Timeouts**: Each cluster has an activity timeout (YARP `HttpRequest:ActivityTimeout`, default 30s); connect timeout is configurable via `CircuitBreaker:ConnectTimeoutSeconds` (default 10s). See [Healthy.Gateway README](Healthy.Gateway/README.md#configuration) for details.
- **Config**: `Healthy.Gateway/src/Healthy.Gateway/appsettings.json` (`ReverseProxy`, `RateLimiting`, `Redis`, optional `CircuitBreaker` sections). Start backend services on their configured ports for the gateway to proxy to them.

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

### Healthy.Notification

- **Purpose**: Stores and serves notifications for targets (e.g. patients). Consumes integration events (e.g. PatientCreated, InvoiceCreated, AppointmentCancelled, AppointmentCompleted) and creates notification records.
- **Port**: 5171 (HTTP), 7013 (HTTPS)
- **Database**: PostgreSQL (HealthyNotification)
- **API**: GET `/api/notifications/{id}`, GET `/api/notifications?targetId=...&targetType=...&type=...&unreadOnly=...&page=...&pageSize=...`, PATCH `/api/notifications/{id}/read`
- **Gateway**: `/api/notifications` and `/api/v1/notifications` route to Notification API.

## API Documentation

Swagger/OpenAPI is available when each API is running:

- **Via Gateway** (e.g. Billing): `https://localhost:7011/api/invoices` — use the backend’s Swagger for full docs.
- **Per service**: `https://localhost:<port>/swagger` (see [Microservices](#microservices) for ports).

### API versioning

APIs use **URL path versioning** with backward compatibility:

- **Format**: `/api/v1/<resource>` (e.g. `/api/v1/patients`, `/api/v1/invoices`). Each backend also accepts the unversioned path `/api/<resource>` and treats it as v1 (default).
- **Default version**: When the version is omitted, v1 is assumed (`AssumeDefaultVersionWhenUnspecified`).
- **Gateway**: Proxies both `/api/<resource>/...` and `/api/v1/<resource>/...` to the same backend cluster.
- **Swagger**: Each API exposes a single OpenAPI document (v1) at `/swagger/v1/swagger.json`; the gateway's aggregated Swagger UI shows one doc per backend.

## Testing

### Unit Tests

```bash
dotnet test
```

### Integration Tests

Each of the 7 services has a `Healthy.<Service>.IntegrationTests` project (API lifecycle and authorization tests on PostgreSQL; **Docker required**), run with `--filter "Category=Integration"`.

```bash
# Run integration tests for a specific service
cd Healthy.Patient
dotnet test
```

## Authorization (RBAC)

APIs enforce **role-based access** in every mode: with Keycloak (`Authority` set) the roles come from the token; in `Development` without `Authority`, they come from `Authentication:Development:Roles` (comma-separated, `admin` by default). The full access matrix (role by resource) is in [docs/SECURITE.md](docs/SECURITE.md):

- **Roles** (Keycloak realm roles): `admin`, `user`, `doctor`, `nurse`, `receptionist`, `billing_staff`. Assign them to users in the Keycloak admin UI (Realm → Users → user → Role mapping).
- **Policies** (per API):
  - **Billing** (`/api/invoices`): `RequireBillingStaff` (admin or billing_staff).
  - **Patient** (`/api/patients`): `RequireReceptionistOrAbove` (admin, doctor, nurse, receptionist).
  - **Staff** (`/api/staff`): `RequireReceptionistOrAbove`.
  - **Medical Records** (`/api/medicalrecords`): `RequireMedicalRecords` (admin, doctor, nurse).
  - **Appointment** (`/api/appointments`): `RequireReceptionistOrAbove`.
  - **Inventory** (`/api/items`): `RequireReceptionistOrAbove`.
  - **Notifications** (`/api/notifications`): `RequireStaffMember` (admin, doctor, nurse, receptionist, billing_staff).
- **`user` role**: grants no access to any resource.
- **Anonymous endpoints**: `/health` is allow-anonymous on all APIs (for probes and gateway health checks). Swagger UI and the OpenAPI documents of the APIs are anonymous and served in `Development` only; the Gateway Swagger is subject to the fallback policy (see docs/SECURITE.md § 4).
- **Token**: Keycloak must include roles in the access token (realm roles in `realm_access.roles` or client roles in `resource_access.<audience>.roles`). The shared claims transformation maps these into ASP.NET Core `Role` claims. Ensure the client has the default scope that adds roles (e.g. `roles` / `role_list`).

## Configuration

Each microservice has its own `appsettings.json` and `appsettings.Development.json` files for configuration. Common settings include:

- Database connection strings
- Redis (optional): `Redis:ConnectionString` (e.g. `localhost:6379`), `Redis:InstanceName` (key prefix). Used by the Gateway and any service that registers `AddRedisDistributedCache` from `Healthy.Shared.Infrastructure.Caching`
- **CORS**: Optional section `Cors`. When absent, any origin is allowed (backward compatibility). When present: set `AllowAnyOrigin: true` for development, or set `AllowAnyOrigin: false` and `AllowedOrigins: ["https://your-frontend.com"]` for production so only listed origins can call the API.
- **Correlation ID**: Every request gets a tracing ID. The Gateway and all APIs use the `X-Correlation-ID` header: if the client sends it, that value is propagated; otherwise one is generated. The same ID is forwarded to backend APIs and returned in the response. Use it to correlate logs across the Gateway and services. Backend code can resolve `ICorrelationIdAccessor` to read the current request’s correlation ID. **Structured logging**: Correlation ID is added to the log scope for each request (middleware) and is included in the command and query logs written by the logging decorator and in global exception logs. Standard log property names (e.g. `CorrelationId`, `RequestName`, `RequestId`, `ElapsedMilliseconds`, `EventType`, `MessageId`) are defined in `Healthy.Shared.Application.Logging.LogPropertyNames` so sinks (e.g. Elasticsearch, Seq) get consistent fields.
- **Distributed tracing and metrics (OpenTelemetry)**: All APIs and the Gateway use OpenTelemetry for traces and metrics. **Tracing**: HTTP requests (incoming and outgoing) are instrumented automatically. RabbitMQ publish/consume propagates W3C trace context via message headers so a single trace can span HTTP → outbox write → outbox processor publish → RabbitMQ → consume → handler. Trace context is persisted in the outbox when enqueueing and restored when the processor publishes. **Metrics**: ASP.NET Core and HttpClient instrumentation emit request count and duration (e.g. `http.server.duration`). Same export as traces: OTLP and/or console. Configure per app: `OpenTelemetry:ServiceName` (defaults to the API name), `OpenTelemetry:DeploymentEnvironment` (optional; when unset, falls back to `ASPNETCORE_ENVIRONMENT` or `DOTNET_ENVIRONMENT` so traces/metrics are tagged with e.g. Development, Production for filtering in the backend), `OpenTelemetry:OtlpEndpoint` (e.g. `http://localhost:4318`; when set, console exporter defaults to off), `OpenTelemetry:EnableConsoleExporter` (when unset: true if no OTLP endpoint, false if OTLP is set). The outbox table has optional `TraceParent` and `TraceState` columns; run the `AddOutboxTraceContext` migration in each bounded context that uses the outbox (Appointment, Billing, Patient, Staff, Inventory, MedicalRecords).
- **Application retry**: Command and query handlers are wrapped by a decorator pipeline (`Logging` → `Validation` → `Retry`, registered by `AddCqrsHandlers`); the retry decorator applies to commands only. Critical operations (all commands) use an application-level Polly retry pipeline in addition to EF Core’s DB retry. Transient failures (e.g. Npgsql connection/timeout, `DbUpdateException` with transient inner) are retried with exponential backoff and jitter. Optional config section `ApplicationRetry`: `MaxRetryAttempts` (default 3), `InitialDelayMs` (default 500).
- Service endpoints
- Authentication/Authorization settings
- Logging configuration

## Communication Between Services

Services communicate via:

- **REST APIs**: HTTP/HTTPS for synchronous communication
- **Message Queue (RabbitMQ)**: For asynchronous integration events. Services publish to the `healthy.exchange` (topic) with routing keys (e.g. `patient.created`, `appointment.completed`).

### No distributed transactions (design)

Cross-service flows **do not** use distributed transactions (no two-phase commit, no distributed saga coordinator). This is intentional: each service commits its own database transaction; cross-service effects are achieved asynchronously via messaging.

**Guarantees we rely on instead:**

| Concern | Approach |
| ------- | -------- |
| **Publisher**: event not lost after commit | **Transactional outbox**: the event is written in the same DB transaction as the business data; a background processor publishes to the broker. If publish fails, the event remains in the outbox for retry. |
| **Consumer**: duplicate or retried messages | **Idempotent handlers**: consumers are implemented so processing the same message more than once does not create duplicate or incorrect side effects (e.g. “create draft for appointment” skips if a draft already exists). At-least-once delivery is safe. |
| **Consumer**: poison / repeated failure | **Retries + DLQ**: after a configured number of delivery attempts, the message is moved to a dead-letter queue so the rest of the queue is not blocked. Ops can inspect and repair or re-publish. |

When adding new integration flows, keep **one transaction per service** and implement **idempotent** event handlers so these guarantees hold.

### Integration events (published)

| Integration event | Publisher | Routing key |
| ----------------- | --------- | ----------- |
| PatientCreatedIntegrationEvent | Patient | `patient.created` |
| PatientUpdatedIntegrationEvent | Patient | `patient.updated` |
| StaffCreatedIntegrationEvent | Staff | `staff.staff.created` |
| StaffUpdatedIntegrationEvent | Staff | `staff.staff.updated` |
| AppointmentCreatedIntegrationEvent | Appointment | `appointment.created` |
| AppointmentConfirmedIntegrationEvent | Appointment | `appointment.confirmed` |
| AppointmentRescheduledIntegrationEvent | Appointment | `appointment.rescheduled` |
| AppointmentCancelledIntegrationEvent | Appointment | `appointment.cancelled` |
| AppointmentCompletedIntegrationEvent | Appointment | `appointment.completed` |
| AppointmentNoShowIntegrationEvent | Appointment | `appointment.noshow` |
| MedicalRecordCreatedIntegrationEvent | MedicalRecords | `medicalrecords.record.created` |
| MedicalRecordUpdatedIntegrationEvent | MedicalRecords | `medicalrecords.record.updated` |
| ItemCreatedIntegrationEvent | Inventory | `inventory.item.created` |
| ItemUpdatedIntegrationEvent | Inventory | `inventory.item.updated` |
| InvoiceCreatedIntegrationEvent | Billing | `billing.invoice.created` |
| InvoiceUpdatedIntegrationEvent | Billing | `billing.invoice.updated` |

### Consumed vs unconsumed events

The table below lists every integration event, whether it has a consumer today, and who consumes it (or that it is for future use). Events with no consumer are still **published** so that downstream systems can subscribe later (e.g. audit, analytics, cache invalidation) without changing publishers.

| Routing key | Publisher | Status | Consumer / intended use |
| --- | --- | --- | --- |
| `patient.created` | Patient | **Consumed** | MedicalRecords — creates an initial "Registration" medical record so the patient has a chart. Notification — notifies on patient creation. |
| `patient.updated` | Patient | Unconsumed | Future use: e.g. cache invalidation, audit, sync to search/analytics. |
| `staff.staff.created` | Staff | Unconsumed | Future use: e.g. Staff or Appointment cache, audit. |
| `staff.staff.updated` | Staff | Unconsumed | Future use: e.g. cache invalidation, audit. |
| `appointment.created` | Appointment | **Consumed** | Notification — appointment-created notification. |
| `appointment.confirmed` | Appointment | **Consumed** | Notification — appointment-confirmed notification. |
| `appointment.rescheduled` | Appointment | **Consumed** | Notification — appointment-rescheduled notification. |
| `appointment.cancelled` | Appointment | **Consumed** | Billing — cancels the draft invoice linked to that appointment (by `AppointmentId`), if any. Notification — appointment-cancelled notification. |
| `appointment.completed` | Appointment | **Consumed** | Billing — creates a draft invoice for the patient. Notification — appointment-completed notification. |
| `appointment.noshow` | Appointment | **Consumed** | Notification — no-show notification. |
| `medicalrecords.record.created` | MedicalRecords | Unconsumed | Future use: e.g. audit, search index. |
| `medicalrecords.record.updated` | MedicalRecords | Unconsumed | Future use: e.g. audit, search index. |
| `inventory.item.created` | Inventory | Unconsumed | Future use: e.g. catalog sync, low-stock alerts. |
| `inventory.item.updated` | Inventory | Unconsumed | Future use: e.g. catalog sync, low-stock alerts. |
| `billing.invoice.created` | Billing | **Consumed** | Notification — invoice-created notification. |
| `billing.invoice.updated` | Billing | Unconsumed | Future use: e.g. audit, notifications, reporting. |

**Summary:** Eight events are consumed today by at least one service: `patient.created` (MedicalRecords, Notification), `appointment.completed` and `appointment.cancelled` (Billing, Notification), and `appointment.created`, `appointment.confirmed`, `appointment.rescheduled`, `appointment.noshow`, `billing.invoice.created` (Notification). The other eight are published for consistency and for future consumers; add handlers and subscriptions when you need them (see [Event consumption (how to add a consumer)](#event-consumption-how-to-add-a-consumer)).

### Event consumers (who is affected)

| Event | Consumer service | Effect |
| --- | --- | --- |
| `appointment.completed` | Billing | Creates a draft invoice for the patient. |
| `appointment.cancelled` | Billing | Cancels the draft invoice linked to that appointment (by `AppointmentId`), if any. |
| `patient.created` | MedicalRecords | Creates an initial "Registration" medical record so the patient has a chart. |
| `patient.created`, `appointment.created`, `appointment.confirmed`, `appointment.rescheduled`, `appointment.cancelled`, `appointment.completed`, `appointment.noshow`, `billing.invoice.created` | Notification | 8 subscriptions, one per routing key (notifications). |

The authoritative list of routing keys, queues, subscriptions and known delivery limits (including the JSON casing mismatch between producers and consumers, and the hard-coded `healthy.exchange` in producers) is the [event catalogue](docs/events/catalogue-evenements.md) (routing and subscriptions: section 2; delivery guarantees and known limits: section 5).

### Eventual consistency (cross-service flows)

Flows that span services via integration events are **asynchronous and eventually consistent**. The publishing service commits its state and enqueues the event; the consuming service processes it later. Do not assume immediate visibility of side effects in another service.

#### Expected delay

- **Typical**: From a few hundred milliseconds to a few seconds. Delay is the sum of: (1) outbox processor poll and publish (see `OutboxProcessor:IntervalSeconds`), (2) broker delivery, (3) consumer pickup and handler execution.
- **Under load or after outages**: Can be longer (queue backlog, retries). DLQ and outbox `Error` / `ProcessedAtUtc` help diagnose stuck or failed messages.

#### Expected behavior

| Flow | What to expect |
| ---- | -------------- |
| **Appointment completed → Billing** | After an appointment is completed, a draft invoice is created in Billing asynchronously. The draft may not appear in Billing APIs or UI until the event is processed. Poll or refresh the patient’s invoices if you need to show the new draft shortly after completion. |
| **Appointment cancelled → Billing** | The draft invoice linked to that appointment (by `AppointmentId`) is cancelled asynchronously. The invoice may still show as Draft briefly; after processing it will be Cancelled. |
| **Patient created → MedicalRecords** | An initial “Registration” medical record is created asynchronously. The record may not be visible immediately after patient creation. |

#### Design implications

- **APIs and UIs**: Do not rely on cross-service side effects being visible in the same request or the next immediate request. Prefer polling, refresh, or “pending” states when showing data that depends on another service’s event handling.
- **Idempotency**: Consumers are designed so duplicate deliveries do not create duplicate side effects (e.g. Billing creates at most one draft per appointment and skips if one already exists). Retries and at-least-once delivery are safe.
- **Failures**: If a consumer fails repeatedly, the message is moved to a dead-letter queue (see [Messaging resilience](#messaging-resilience-retry-and-idempotency)). The cross-service effect will not occur until the message is repaired and reprocessed (or re-published). Monitor DLQs and outbox errors.

### Event consumption (how to add a consumer)

Services can consume events from RabbitMQ by:

1. Implementing `IIntegrationEventHandler<TEvent>` (from `Healthy.Shared.Application`) for the integration event type.
2. In the service’s Infrastructure `DependencyInjection`, registering the handler and calling `AddIntegrationEventConsumer(config => config.AddSubscription<TEvent>("queue-name", "routing.key"))`.

**Example**: Billing consumes `appointment.completed`. When an appointment is completed, the Billing API creates a draft invoice for the patient. Queue: `billing.appointment.completed`, routing key: `appointment.completed`. Ensure `ConnectionStrings:RabbitMQ` is set in the consuming service’s configuration.

### Messaging resilience, retry, and idempotency

- **Publisher**: The RabbitMQ publisher keeps a connection factory and recreates the connection when it drops (e.g. broker restart, partition). The client’s automatic recovery is enabled; on connection shutdown the channel is invalidated and recreated on next publish. Publishes are retried (Polly, exponential backoff) on transient failures.
- **Transactional outbox (avoids publish-after-commit)**: To avoid committing the DB and then failing to publish (which would leave the system inconsistent), **do not publish integration events from the request path after commit**. Instead, use the outbox: integration events are written to an `OutboxMessages` table in the **same transaction** as the business data. The command handler calls `IUnitOfWork.SaveChangesAsync()` **after** dispatching domain events, so handlers write to the outbox via `IOutboxWriter` before the single commit. A background processor then reads unprocessed rows and publishes to RabbitMQ. If publish fails, the event is **not lost** (it stays in the outbox for retry). Use `IOutboxWriter` in domain event handlers; do not inject `IMessagePublisher` there. Register the processor with `AddOutboxProcessor(configuration)`.
- **Politique d'échec de l'outbox** : le processeur retente à chaque scrutation les publications en échec. `OutboxProcessor:MaxPublishAttempts` (défaut 0 = illimité) permet de plafonner : au-delà de ce nombre d'échecs par message, la ligne n'est plus retentée (elle reste avec `Error` renseigné, pour l'exploitation et la supervision). La taille du lot et l'intervalle se règlent par `OutboxProcessor:BatchSize` (plafonné à 100) et `OutboxProcessor:IntervalSeconds`. Les lignes sont réservées par un bail (`OutboxProcessor:LeaseSeconds`, défaut 60, strictement positif) : plusieurs instances d'un même service peuvent tourner côte à côte (bail posé avec `FOR UPDATE SKIP LOCKED`), et une publication qui dépasse la moitié du bail est annulée, la ligne étant reprise à l'expiration du bail.
- **Consommateur – retries maximum et file morte (DLQ)** : un message en échec est **retenté avec un délai** : le consommateur publie une copie confirmée dans une file de retry par palier `<file>.retry.<délai en ms>ms` (file à TTL qui renvoie le message dans la file principale), par défaut après 5 s, 30 s puis 2 min (`WithRetryDelays(...)`). Le compteur de retries voyage dans l'en-tête `x-retry-count` : il survit aux redémarrages et fonctionne entre instances. `MaxRetryCount` (défaut 3) est le nombre de retries **après** la première tentative : un gestionnaire est donc appelé au plus 4 fois. Une fois les retries épuisés, une copie confirmée part dans la **file morte** `<file>.dlq` (par exemple `billing.appointment.completed.dlq`) avec les en-têtes `x-retry-count` et `x-last-error`, puis l'original est acquitté ; un message illisible part directement en DLQ, sans retry. La copie est confirmée par le courtier **avant** l'acquittement de l'original : aucun message n'est perdu entre les deux. Si la file cible a disparu, l'hôte la redéclare et retente la copie une fois (voir le catalogue). Un message de la DLQ se rejoue en le republiant (procédure dans [docs/RUNBOOKS.md](docs/RUNBOOKS.md)) ; voir [docs/events/catalogue-evenements.md](docs/events/catalogue-evenements.md) section 5. Se configure par `WithMaxRetryCount(n)`, `WithRetryDelays(...)`, `WithDeadLetterQueue(false)` ou `WithDeadLetterQueueSuffix(".dlq")` sur le builder.
- **Consumer – Idempotency**: The consumer **claims** each message (by stable `MessageId` or body hash) before processing so only one instance handles it; an already **processed** message is acked without reprocessing, whereas a message whose claim is still **in progress** (another instance, or a crashed one) is never acked without processing: it goes through the first retry queue without consuming a retry attempt and is handled once the claim has expired. A store outage does not lose the message (requeue after a delay; a failed claim release does not block the retry or DLQ). On handler failure the claim is removed so the message can be redelivered. The store is **durable by default**: `AddIntegrationEventConsumer` registers `ProcessedMessageStoreEfCore` as soon as an `IProcessedMessageStoreDbContext` is registered (add the `ProcessedIntegrationMessages` table, run a migration), and throws at startup otherwise; the in-memory store is only for tests (`WithProcessedMessageStore<ProcessedMessageStoreInMemory>()`). The claim is atomic (`INSERT … ON CONFLICT`), lasts 5 minutes (`ProcessedMessages:ClaimTtlMinutes`) and is extended to 7 days once the message is processed (`ProcessedMessages:ProcessedTtlDays`); expired rows are purged hourly (`ProcessedMessages:PurgeIntervalMinutes`). A handler that throws `PermanentIntegrationEventException` sends the message straight to the DLQ without retry. Disable with `WithIdempotency(false)` if needed.

**Example (custom options)**: `AddIntegrationEventConsumer(config => config.WithMaxRetryCount(5).WithIdempotency(true).AddSubscription<AppointmentCompletedIntegrationEvent>("billing.appointment.completed", "appointment.completed"))`.

## Development Guidelines

1. **Service Independence**: Each microservice should be independently deployable
2. **API Contracts**: Define clear API contracts between services
3. **Error Handling**: Implement consistent error handling across services
4. **Logging**: Use structured logging for better observability
5. **Testing**: Write unit and integration tests for each service
6. **Documentation**: Keep API documentation up to date

## Production and deployment checklist

Use this checklist when deploying to staging or production. The repo and default config are aimed at local development; production requires explicit configuration and no secrets in source control.

### Secrets and configuration

| Do | Don't |
| -- | ----- |
| **Store secrets outside the repo.** Use environment variables, a secret manager (e.g. Azure Key Vault, HashiCorp Vault, Kubernetes secrets), or your platform’s config injection. | Commit connection strings, passwords, or API keys in `appsettings.json` or `.env`. |
| **Override in production:** `ConnectionStrings:DefaultConnection`, `ConnectionStrings:RabbitMQ`, `Redis:ConnectionString`, `Authentication:Authority`, `Authentication:Audience`, and any other sensitive values. | Rely on defaults (e.g. `localhost`, `postgres/postgres`, `guest:guest`) in production. |
| Use **strong DB and broker credentials** and restrict network access to PostgreSQL and RabbitMQ. | Use `postgres`/`postgres` or `guest`/`guest` in production. |
| Prefer **one config source** (e.g. env vars) so you can deploy the same image with different env per environment. | Mix hardcoded production URLs in appsettings with env-only secrets (error-prone). |

**Sensitive settings to externalize:** Database connection strings, RabbitMQ connection string, Redis connection string (if used), Keycloak (or IdP) authority URL and audience, and any API keys or signing keys.

### CORS

| Environment | Configuration |
| --- | --- |
| **Development** | `Cors:AllowAnyOrigin: true` or omit CORS (default allows any origin). |
| **Production** | Set `Cors:AllowAnyOrigin: false` and `Cors:AllowedOrigins: ["https://your-frontend-domain.com", "https://admin.your-domain.com"]` for every API and the Gateway that the browser calls. Do **not** use `*` or allow any origin in production. |

Apply CORS settings to the **Gateway** (browser calls the Gateway) and to any API that might be called directly from the browser (e.g. if you have a separate admin app). Backend-to-backend calls (Gateway → APIs) do not use browser CORS.

### Authentication and authorization

| Item | Action |
| --- | --- |
| **Enable auth in production** | Set `Authentication:Authority` to your production Keycloak (or OIDC) URL (e.g. `https://auth.your-domain.com/realms/healthy`) and `Authentication:Audience` to the API audience. Without an authority, in `Development` only, requests are authenticated as a development identity (roles from `Authentication:Development:Roles`, `admin` by default) and the same policies apply; outside `Development`, the application refuses to start without `Authentication:Authority`. |
| **HTTPS** | Use HTTPS for the Gateway and all APIs. Configure Kestrel or the reverse proxy (e.g. TLS termination at load balancer) and redirect HTTP → HTTPS where appropriate. |
| **Keycloak / IdP** | Create a production realm and client; ensure roles are included in the access token (realm or client roles) so `[Authorize(Roles = "...")]` works. Restrict Keycloak admin and avoid default credentials. |
| **Swagger / OpenAPI** | Disable or protect Swagger in production (e.g. don’t enable in non-Development, or put it behind auth / VPN). |

### Service discovery and topology

The system does **not** include a service-discovery client (e.g. Consul, Kubernetes discovery). Backend URLs are configured explicitly.

| Component | What to configure |
| --- | --- |
| **Gateway** | `ReverseProxy:Clusters` in the Gateway’s config: each cluster (e.g. `patient-api`, `billing-api`) needs `Destinations:default:Address` set to the **production URL** of that API (e.g. `https://patient-api.your-domain.com` or `https://internal-gateway/svc/patient`). Replace localhost addresses with real endpoints. |
| **APIs** | Each API must be reachable at the URL the Gateway uses. No discovery protocol is required: use config or env (e.g. `GATEWAY__REVERSEPROXY__CLUSTERS__PATIENT-API__DESTINATIONS__DEFAULT__ADDRESS=https://patient-api.internal`). |
| **Databases and RabbitMQ** | Each API needs the correct `ConnectionStrings:DefaultConnection` and `ConnectionStrings:RabbitMQ` for the environment (e.g. managed PostgreSQL and RabbitMQ). Ensure network/security groups allow the APIs to reach these. |
| **Health and probes** | The Gateway’s `/health` probes each backend’s `/health`. Ensure backend URLs in the Gateway config are the same ones used for health checks (and that health endpoints are reachable from the Gateway). |

For Kubernetes or similar: deploy each API and the Gateway as separate workloads; inject config via ConfigMaps and secrets and set cluster addresses to internal service URLs (e.g. `https://patient-api:443`).

### Other production considerations

- **Logging**: Send logs to a central sink (e.g. Elasticsearch, Seq, cloud logging). Use structured logging and the standard property names (see [Configuration](#configuration)); set log level appropriately (e.g. `Information` or `Warning` in production).
- **Tracing**: Set `OpenTelemetry:OtlpEndpoint` to your OTLP collector (e.g. Jaeger, Grafana Tempo) so traces are exported; leave console exporter off (default when OTLP is set).
- **Rate limiting**: Review `RateLimiting` section per service; adjust `PermitLimit` and `WindowSeconds` for production load, or set `Disabled: true` only if you handle throttling elsewhere.
- **Migrations**: Run EF Core migrations as part of your deployment or a dedicated migration job; do not rely on auto-migrate at startup unless that is an explicit choice for your environment.

## Troubleshooting

### Port conflicts

Ports 5432, 5672, 15672, 6379, 8080 must be free for Docker. If in use, stop the conflicting process or change the host port in `docker-compose.yml`. For Redis, set `REDIS_PORT` in `.env` instead (e.g. `REDIS_PORT=6380`) and point `Redis:ConnectionString` to `localhost:6380`.

### Database connection issues

1. Ensure Docker is running and `docker compose up -d` has been run.
2. Check that migrations have been applied (see [Run database migrations](#3-run-database-migrations)).
3. Connection strings in each API’s `appsettings.json` use `Host=localhost;Port=5432;Database=<ServiceDb>;Username=postgres;Password=postgres`. If you changed `.env`, ensure Postgres user/password match.

### EF Core migrations

Install the EF Core global tool if needed: `dotnet tool install --global dotnet-ef`. Run migrations from each service’s **Api** project directory with `--project` pointing to the **Infrastructure** project. On Windows, if the multi-command migration block fails, run each `cd ... && dotnet ef database update ...` line separately (or use Git Bash / WSL).

### Service discovery and URLs

For local development, the Gateway and appsettings use localhost URLs. For production, configure backend addresses explicitly (see [Production and deployment checklist – Service discovery and topology](#service-discovery-and-topology)).

## Contributing

1. Create a feature branch
2. Make your changes
3. Ensure all tests pass
4. Submit a pull request

## License

[Specify license]

## Contact

[Add contact information]
