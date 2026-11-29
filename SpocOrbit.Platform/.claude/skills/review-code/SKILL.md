---
name: review-code
description: Review only the files created or modified for the current story against this repo's confirmed patterns. Use after implementing a story, before commit/PR.
---

# Review Code (story scope)

Scope: files in the current change only (`git status` / `git diff`). Do not review unrelated code. Flag an existing issue only if the change copies, extends or worsens it.

## Steps
1. List changed files; read the diff.
2. Check against the repo rules (report only violations found):
   - **Tenancy**: org id from `ICurrentUser`; every new SQL on tenant data filters `organization_id`; cross-tenant returns 404.
   - **Layering**: Domain has no outward refs; controllers only `Mediator.Send`; handlers thin via `IServiceContainer`; new services added to the container and registered in `Infrastructure/BuilderExtensions.cs`.
   - **Errors**: Domain exceptions, `ApiResponse<T>` envelope, no swallowed exceptions.
   - **Validation**: validator for new requests; service-side rules for business invariants.
   - **Entitlements**: plan-limited creation uses ensure + record; feature codes via `FeatureCodes`.
   - **SQL/migrations**: parameterized, new `V###` additive/idempotent, applied scripts untouched.
   - **Security**: outbound fetches via `SsrfGuard`; tokens hashed; no secrets/PII in code or logs; `[Authorize]`/policies appropriate.
   - **Workers**: `Enabled` flag, scope per iteration, non-throwing, atomic claim.
   - **Breaking changes**: API route/envelope, DTOs, interfaces, DB, frontend `types/*` kept in sync.
   - **Frontend**: slice/thunk pattern, handled rejections, `npm run lint` and `build` clean.
   - **Tests**: new logic has tests (see `create-tests`).
3. Report findings by severity with file:line and a concrete fix; separate "must fix" from "note". Do not refactor or fix unrelated code.
