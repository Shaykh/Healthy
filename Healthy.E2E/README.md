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
- Ensure the Gateway’s `ReverseProxy:Clusters` point to the running APIs (default appsettings use localhost ports for Billing, etc.).

## What is tested

- **Gateway health:** `GET /health` returns 200 (all backends healthy) or 503 (at least one backend down).
- **Gateway → API proxy:** `GET /api/invoices`, `/api/patients`, `/api/staff`, `/api/appointments`, `/api/items`, `/api/medicalrecords`, `/api/notifications` each return 200 (auth off) or 401 (auth on). When 200, response is JSON (Content-Type).

**Note:** Proxy tests for an API will fail (e.g. 502/503 or timeout) if that backend is not running. Start only the APIs you need, or start all seven backends to pass every test.

## Solution structure

- `Healthy.E2E.slnx` – solution that references the E2E test project only.
- `tests/Healthy.E2E.Tests/` – xUnit project; no project references to Gateway or APIs (tests call the stack over HTTP).
