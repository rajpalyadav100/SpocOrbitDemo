# DG-ON-016 / BE-ON-016 — Billing, Permissions, Notifications & Observability (backend notes)

## Decisions
- **D45** Plan features with numeric limits exist (`plan_features.numeric_limit`); On-Page limits are read from them. New canonical `ONPAGE_*` codes are an alias layer (`OnPageFeatureCodes`) over the persisted snake_case keys; no applied seed or plan row is renamed.
- **D46 = Add.** Billing has no reservations, idempotency keys or website dimension, so `onpage_usage_reservations` (V038) is the metering ledger. A commit also appends the immutable `usage_events` row (note `onpage:{idempotencyKey}`). No outbox (CLAUDE.md): reserve/commit/release are single SQL statements, a sweeper (`IOnPageUsageMeter.ExpireDueAsync`) closes expired reservations.
- **D47 = No custom roles.** Permissions are derived from roles (`OnPagePermissionCatalogue`) and mirror what the controller policies enforce today. `ONPAGE.CMS.PUBLISH` and `ONPAGE.RECOMMENDATIONS.APPROVE` are distinct codes; neither implies the other.
- **D48** No exporter/IaC exists; metrics are added to the existing `SpocOrbit.OnPage` meter.

## Delivered in this slice
- Canonical codes + legacy mapping, V038 ledger, `IOnPageUsageMeter` (reserve/commit/release/expire, idempotent, applock-serialized), standard limit error extension (flat `Errors` keys: `featureCode`, `limitCode`, `limit`, `used`, `period`, `resetsAt`, `upgradeAvailable`) for 429 `ONPAGE.LIMIT_REACHED` and 403 `ONPAGE.NOT_ENTITLED`.
- APIs: `GET /api/v1/onpage/usage`, `GET /api/v1/websites/{id}/onpage/entitlements`, `GET /api/v1/websites/{id}/onpage/permissions/me`.
- Metrics: `onpage_usage_reserved_total`, `_committed_total`, `_released_total`, `_denied_total`.

## Not yet done (follow-up)
- Wiring the meter into the existing metering points (website enable, audits, pages, performance, AI, reports, CMS, keyword mappings) and removing interim checks; until then API 1 `used` for those limits reads the ledger only.
- Reservation sweeper / reconciliation / threshold-watcher workers, usage notifications, `IOnPageJobGuard`, API 4, endpoint-coverage and matrix tests, dashboards/alerts/runbooks, frontend contract sync (`onpageUsage.ts`).
- Plan seeds for the new limit keys (`onpage_pages_per_month`, `onpage_ai_operations_per_month`, `onpage_reports_per_month`, `onpage_cms_changes_per_month`): values need product approval. Missing row = unlimited.

## Open points
- Story default grants (AUDIT.RUN and EXPORT for Member) differ from the current policies (OrgAdmin); the catalogue follows the policies.
- Concurrent / per-operation limits (`maxWebsites`, `maxPagesPerAudit`) stay with their existing checks; the meter handles monthly limits only.

## Correction (DG-GAP-14, 2026-11-26)
The meter described above was never built: V038 is `V038__structured_data.sql`, and there is no reservation ledger, sweeper, `ONPAGE.*` limit codes or 429 response. DG-GAP-14 delivers `IOnPageUsageMeter` as a thin facade over `IEntitlementService` (402 `EntitlementException` unchanged), `OnPageFeatureCodes`, `GET /api/v1/onpage/usage`, and the V090 seed. See `DG-GAP-14-NOTES.md`.

## Follow-up (GAP-03, 2026-11-26)
`onpage_usage_reservations` does not exist and is not planned; usage is metered with `EnsureWithinLimitAsync` / `RecordUsageAsync` (negative delta to compensate). AI usage uses `onpage_ai_credits` (there is no `onpage_ai_operations_per_month` code). Plan page-limit reads are now fail-closed. See `DG-GAP-03-NOTES.md`.
