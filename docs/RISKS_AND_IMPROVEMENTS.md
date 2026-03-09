# Risks and improvement opportunities

This document summarizes risks and improvement opportunities identified across the Healthy solution. Use it for prioritization and backlog planning.

---

## Security

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Secrets in appsettings** | All API `appsettings.json` files contain `Password=postgres` (and similar) in connection strings. They are dev defaults but are committed. | Keep as-is for local dev; ensure production never uses these files for secrets (env vars or secret manager). Consider adding a one-line comment in each: "Override in production via env/config." |
| **.env.example** | Contains real-looking defaults (postgres, guest, admin). | Document clearly that these are dev-only; production must override. Already in .gitignore for .env. |
| **ProblemDetails without CorrelationId** | Global exception middleware returns RFC 7807 ProblemDetails but does not include `X-Correlation-ID` or a `correlationId` extension. | Add `problemDetails.Extensions["correlationId"] = correlationIdAccessor.GetCorrelationId()` (and/or set response header) so clients can correlate 500 errors with logs. |
| **Auth default** | Empty `Authentication:Authority` disables JWT validation. | Already documented; ensure production checklist is followed (authority and audience set). |

---

## Resilience and operations

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Gateway → backend timeout** | YARP reverse proxy and HttpClient for backends do not show an explicit timeout in the scanned code. | Configure `HttpClient.Timeout` or YARP cluster `HttpRequest` timeout so slow backends do not hold gateway connections indefinitely. |
| **Health check sensitivity** | `/health` returns 503 if any backend is unhealthy; one failing service takes down the gateway health. | Acceptable for "aggregate" health; consider a separate liveness probe (e.g. no backend calls) so orchestrators do not kill the gateway when one backend is down. Document in README. |
| **Outbox batch size** | Outbox processor batch size is configurable but not capped in code; very large batch could cause memory or lock issues. | Consider a max cap (e.g. 100) in `OutboxProcessorOptions` or document recommended upper bound. |
| **Circuit breaker per cluster** | Gateway uses one circuit breaker per cluster; no global "all backends down" handling. | Document; consider a simple "degraded" mode or admin endpoint to inspect circuit state for ops. |

---

## Consistency and API design

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Error response shape** | Controllers use `MapErrorToStatusCode` and return `{ Code, Message }`; global middleware returns ProblemDetails for unhandled exceptions. | Consider standardizing: e.g. always return ProblemDetails (with `Code`/`Message` in extensions) for 4xx/5xx so clients have one shape. Optional. |
| **Duplicate MapErrorToStatusCode** | Same switch on `Error.Code` is implemented in each API controller (Appointment, Staff, Patient, Billing, Inventory, MedicalRecords, Notification). | Extract to shared helper (e.g. in Healthy.Shared.Web or a small extension) and reuse to avoid drift when new error codes are added. |
| **Pagination** | `PaginationDefaults.MaxPageSize = 100` is enforced in validators; default 20. | Already consistent. Optional: document in API docs that list endpoints accept `page` and `pageSize` (1–100). |

---

## Validation and input

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Validation coverage** | FluentValidation is used; validators exist for commands and queries in scanned services. | Spot-check: ensure every public command/query that takes user input has a validator registered (AddValidatorsFromAssembly is used). |
| **Search/filter injection** | List endpoints take `Search`, `Category`, etc. and pass to EF. | Queries use parameterized LINQ (no raw SQL found); low risk. Continue to avoid `FromSqlRaw` with user input. |

---

## Observability

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Tracing** | OpenTelemetry is in place for HTTP and messaging; outbox restores trace context. | Consider adding standard resource attributes (e.g. `deployment.environment`) from config for filtering in the backend. |
| **Logging** | Structured logging with correlation ID and standard property names. | Ensure production log level (e.g. Warning for Microsoft, Information for app) and that logs go to a central sink (see production checklist). |
| **Metrics** | No OpenTelemetry metrics (Meter) were found. | Optional: add basic metrics (request count, duration, queue depth) for production dashboards. |

---

## Testing

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Integration tests** | Solution has unit tests per service; no end-to-end or cross-service integration tests in the scan. | Consider a minimal E2E suite (e.g. Gateway → one API, or publish event → consumer) to catch config and contract issues. |
| **Test config** | Some tests use in-memory config with connection strings (e.g. `Password=postgres`) for health check tests. | Acceptable for unit tests; ensure no test writes real credentials to disk. |

---

## Documentation and deployment

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Production checklist** | README now includes production/deployment (secrets, CORS, auth, discovery). | Keep checklist updated when new config (e.g. new feature flags) is added. |
| **Runbooks** | No runbooks for common ops tasks (e.g. "restart outbox processor," "inspect DLQ"). | Optional: add a short `docs/RUNBOOKS.md` with links to RabbitMQ management UI, how to re-publish from DLQ, how to run migrations. |
| **Service discovery** | Documented as "configure explicitly"; no discovery client. | Fine for current scale; if moving to K8s or many instances, consider documenting how to use internal DNS or a discovery mechanism. |

---

## Code quality and maintainability

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Shared error mapping** | Repeated `MapErrorToStatusCode` logic across seven API projects. | Extract to shared helper to reduce duplication and keep status codes consistent. |
| **Nullable reference types** | Solution uses nullable context; no widespread violations observed. | Keep enabling NRT and fix new warnings. |
| **Dependencies** | OpenTelemetry and other packages are pinned. | Run `dotnet list package --outdated` and security audits periodically; update for vulnerabilities (e.g. GHSA). |

---

## Architecture and events

| Item | Risk / gap | Recommendation |
| --- | --- | --- |
| **Unconsumed events** | Many integration events have no consumer; documented in README (consumed vs unconsumed). | When adding consumers, update the README table and consider idempotency store (e.g. EF-based) for multi-instance consumers. |
| **Outbox migrations** | TraceParent/TraceState columns added; migrations exist for Appointment; other services (Billing, Patient, Staff, Inventory, MedicalRecords) need the same migration if not already applied. | Run or verify `AddOutboxTraceContext` (or equivalent) in each bounded context that uses the outbox. |

---

## Summary

- **High priority:** None critical; production checklist and secrets handling are documented.
- **Medium priority:** Add correlation ID to ProblemDetails; consider shared error mapping; document or configure Gateway/backend timeouts; optional E2E tests and runbooks.
- **Low priority:** Standardize error response shape; add metrics; add deployment.environment to tracing; cap outbox batch size.
