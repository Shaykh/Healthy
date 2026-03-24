# Frontend Architecture for Healthy (Hospital Management System)

This document suggests a frontend architecture that aligns with the existing backend: API Gateway, Keycloak, RBAC, and domain-based microservices.

---

## 1. Recommended approach: Single application with domain modules

**Recommendation:** Start with **one frontend application** (SPA or app-router SPA) that talks only to the **API Gateway**. Structure the codebase by **domain/feature** so it mirrors the backend and can later be split into micro-frontends if needed.

| Option | When to use |
| ------ | ----------- |
| **Single SPA (recommended)** | One team or coordinated teams; faster delivery; single deploy and auth flow. |
| **Micro-frontends (Module Federation or similar)** | Multiple teams owning separate domains (e.g. Billing vs Clinical) with independent release cycles. |
| **Separate apps per role** | Only if you have clearly separate products (e.g. public patient portal vs internal staff app) with different branding and deployment. |

For most hospital setups, a **single app with role-based navigation and lazy-loaded domain modules** is the best balance of simplicity and scalability.

---

## 2. Tech stack suggestions

| Layer | Suggestion | Rationale |
| ----- | ---------- | --------- |
| **Framework** | **React 18+** with TypeScript, or **Vue 3** / **Angular 17+** | React: large ecosystem, easy hiring. Vue: gentle curve. Angular: strong structure and built-in auth/forms. |
| **Build** | **Vite** (React/Vue) or **Angular CLI** | Fast HMR, good DX, tree-shaking. |
| **Routing** | Framework router (React Router, Vue Router, Angular Router) | Role-based guards and lazy-loaded domain modules. |
| **API client** | **Fetch** or **Axios** with a thin wrapper; optional **OpenAPI codegen** | Single base URL (Gateway); typed DTOs; attach JWT and correlation ID. |
| **Server state** | **TanStack Query (React Query)** or **SWR** (React); **Angular:** HttpClient + interceptors + optional NgRx/Signals | Caching, refetch, loading/error; aligns with REST and pagination. |
| **Auth** | **Keycloak JS adapter** or **oidc-client-ts** (OpenID Connect) | Backend expects Keycloak JWT; audience `healthy-api`; roles in token. |
| **Forms** | **React Hook Form** + **Zod** (React), or **VeeValidate** (Vue), or **Angular Reactive Forms** | Validation aligned with backend FluentValidation; healthcare forms can be large. |
| **UI components** | **Shared design system** (e.g. Radix UI + Tailwind, or MUI, or PrimeNG) | Consistency and accessibility (WCAG 2.1 AA for healthcare). |
| **Styling** | **Tailwind CSS** or **CSS modules** + design tokens | Theming and consistency; easy to enforce design system. |

---

## 3. High-level architecture diagram

```text
                    ┌─────────────────────────────────────────────────────────┐
                    │                    Browser (SPA)                          │
                    │  ┌─────────────┐  ┌─────────────┐  ┌─────────────────────┐│
                    │  │   Auth     │  │  API layer  │  │  Domain modules     ││
                    │  │ (Keycloak  │  │ (Gateway    │  │  Patients | Staff   ││
                    │  │  OIDC)     │  │  base URL,  │  │  Billing | Appts    ││
                    │  │            │  │  JWT,       │  │  MedicalRecords     ││
                    │  │            │  │  errors)    │  │  Inventory | Notifs ││
                    │  └─────┬──────┘  └──────┬──────┘  └──────────┬──────────┘│
                    └───────┼────────────────┼─────────────────────┼──────────┘
                            │                │                     │
                            ▼                ▼                     │
                    ┌───────────────┐ ┌──────────────────────────────────────┐
                    │   Keycloak    │ │     API Gateway (YARP)                 │
                    │   (IdP)       │ │     https://localhost:7011             │
                    └───────────────┘ │     /api/patients | /api/invoices | …  │
                                      └──────────────────────────────────────┘
```

