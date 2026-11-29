# SpocOrbit Platform

Multi-tenant SaaS for website SEO crawling with plans/entitlements.
- Backend: `SpocOrbit.Platform/` (.NET 10, Clean/Hexagonal, MediatR, Dapper + Microsoft.Data.SqlClient, SQL Server; PostgreSQL scripts in `Scripts/*.sql` are reference only).
- Frontend: `devgrowth-web/` (React 18, Vite, TypeScript, Redux Toolkit, axios, Bootstrap 5/Sass).
- Work is ticketed `DG-<AREA>-NNN` (AUTH, BILL, WEB, CRAWL, SEO, PROB); each ticket has a root `DG-*-NOTES.md`.

## Layering (dependency direction)
Domain <- Application <- Infrastructure <- WebApi (Tests reference WebApi).
- Domain: entities, enums, exceptions, `ICurrentUser`, `IClock`, `ITenantOwned`.
- Application: `Commands/<Name>/`, `Queries/<Name>/` (Request, Handler, RequestValidator), `Services/`, `Ports/In` (services), `Ports/Out` (repos, external), `Models/`, `Seo/`, `Crawling/`.
- Infrastructure: `Repositories/` (Dapper), `Scripts/SqlServer/V###__*.sql` (embedded T-SQL), JWT, OAuth, `SsrfGuard`, Playwright. DI in its `BuilderExtensions.cs`.
- WebApi: `Controllers/v1`, `Middlewares/`, `Workers/`, `Extensions/BuilderExtensions.*`.

## Commands
- Backend: `dotnet build` / `dotnet test` on `SpocOrbit.Platform/SpocOrbit.Platform.sln`.
- Web (in `devgrowth-web`): `npm ci`, `npm run lint`, `npm run build` (`tsc -b && vite build`).

## Golden Rules
1. Tenant id comes only from `ICurrentUser.OrganizationId` (JWT claim), never from request body, route or the advisory `X-Organization-Id` header.
2. Every repository query on tenant data filters `organization_id` (manual, no global filter). Another tenant's resource returns 404 (403 on org routes).
3. Controllers only build a request and `Mediator.Send` it; handlers call services through `IServiceContainer`; services call `Ports/Out` repositories. New services must be added to `IServiceContainer`/`ServiceContainer`.
4. Report failures by throwing Domain exceptions (NotFound, Conflict, Forbidden, Unauthorized, Validation, Entitlement); `ExceptionMiddleware` maps them to the `ApiResponse<T>` envelope. Do not introduce ProblemDetails or Result types.
5. Plan-limited creation calls `EnsureWithinLimitAsync` before the action and `RecordUsageAsync` after (compensating event on delete/archive). Limits live in the DB seed scripts, not in code; use `FeatureCodes`.
6. Schema changes only via a new forward-only, additive, idempotent `V###__name.sql`. Never edit an applied script. Skip the migration if no schema change is needed.
7. Every outbound HTTP fetch goes through `SsrfGuard` (every redirect hop) with size and time caps; fetchers/workers never throw out to the host.
8. Background workers are gated by an `Enabled` option, create a DI scope per iteration, catch and log, and claim work atomically (`UPDLOCK, READPAST` claim / `TryClaimDueAsync`) with idempotency keys.
9. Store tokens only as hashes; keep secrets out of `appsettings*.json` (user-secrets/env `__` syntax).
10. Match local style: ticket ID in comments, JSDoc/XML summary on public members, `<Verb><Noun>Request|Handler|RequestValidator` naming, camelCase JSON, string enums.

## Breaking Change Check
Assess impact before changing any of these:
- API contracts: routes under `/api/v1`, `ApiResponse<T>{Success,Payload,Message,Errors}`, status-code mapping (422/402 bodies carry `upgradeRequired/feature/limit/used`). The frontend copies contracts by hand (`devgrowth-web/src/types/*`, `src/api/*Api.ts`), so update both sides.
- DTOs: MediatR request classes, records in `Application/Models/*`, `*Row` models, enum values (persisted as ints/strings).
- Public interfaces: `Ports/In`, `Ports/Out`, `IServiceContainer`, `ICurrentUser`, `IPageFetcher`, `IRule`.
- Database contracts: applied `V###` scripts, `schema_migrations`, unique indexes (`(organization_id, url_key)` case-insensitive URL hash, `(website_id, idempotency_key)`, `(website_id, fingerprint)`), plan feature codes, cookie names (`dg_access`, `dg_refresh`).
- Events/messages: none exist in this repo (no bus, outbox or domain events). Do not introduce them unless the story requires it.

## Logging Convention
- Serilog (console sink, config-driven) with request logging; `LoggingBehaviour` logs every MediatR request; use `ILogger<T>` with structured message templates (`{Name}` placeholders), not string interpolation.
- Entitlement blocks are logged at Warning; unhandled exceptions are logged by `ExceptionMiddleware`; SEO rule timing is logged.
- Correlation: `CorrelationIdMiddleware` reads/echoes `X-Correlation-Id` (sets `TraceIdentifier`). It is not yet pushed into Serilog `LogContext`; do not assume log lines carry it.
- Never log passwords, tokens (access/refresh/reset/verification), cookies, JWT signing key, OAuth client secrets, connection strings, or full request bodies. Avoid logging emails or other PII.

## Scope
Work only on the current story/defect. Note unrelated problems found on the way (hard-coded DB password in appsettings, missing rate limiting, etc.) but do not fix them unless the story requires it.
