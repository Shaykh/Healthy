# Healthy.Dashboard

Angular SPA for **system administration** of the Healthy hospital platform. It is intended to call the **API Gateway** only (see repository root `README.md`), with optional Keycloak JWTs aligned with backend RBAC.

## UI stack

- **[PrimeNG](https://primeng.org/)** — component library (import per component, e.g. `primeng/button`, `primeng/card`).
- **[@primeuix/themes](https://www.npmjs.com/package/@primeuix/themes)** — Aura theme preset via `providePrimeNG()` in `src/app/app.config.ts`.
- **[PrimeIcons](https://primeng.org/icons)** — icon font (`pi pi-*`), included in `angular.json` styles.

## Prerequisites

- [Node.js](https://nodejs.org/) LTS (includes npm)
- Running **Healthy.Gateway** (and backing APIs) when exercising API calls

## Quick start

```bash
cd Healthy.Dashboard
npm install
npm start
```

Open `http://localhost:4200/`. Development builds use `src/environments/environment.development.ts` (`gatewayUrl` defaults to `http://localhost:5160` — HTTP gateway per backend README).

## Build

```bash
npm run build
```

Production configuration uses `src/environments/environment.ts` (`gatewayUrl` empty so APIs can be same-origin when the app is hosted behind the Gateway).

## Layout

| Path | Purpose |
| --- | --- |
| `src/app/core/` | Auth placeholder, HTTP interceptors (Gateway base URL, Bearer token, correlation ID) |
| `src/app/layout/` | Admin shell (nav + content area) |
| `src/app/features/` | Domain features — start new areas here (e.g. `patients`, `billing`) |

See `docs/FRONTEND_ARCHITECTURE.md` at the repo root for API, OIDC, and RBAC alignment.

## Next steps

1. Add **angular-oauth2-oidc** or **Keycloak** JS adapter and implement login / token refresh in `AuthService`.
2. Add **route guards** for roles (`admin`, `billing_staff`, …) matching backend policies.
3. Add feature modules and lazy routes from `AdminShellComponent`.
