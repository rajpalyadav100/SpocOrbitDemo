# DG-OFF-003 — BE notes

Backlink extraction, verification, monitoring and append-only history. Routes: `/api/v1/websites/{websiteId}/off-page/backlinks/...` (OrgMember reads, OrgAdmin writes).

## Added
- `V059__backlink_runs_monitoring.sql` (V058 untouched): `off_page_backlink_runs` (extraction/monitoring runs, lease, idempotency, counters), lease/attempt/run columns on checks (+ one open check per backlink, claim index), `off_page_backlink_monitoring` (per website), `off_page_backlink_snapshots` (daily counts for the trend).
- Domain `BacklinkValues`, `BacklinkOptions` (`OffPage:Backlinks`), pure `BacklinkLinkExtractor` and `BacklinkStatusPolicy`, services `BacklinkService` / `BacklinkExecutionService`, Dapper repositories, 3 commands + 8 queries, `OffPageBacklinksController`, `BacklinkRunnerWorker` (`OffPage:Backlinks:Runner:Enabled`).
- Response DTOs follow the existing frontend contract (`SpocOrbit-web/src/types/backlinks.ts`).

## Rules
- Active only after a fetch observes the link. Timeout/429/5xx/oversize/non-HTML = no status change. 404/410 or link missing = absent; `lost` needs `LostConfirmations` (2) consecutive absent checks and a previously observed link. Robots/network blocks = `blocked`, never `lost`.
- State update + history append are one transaction; history is never updated or deleted.

## Assumptions / not done
- Extraction always re-fetches source pages (discovery drops own-domain links); `reuseStoredContent` is accepted and ignored.
- Skipped-page reasons are not persisted (`skippedPages` is empty; `pagesSkipped` counts fetch failures).
- `plan.name/status` are null (no source wired); `limitNote` is null.
- Not metered: gated by `offpage_seo` like DG-OFF-001/002 (no `RecordUsageAsync`).
- Exclude/include, cancel/retry, bulk verify and export are out of scope.
- `OffPageService` overview capability flags (`backlinks`, `backlink_discovery`) left as `not_available` to avoid changing that payload.
- Nothing was built or run (per instruction): compile and run `dotnet test` before merging. V058's nested transaction style and the stale migration test are pre-existing.
