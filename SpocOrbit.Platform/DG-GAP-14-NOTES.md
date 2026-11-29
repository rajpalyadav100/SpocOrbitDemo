# DG-GAP-14 — On-Page usage metering connected to plan limits (BE + FE)

## Decisions
- **Thin facade, no ledger.** The DG-ON-016 meter (V038 reservation ledger, reserve/commit/release, sweeper, 429 `ONPAGE.LIMIT_REACHED`) was never built; V038 is `structured_data`. `IOnPageUsageMeter` wraps the existing `IEntitlementService` (`usage_counters` + `usage_events`). Limit errors keep the existing 402 `EntitlementException` envelope.
- **D2: missing plan row = blocked** for On-Page metered codes (`OnPageFeatureCodes`): pages/month, performance, AI credits, reports, exports, CMS changes, keyword mappings. Starting a crawl also requires an enabled `max_pages_per_website` row. Other modules keep "missing row = not metered".
- The rule is enforced inside `EntitlementService.EnsureWithinLimitAsync`, so every existing On-Page caller (performance, AI, reports, exports, CMS) gets it without being rewired or changing constructors.

## Delivered
- Codes: `onpage_pages_per_month` (monthly), `onpage_keyword_mappings` (live count of active mappings per organization; archiving frees a slot).
- `onpage_cms_changes_per_month` now resets monthly as its name and docs say (it was previously counted as a never-resetting total).
- Crawls: `CrawlService.CreateJobAsync` requires 1 page left this month and caps the job's page budget at the pages remaining. `CrawlExecutionService` records the crawled pages once, only by the runner that wins the Running → Completed/Failed transition (best-effort, logged). Blocked scheduled crawls are skipped with a reason that names the limit.
- Keyword mappings: `KeywordMappingService.CreateAsync` checks the limit before insert.
- API: `GET /api/v1/onpage/usage` → `ApiResponse<OnPageUsageSnapshot>` (`featureCode, limit, used, remaining, enabled, limitReached, overLimit, period ('month'|'stock'), resetsAt`).
- Seed: `V090__onpage_usage_limits.sql` (NOT MATCHED only) gives every plan a row for every On-Page code and `max_pages_per_website`.
- FE: Billing page "On-Page usage" section with reset dates (`onpageUsageApi.ts`, `billingSlice.fetchOnPageUsage`).

## Open items
- GAP-03 (2026-11-26): read models and the crawl runner now fail closed on a missing `max_pages_per_website` row; SEO copy suggestions are metered. Limit values below are still awaiting product approval. See `DG-GAP-03-NOTES.md`.
- ~~Limit values are placeholders (TBD).~~ Closed by GAP-32: the values are approved and enforced by `V098__gap32_onpage_limit_values.sql` (see `DG-GAP-32-NOTES.md`).
- Plans with a code other than 0–3 get no rows from V090 or V098 and would be blocked. GAP-32 notes hold the coverage query.
- Check and record are separate steps, so concurrent requests can slightly exceed a limit (same as existing metering).
- Keyword mappings are counted per organization (not per website, not monthly): product should confirm.
- Crawled pages already used this month before the release are not backfilled (the counter starts at 0).
