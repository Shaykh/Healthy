# Healthy.Dashboard

Angular SPA for **system administration** of the Healthy hospital platform. It is intended to call the **API Gateway** only (see repository root `README.md`), with optional Keycloak JWTs aligned with backend RBAC.

## Dashboard features

The app is the **single browser entry point** for operators and administrators: all data flows through the Gateway (`/api/...` / `/api/v1/...`), with role-based access mirroring the backend (see root `README.md` — Authorization (RBAC)).

### Implemented today

| Area | What you get |
| --- | --- |
| **Shell** | Admin layout with sidebar navigation and main content area (`AdminShellComponent`). |
| **Overview** | Landing page describing how to extend the app (`AdminDashboardComponent`). |
| **API access** | `HttpClient` with interceptors: Gateway base URL from `environment`, optional `Authorization: Bearer`, `X-Correlation-ID` per session. |
| **Configuration** | Per-environment `gatewayUrl` and `keycloak` in `src/environments/` (dev: Gateway on port 5160, Keycloak on 8080). |
| **Sign-in (Keycloak)** | `keycloak-js` with Authorization Code + PKCE (`check-sso`). `AuthService` runs at app init; shell shows Sign in / Sign out and username when `keycloak.enabled` is true. |
| **RBAC (UI)** | `authGuard` on the shell; `policyGuard(Policies.…)` on routes (aligned with `Healthy.Shared` policies). `AccessDeniedComponent` at `/access-denied`. Effective JWT roles merge realm + client scopes like the Gateway. |
| **Navigation** | Breadcrumb bar under the header (`AppBreadcrumbComponent`): home link, contextual trail (e.g. Patients → patient name on detail). Optional last-segment label via `BreadcrumbService`. |
| **Internationalisation** | **Transloco** (`@ngneat/transloco`): `public/i18n/en.json` and `fr.json`, HTTP loader, language selector in the shell header. Choice persisted under `localStorage` key `healthy.lang`; `document.documentElement.lang` is updated. |
| **UI** | PrimeNG (Aura theme), PrimeIcons — ready for lists, forms, and dialogs as features are added. |
| **Stats & performance** | **Platform:** Gateway `GET /health` — overall status, **server-side** total probe duration, **per-backend** probe times (ms). **Client:** **round-trip latency** (ms) for the same request. **Business KPIs:** placeholder cards (appointments, invoices) until more list/report APIs are wired. |
| **Patients** | Lazy routes `/patients` and `/patients/:id` — **list** (search, server-side pagination), **create** (dialog), **detail** (view / edit / delete with confirm). Uses `GET/POST/PUT/DELETE /api/v1/Patients` via Gateway. Enforced with **`policyGuard(Policies.RequireReceptionistOrAbove)`** (same roles as backend **RequireReceptionistOrAbove**). |
| **Staff** | Lazy routes `/staff` and `/staff/:id` — **list** (search, type/role filters, pagination), **create** (dialog), **detail** (view / edit / delete, schedule table). Uses `GET/POST/PUT/DELETE /api/v1/Staff` via Gateway. Same **`RequireReceptionistOrAbove`** policy as patients. |

### Stats & performance indicators

| Indicator | Source | Notes |
| --- | --- | --- |
| **Overall status** | Gateway `/health` | `Healthy` / `Degraded` / `Unhealthy` (aggregated from backends). |
| **Server probe total** | Gateway `/health` | `totalDuration` — time spent probing all backends (ms). |
| **Per-cluster probe** | Gateway `/health` | `entries.<clusterId>.duration` — latency to each API’s `/health` (ms). |
| **Gateway health RTT** | Dashboard (browser) | Time from issuing `GET /health` until the response is received — useful for **perceived** Gateway responsiveness. |
| **Business metrics** | Roadmap | Counts, trends, SLAs — wire to Patient, Appointment, Billing list or reporting endpoints when available. OpenTelemetry metrics in backends can feed a future ops dashboard or external tools (Grafana, etc.). |

### Roadmap (by domain)

These map to Healthy microservices behind the Gateway; each will become a **lazy-loaded feature module** under `src/app/features/` with routes in the admin shell.

