# Healthy.E2E

End-to-end tests that run against a live stack (Gateway + at least one API). They catch configuration and contract issues that unit tests do not.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/) (for infrastructure)
- From the **repository root**: infrastructure running (`docker compose up -d`), plus Gateway and at least the Billing API running

## Quick run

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
- **Bearer token (optional):** Set `E2E:BearerToken` or `E2E__BearerToken` to run the “valid token → 200/401” test (e.g. from Keycloak). Leave empty to skip that assertion.
- Ensure the Gateway’s `ReverseProxy:Clusters` point to the running APIs (default appsettings use localhost ports for Billing, etc.).

## What is tested

- Gateway health (`GET /health` → 200 or 503); Gateway → Billing (`GET /api/invoices` → 200 or 401).
- Gateway → API proxy: `GET /api/patients`, `/api/staff`, `/api/appointments`, `/api/items`, `/api/medicalrecords`, `/api/notifications` → 200 or 401; when 200, response is JSON.
- Versioned route `GET /api/v1/invoices` → 200 or 401.
- Unknown route (e.g. `GET /api/nonexistent`) → 404.
- Invoices response shape: when 200, JSON has top-level `items`, `page`, `pageSize`, `totalCount`.
- ProblemDetails on 4xx: when 401 or 404, `Content-Type: application/problem+json` and body has `status`, `detail`.
- Correlation ID: send `X-Correlation-ID` → same value in response header.
- No token → 200 or 401; with configured Bearer token → 200 or 401 (token optional).
- Resilience/messaging tests are skipped (manual/optional); see skip messages and `docs/RUNBOOKS.md`.
- Patient CRUD: POST create → GET by id → PUT update → DELETE → GET 404 (skipped when auth returns 401).
- Cross-service: create patient → create appointment (with one staff) → GET appointments by patient id → assert new appointment present (skipped when auth or missing staff).

**Note:** Proxy tests for an API will fail (e.g. 502/503 or timeout) if that backend is not running. Start only the APIs you need, or start all seven backends to pass every test.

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
- **Resilience:** Circuit breaker (repeated failures → 503/502 from Gateway); timeout (slow backend → 504/503); health when backend down (manual/skipped test already exists).

## Solution structure

- `Healthy.E2E.slnx` – solution that references the E2E test project only.
- `tests/Healthy.E2E.Tests/` – xUnit project; no project references to Gateway or APIs (tests call the stack over HTTP).
