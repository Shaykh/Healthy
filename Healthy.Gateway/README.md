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

```bash
cd Healthy.Gateway
dotnet run
```

Ensure the backend APIs you call are running on the ports above (see each service README). Example: `https://localhost:7011/api/invoices` is proxied to `https://localhost:7012/api/invoices`.

## Configuration

Backend addresses are in `appsettings.json` under `ReverseProxy` → `Clusters`. Override in `appsettings.Development.json` or environment-specific config as needed.
