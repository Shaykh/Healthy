# Healthy.Gateway

YARP (Yet Another Reverse Proxy) API gateway for the Healthy hospital management system. Forwards requests to the backend microservices by path prefix.

## Ports

- **HTTP**: 5160  
- **HTTPS**: 7011  
- **Health**: `GET /health`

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
