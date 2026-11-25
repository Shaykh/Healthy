# Healthy.Gateway

YARP (Yet Another Reverse Proxy) API gateway for the Healthy hospital management system. Forwards requests to the backend microservices by path prefix.

## Ports

- **HTTP**: 5160  
- **HTTPS**: 7011  
- **Health**: `GET /health` (aggregated, 503 if a backend is down), `GET /health/ready` (alias) and `GET /health/live` (liveness, no dependency, 200)

## Routes

| Path prefix           | Backend (HTTPS)   |
|-----------------------|-------------------|
| `/api/patients`       | localhost:7007    |
| `/api/staff`          | localhost:7010    |
| `/api/invoices`       | localhost:7012    |
| `/api/items`          | localhost:7008    |
| `/api/medicalrecords` | localhost:7009    |
| `/api/appointments`   | localhost:7006    |

## Run

From repo root:

```bash
dotnet run --project Healthy.Gateway/src/Healthy.Gateway/Healthy.Gateway.csproj
```

Or from this folder:

```bash
cd Healthy.Gateway
dotnet run --project src/Healthy.Gateway/Healthy.Gateway.csproj
```

Ensure the backend APIs you call are running on the ports above (see each service README). Example: `https://localhost:7011/api/invoices` is proxied to `https://localhost:7012/api/invoices`.

## Configuration

Backend addresses are in `src/Healthy.Gateway/appsettings.json` under `ReverseProxy` → `Clusters`. Override in `src/Healthy.Gateway/appsettings.Development.json` or environment-specific config as needed.

### Timeouts (Gateway → backends)

- **Request activity timeout**: Each cluster has `ReverseProxy:Clusters:<id>:HttpRequest:ActivityTimeout` (default in this repo: `00:00:30`). If there is no activity (no bytes sent/received) for this duration, the proxy cancels the request. Override per cluster if some backends need longer (e.g. long-running reports).
- **Connect timeout**: TCP connect to the backend is limited by `CircuitBreaker:ConnectTimeoutSeconds` (default: 10). Increase if backends are slow to accept connections (e.g. cold start).

So slow or stuck backends do not hold gateway connections indefinitely; tune these values for your environment.