- **Single origin:** The SPA runs on one origin (e.g. `https://app.healthy.local`). Production CORS on the Gateway should allow only that origin (`AllowedOrigins`).
- **Single entry point:** All API calls go to the Gateway; no direct calls to backend services from the browser.
- **Auth:** Keycloak issues tokens; frontend uses them as Bearer tokens and optionally forwards correlation ID.

---

## 4. Project structure (single repo)

Proposed layout (React/TypeScript example; adapt names for Vue/Angular):

```text
healthy-web/
├── public/
├── src/
│   ├── app/                    # Shell: layout, router, auth guard, global providers
│   │   ├── layout/
│   │   ├── routes/
│   │   └── providers/
│   ├── core/                   # Shared across domains
│   │   ├── api/                # Base client, error handling, ProblemDetails
│   │   ├── auth/               # Keycloak/OIDC, role checks, auth context
│   │   ├── components/         # Buttons, inputs, cards, layout (design system)
│   │   └── hooks/
│   ├── shared/                 # Shared utilities, types, constants
│   │   ├── types/
│   │   └── utils/
│   └── features/               # One folder per domain (mirrors backend)
│       ├── patients/
│       │   ├── api/            # patientsApi, types
│       │   ├── components/
│       │   └── pages/
│       ├── staff/
│       ├── billing/
│       ├── appointments/
│       ├── medical-records/
│       ├── inventory/
│       └── notifications/
├── package.json
├── vite.config.ts
└── env.example                 # VITE_GATEWAY_URL, VITE_KEYCLOAK_URL, etc.
```

- **Lazy loading:** Each `features/*` module can be loaded on route enter to keep the initial bundle small.
- **Domain boundaries:** Each feature owns its API functions, types, and pages; shared types (e.g. `PagedResult<T>`) live in `shared` or `core/api`.

---

## 5. API layer

- **Base URL:** One base URL for the Gateway (e.g. `https://localhost:7011` in dev), from env (e.g. `VITE_GATEWAY_URL`).
- **Auth:** Attach `Authorization: Bearer <access_token>` to every request. Get the token from your auth provider (Keycloak adapter or oidc-client).
- **Correlation ID:** For debugging, send `X-Correlation-ID` (generate or reuse from a previous response). Backend returns it and logs it.
- **Errors:** Backend returns **RFC 7807 ProblemDetails** (`application/problem+json`) for 4xx/5xx. Parse `detail`, `title`, `status`, and optional `extensions["code"]` and show user-friendly messages; log correlation ID for support.
- **Pagination:** List endpoints use `page` and `pageSize` (default 20, max 100). Align types with backend (e.g. `PagedResult<T> { items, totalCount, page, pageSize }`).
- **Versioning:** Backend supports `/api/v1/...` and `/api/...` (v1). Prefer one consistently (e.g. `/api/v1/patients`) in the client.

Example API client sketch (conceptual):

```typescript
// core/api/client.ts
const getHeaders = async (): Promise<HeadersInit> => {
  const token = await auth.getAccessToken();
  const correlationId = getOrCreateCorrelationId();
  return {
    'Content-Type': 'application/json',
    'Authorization': `Bearer ${token}`,
    'X-Correlation-ID': correlationId,
  };
};

export async function api<T>(path: string, init?: RequestInit): Promise<T> {
  const base = import.meta.env.VITE_GATEWAY_URL;
  const res = await fetch(`${base}${path}`, { ...init, headers: { ...await getHeaders(), ...init?.headers } });
  if (!res.ok) {
    const problem = await res.json().catch(() => ({})); // ProblemDetails
    throw new ApiError(res.status, problem.detail ?? problem.title, problem.extensions?.code, problem.correlationId);
  }
  return res.json();
}
```

Use this (or Axios) inside TanStack Query / SWR or in feature-specific API modules.

---

## 6. Authentication and authorization

