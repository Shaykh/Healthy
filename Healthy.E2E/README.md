# Healthy.E2E

End-to-end tests that run against a live stack (Gateway + at least one API). They catch configuration and contract issues that unit tests do not.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/) (for infrastructure)
- From the **repository root**: infrastructure running (`docker compose up -d`), plus Gateway and at least the Billing API running

## Quick run on the full stack (recommended)

From the **repository root** (Docker required; the resilience tests also drive `docker compose`):

```bash
docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build
dotnet test Healthy.E2E/Healthy.E2E.slnx                      # Keycloak mode (default)

# Development mode (no Keycloak token): restart the stack with an empty authority
HEALTHY_AUTH_AUTHORITY= docker compose -f docker-compose.yml -f docker-compose.full.yml up -d
E2E__AuthMode=Development dotnet test Healthy.E2E/Healthy.E2E.slnx
```

## Quick run with processes on the host

1. **Start infrastructure** (from repo root):

   ```bash
   docker compose up -d
   ```

2. **Start the Gateway** (from repo root, one terminal):

   ```bash
   dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj
   ```

3. **Start the Billing API** (from repo root, another terminal):

   ```bash
   dotnet run --project Healthy.Billing/src/Healthy.Billing.Api/Healthy.Billing.Api.csproj
   ```

4. **Run E2E tests** (from repo root or from this folder):

   ```bash
   cd Healthy.E2E
   dotnet test
   ```

   Or from repo root:

   ```bash
   dotnet test Healthy.E2E/Healthy.E2E.slnx
   ```

## Configuration

- **Gateway URL:** Default `http://localhost:5160`. Override with `E2E:GatewayBaseUrl` in `tests/Healthy.E2E.Tests/appsettings.E2E.json` or environment variable `E2E__GatewayBaseUrl` (e.g. `https://localhost:7011` for HTTPS; tests accept self-signed certs).
- **Authentication mode (`E2E:AuthMode` or `E2E__AuthMode`):** `Keycloak` (default) or `Development`; it must match the stack (`HEALTHY_AUTH_AUTHORITY`, see `docs/RUNBOOKS.md`). Each test expects **one** status according to the mode.
  - `Keycloak`: the fixture gets a token by *password grant* on the realm user `e2e-admin` (development password in `docker/keycloak/realm-healthy.json`); a request without a valid token gets 401. Settings: `E2E:KeycloakTokenUrl`, `E2E:KeycloakClientId`, `E2E:KeycloakUsername`, `E2E:KeycloakPassword`; `E2E:BearerToken` / `E2E__BearerToken` imposes a token instead.
  - `Development`: no token is needed (development identity, role `admin`); a request without a token gets 200.
- **Docker-driven scenarios:** the resilience tests run `docker compose stop|pause billing-api` from the repository root (compose « full »); they need the `docker` CLI. `E2E__ComposeProject` sets the Compose project name if it differs from the folder name.
- Ensure the Gateway’s `ReverseProxy:Clusters` point to the running APIs (compose « full »: container addresses; default appsettings use localhost ports).

## What is tested

All tests run sequentially (single collection, one shared fixture), on the full stack.

- Gateway health: `GET /health` → 200, every backend `Healthy`; `GET /health/live` → 200.
- Gateway → API proxy (authenticated): `GET /api/invoices`, `/api/v1/invoices`, `/api/patients`, `/api/staff`, `/api/items`, `/api/appointments/patient/{id}`, `/api/medicalrecords/patient/{id}`, `/api/notifications?targetId={id}` → 200 JSON (Appointment, MedicalRecords and Notification expose no list at the root).
- Unknown route (e.g. `GET /api/nonexistent`) → 404.
- Invoices response shape: JSON has top-level `items`, `page`, `pageSize`, `totalCount`.
- ProblemDetails: unknown patient → 404 `application/problem+json` with `status`, `detail`.
- Correlation ID: send `X-Correlation-ID` → same value in response header.
- Authentication: no token → 401 (Keycloak) or 200 (Development); invalid token → 401 (Keycloak) or 200 (Development); valid token → 200.
- Patient CRUD: POST create → GET by id → PUT update → DELETE → GET 404.
- Cross-service: create patient and staff → create appointment → GET appointments by patient id → appointment present.
- Event-driven: appointment confirmed then completed → draft invoice visible through the Gateway within 15 seconds.
- Resilience (Docker): `stop billing-api` → `/health` 503, then 200 after `start`; `pause billing-api` (slow backend) → 504 after the cluster `ActivityTimeout` (30 s), restored with `unpause`.

**Note:** Proxy tests for an API will fail if that backend is not running: start all seven backends (compose « full »).

## What can be tested

Ideas for additional E2E tests (not yet implemented):

- **Pagination:** `GET /api/invoices?page=2&pageSize=5` (or other list endpoints) → 200 and response has `page`, `pageSize`, `items`; optional filter query params (e.g. `patientId`, `status`).
- **GET by id:** `GET /api/invoices/{id}` or `GET /api/patients/{id}` with a valid id → 200 and expected fields; with non-existent id → 404 and ProblemDetails.
- **400 and ProblemDetails:** `POST /api/patients` (or another resource) with invalid or empty body → 400 and `application/problem+json` with `status`, `detail`, and optionally `extensions["code"]`; same for invalid query (e.g. `page=0` or `pageSize=101`).
- **Other versioned routes:** `GET /api/v1/patients`, `GET /api/v1/staff`, etc. → 200 or 401 (same as unversioned).
- **Swagger:** `GET /swagger` (or Gateway Swagger index) → 200; `GET /swagger/docs/{clusterId}.json` (e.g. `billing`) → 200 and valid OpenAPI JSON.
- **Method not allowed:** Unsupported method on a known route (e.g. `POST /api/nonexistent`) → 405 where applicable.
- **CORS:** `OPTIONS /api/invoices` (when CORS is enabled) → 200/204 and expected `Access-Control-*` headers.
- **Invoice CRUD:** POST invoice → GET by id → PUT (if supported) → DELETE → GET 404; skip when 401.
- **Item or Staff create:** `POST /api/items` or `POST /api/staff` with minimal valid body → 201 or 401; assert Location or response shape.
- **Resilience:** Circuit breaker (repeated failures → 503 from the Gateway); other backends stopped or slow.

## Solution structure

- `Healthy.E2E.slnx` – solution that references the E2E test project only.
- `tests/Healthy.E2E.Tests/` – xUnit project; no project references to Gateway or APIs (tests call the stack over HTTP).