| Feature area | Backend (via Gateway) | Intended dashboard capabilities |
| --- | --- | --- |
| **Patients** | `/api/v1/Patients` | **Implemented** in dashboard — list, create, view, edit, delete (see [Implemented today](#implemented-today)). |
| **Staff** | `/api/v1/Staff` | **Implemented** — list, create, view, edit, delete; weekly schedule and specialties on forms (see [Implemented today](#implemented-today)). |
| **Appointments** | `/api/v1/appointments` | Schedule, list, and manage appointments. |
| **Medical records** | `/api/v1/medicalrecords` | Patient charts, visits, CRUD; align with `RequireMedicalRecords`. |
| **Billing** | `/api/v1/invoices` | Invoices, statuses (Draft / Issued / Paid / Cancelled); align with `RequireBillingStaff`. |
| **Inventory** | `/api/v1/items` | Items, categories, stock-oriented screens. |
| **Notifications** | `/api/v1/notifications` | In-app notification lists and read/unread for configured targets. |
| **Sign-in & RBAC** | Keycloak (OIDC) | **Implemented** — see [Implemented today](#implemented-today) (guards, policies, access denied). |
| **Platform health** | Gateway `/health` | **Implemented** on the home dashboard (see [Stats & performance indicators](#stats--performance-indicators)). |

## UI stack

- **[PrimeNG](https://primeng.org/)** — component library (import per component, e.g. `primeng/button`, `primeng/card`).
- **[@primeuix/themes](https://www.npmjs.com/package/@primeuix/themes)** — Aura theme preset via `providePrimeNG()` in `src/app/app.config.ts`.
- **[PrimeIcons](https://primeng.org/icons)** — icon font (`pi pi-*`), included in `angular.json` styles.
- **[keycloak-js](https://www.keycloak.org/docs/latest/securing_apps/#_javascript_adapter)** — browser OIDC client (PKCE).
- **[@ngneat/transloco](https://ngneat.github.io/transloco/)** — runtime i18n (`transloco` pipe, `TranslocoService.translate()`).

## Prerequisites

- [Node.js](https://nodejs.org/) LTS (includes npm)
- Running **Healthy.Gateway** (and backing APIs) when exercising API calls

## Quick start

```bash
cd Healthy.Dashboard
npm install
npm start
```

Open `http://localhost:4200/`. Development builds use `src/environments/environment.development.ts`: `gatewayUrl` defaults to `http://localhost:5160`; `keycloak` points at `http://localhost:8080` (realm `healthy`, client `healthy-api` — see `docker/keycloak/realm-healthy.json`). Set `keycloak.enabled: false` there to run without an IdP. UI language: **English** / **Français** (translations in `public/i18n/`).

## Build

```bash
npm run build
```

Production configuration uses `src/environments/environment.ts` (`gatewayUrl` empty so APIs can be same-origin when the app is hosted behind the Gateway).

## Layout

| Path | Purpose |
| --- | --- |
| `src/app/core/auth/` | `AuthService` (Keycloak, `effectiveRoles`, `satisfiesPolicy()`), `authGuard`, `policyGuard`, `Policies` / `Roles` (mirror backend), `AccessDeniedComponent` |
| `src/app/core/http/` | Interceptors: Gateway base URL, Bearer token, correlation ID |
| `src/app/core/i18n/` | `provideAppTransloco()`, `TranslocoHttpLoader`, `TRANSLATION_STORAGE_LANG_KEY` |
| `src/app/core/navigation/` | `AppBreadcrumbComponent`, `BreadcrumbService` |
| `src/app/core/platform/` | Gateway health client (`GatewayHealthService` → `GET /health`) |
| `public/i18n/` | Translation JSON (`en.json`, `fr.json`) — add keys here when adding UI copy |
| `src/app/layout/` | Admin shell (nav, language selector, breadcrumbs, content area) |
| `src/app/features/` | Domain features — **`patients/`** (list, detail, form, API service, models); add other domains alongside. |

See `docs/FRONTEND_ARCHITECTURE.md` at the repo root for API, OIDC, and RBAC alignment.

## Next steps

1. Add more feature routes and **`policyGuard(Policies.…)`** entries matching each API (e.g. **RequireBillingStaff** for billing, **RequireMedicalRecords** for medical records).
2. Add more domains (Staff, Billing, …) using the same pattern as `features/patients/`.
3. Optional hardening: align **`LOCALE_ID`** / `DatePipe` with the active Transloco language; configure **PrimeNG** locale for built-in strings (paginator, etc.); translate or map **API error** messages for toasts.