- **Provider:** Keycloak (realm `healthy`). Use **Keycloak JS adapter** or **oidc-client-ts** with:
  - **Authority:** e.g. `http://localhost:8080/realms/healthy`
  - **Client ID:** your frontend client (e.g. `healthy-web`)
  - **Audience:** Backend expects `healthy-api` in the token; configure Keycloak so the frontend client receives an token acceptable by the API (e.g. token exchange or audience mapping so API validates correctly).
- **Flow:** **Authorization Code** with PKCE (recommended for SPAs). Avoid implicit flow.
- **Token storage:** Prefer memory or short-lived sessionStorage; avoid long-lived localStorage for access tokens. Use refresh tokens if supported.
- **Role-based UI:** Backend roles: `admin`, `user`, `doctor`, `nurse`, `receptionist`, `billing_staff`. Map them to permissions (e.g. `canManagePatients`, `canViewBilling`) and:
  - **Route guards:** Hide or redirect from routes the user cannot access (e.g. `/invoices` only for `billing_staff` or `admin`).
  - **UI:** Show/hide nav items and actions by permission so the UI matches backend policies (RequireBillingStaff, RequireReceptionistOrAbove, RequireMedicalRecords).

---

## 7. State management

- **Server state:** Use **TanStack Query** (or SWR) for all Gateway data. One cache key per resource/query (e.g. `['patients', page, search]`). Invalidate or refetch after mutations (e.g. create/update patient) so lists stay in sync.
- **Auth state:** Context or store holding user and roles (from token or userinfo). Update on login/logout/token refresh.
- **Local UI state:** Component state or small stores (e.g. modal open, selected tab). Avoid putting server data in global client state; keep it in the server-state layer.

---

## 8. Design system and accessibility

- **Consistency:** Reuse a small set of primitives (buttons, inputs, cards, tables, modals) from `core/components`. For data-heavy screens (e.g. patient list, invoices), use tables with sort, filter, and pagination.
- **Accessibility:** Target **WCAG 2.1 AA** (important for healthcare): keyboard navigation, focus management, labels, and error messages linked to inputs. Use semantic HTML and ARIA where needed.
- **Theming:** Use design tokens (colors, spacing, typography) so you can support light/dark or future brand variants.

---

## 9. Testing strategy

- **Unit:** Pure logic and hooks (e.g. form validation, role checks) with Vitest/Jest.
- **Component:** Key screens and forms with React Testing Library (or Vue Test Utils / Angular Testing Library); mock the API layer.
- **E2E:** Critical flows (login → list patients → open patient; or create invoice) with Playwright or Cypress against a running Gateway + backend (and optionally Keycloak). Reuse the same test config as backend E2E where it helps (e.g. same base URL).

---

## 10. Environment and deployment

- **Env:** `VITE_GATEWAY_URL`, `VITE_KEYCLOAK_URL`, `VITE_KEYCLOAK_CLIENT_ID`, etc. No secrets in repo; inject at build or runtime.
- **Build:** Single production bundle (or chunked by route). Serve as static files from CDN or same host as Gateway (e.g. Gateway serves `/` from the SPA).
- **CORS:** In production, set Gateway (and backends if ever called directly) `Cors:AllowAnyOrigin: false` and `AllowedOrigins: ["https://your-app-domain"]`.

---

## 11. Summary

| Decision | Recommendation |
| -------- | -------------- |
| **App shape** | Single SPA, domain-based feature modules, optional micro-frontends later. |
| **Backend entry** | Only the API Gateway; one base URL, no direct service URLs. |
| **Auth** | Keycloak OIDC (Code + PKCE); JWT with roles; RBAC for routes and UI. |
| **API** | Typed client, ProblemDetails handling, correlation ID, pagination aligned with backend. |
| **Server state** | TanStack Query (or equivalent); no duplicate server state in global store. |
| **Design** | Shared design system and WCAG 2.1 AA for accessibility. |

This frontend architecture fits the existing Healthy backend (Gateway, Keycloak, RBAC, REST, ProblemDetails) and can be implemented incrementally (e.g. start with one domain such as Patients or Billing, then add others).
