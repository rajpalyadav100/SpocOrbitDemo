# DG-ON-012 — Page Performance and Core Web Vitals (Flow 1, backend)

## Decisions (REUSE / EXTEND / BUILD)
- **REUSE:** `websites`, `crawl_jobs`, `crawl_pages` (+ `SEO_PageFacts` to pick HTML pages), `IWebsiteVerificationService`, `IEntitlementService` / `usage_*` metering, `IRecommendationAiClient` + `onpage_ai_credits`, `RecommendationPromptBuilder.Clean`, the run-queue + worker pattern of DG-ON-009 (`StructuredData*`).
- **REUSE (found after the first cut):** `seo_page_performance_metrics` was created by `V043__SEO_PagePerformanceMetrics.sql` (columns `device_type`, `source`, `source_version`, `metric_rating` with the value `Needs Improvement`, nullable `metric_value`). `V045__page_performance.sql` only extends it: `audit_id`, `test_conditions`, `SCORE` allowed in the metric-code CHECK, filtered unique/read indexes. The repository maps `NeedsImprovement` <-> `Needs Improvement` and `Unavailable` <-> null rating; `raw_data_json` is intentionally not written.
- **BUILD:** performance provider port + PageSpeed Insights adapter, `seo_performance_audits`, `seo_performance_audit_targets`, `seo_page_performance_metrics` (extended, V045), rule catalog, `PerformanceService`, 12 use cases, `PerformanceController`, `PerformanceAuditWorker`.
- **Deviations from the plan (schema forced):** performance **issues** and **recommendations** have their own tables (`seo_performance_issues`, `seo_performance_recommendations`). `seo_page_recommendations.recommendation_type` is restricted by a CHECK constraint to SEO-copy types, and `seo_findings` has no metric / evidence / Detected-vs-Opportunity columns. No separate Null provider class: the HTTP provider returns `Disabled` ("not configured") without an API key.
- **Routes:** follow the repo convention `api/v1/websites/{websiteId}/performance/...` instead of the story's `/on-page-seo/performance/...` (DG-ON-011 made the same call). `auditId` is the performance audit id; `pageId` is the crawl page id.

## Contract
| Method | Route (under `websites/{websiteId}/performance`) | Notes |
|---|---|---|
| POST | `audits` | 202. Body optional: `crawlJobId`, `pageIds`, `devices` (Mobile/Desktop). One active audit per website (returns it with `alreadyQueued`). 409 provider not configured / nothing to measure, 402 plan limit |
| GET | `audits/{auditId}` | status + per page/device provider status |
| GET | `overview?auditId` | scores, Lab/Field vitals per device (averages and rating counts), trend, counts |
| GET | `core-web-vitals` | Added for the Core Web Vitals screen. Filters `auditId, pageId, device, measurementType, from, to`. Returns `{ cards, trends }` keyed by `LCP`/`INP`/`CLS`. A card is the average of the latest value per page for ONE measurement (Mobile before Desktop, Lab before Field; its device, type and source are in the card), rated with the LCP/INP/CLS thresholds; with no data it is `value: null` + `unavailableReason`. `trends` has one series per device + Lab/Field + provider with one point per audit (average). With `auditId` the cards are scoped to that audit and `from`/`to` apply to the trend only. Nullable fields are always written as `null` (the UI tests `=== null`). No migration: reads `seo_page_performance_metrics`. |
| GET | `pages` | filters `auditId, search, device, source, measurementType, rating, metric, dateFrom, dateTo`, `sortBy` (score, measuredAt), `sortDirection`, `pageNumber`, `pageSize` |
| GET | `pages/{pageId}`, `/metrics`, `/issues` | detail with explicit unavailable metrics, metric history, issues (Detected vs Opportunity) |
| POST | `pages/{pageId}/analyze` | 202, audit of one page |
| GET/POST | `recommendations`, `recommendations/{id}`, `recommendations/generate`, `recommendations/{id}/explain` | explain = AI suggestion, metered, stored (never charged twice) |

## Rules enforced
- Lab and Field are separate rows (`measurement_type`); the provider's score is stored unchanged (`SCORE`, Lab); a metric the provider did not return has **no row** (API shows `available:false`, `value:null`); origin-level CrUX fallback is ignored.
- Ratings: LCP 2.5 s / 4 s, INP 200 ms / 500 ms, CLS 0.1 / 0.25 (boundary = better class); other metrics use the provider category only.
- Issues come only from catalogued provider diagnostics (`PerformanceRuleCatalog` v1.0.0) or a non-Good LCP/INP/CLS; unique per audit, page, device, rule. Recommendations unique per audit, page, rule (fingerprint). `estimatedSavingsMs/Bytes` are provider estimates, never a promised score gain.
- Entitlement: `onpage_performance_pages` (monthly, one per page and device) checked before queueing, recorded per successful measurement. AI: `onpage_ai_credits`.
- Provider: `X-Goog-Api-Key` header, page host checked with `SsrfGuard`, response size cap, retries (`ProviderRetries`, rate-limit backoff), never throws to the host; a failed target is marked `Failed` and the audit completes `CompletedWithErrors`.

## Configuration (no appsettings change was made)
Section `Analysis:Performance` (`PerformanceOptions`, all defaulted). Secret: `Analysis__Performance__ApiKey` (env) or user-secrets. Worker toggle: `Analysis:Performance:Enabled`.

## Assumptions / open items
- Plan seed (V045) is a product assumption: Free 20, then 500 / 2500 / 10000 measurements per month; missing plan row = unlimited (DG-ON-016 caveat).
- Raw provider responses are **not** stored (retention not confirmed); only compact diagnostics per target.
- Tablet/Unknown devices are readable but cannot be audited (the provider measures Mobile/Desktop only).
- Frontend (`SpocOrbit-web`: `types/performance.ts`, `api/performanceApi.ts`, screens, nav) and the DG-ON-011 `performanceMetrics` evidence backfill are not part of this change.
- `SqlServerMigrationScriptsTests` already asserts 23 scripts while 44 exist on disk: stale before this change, not touched.
- Not run in this session (as instructed): build and tests.

---

# DG-ON-012 Flow 2 (BE-ON-012-F2): page-wise fix plans, tracking, re-audit and comparison

## What was added
- **Schema** `V046__performance_fix_plans.sql` (additive, idempotent): `seo_performance_fix_plans`, `seo_performance_fix_plan_items`, `seo_performance_fix_history` (append-only, `dedupe_key`), `seo_performance_comparisons` (insert-only). Reused untouched: websites, crawl_pages, seo_performance_audits/recommendations, seo_page_performance_metrics. The Fix Center tables are not extended (their action CHECK list and append-only trigger are shaped around problem findings); `audit_event_id` on the history is a nullable, currently unused reference.
- **Services** `PerformanceFixPlanService` (plans, checklist, history, progress, guide) and `PerformanceComparisonService` (re-audit, comparison, improvement timeline); both on `IServiceContainer`. Pure rules in `PerformanceComparator`. Repository `PerformanceFixPlanRepository` (every query filters `organization_id`; multi-row writes are one transaction).
- **API** `PerformanceFixPlansController`, routes under `api/v1/websites/{websiteId}/performance` (the story's `/on-page-seo/performance` follows the repo convention, as in Flow 1): `POST pages/{pageId}/fix-plans`, `GET fix-plans`, `GET|PUT fix-plans/{planId}`, `POST fix-plans/{planId}/items`, `PUT fix-plans/{planId}/items/{itemId}`, `PATCH .../items/{itemId}/status`, `GET fix-plans/{planId}/progress|history`, `GET .../items/{itemId}/guide`, `POST pages/{pageId}/reaudit` (202), `GET|POST pages/{pageId}/comparisons`, `GET pages/{pageId}/improvement-history`. Writes need `OrgMember`; re-audit uses the `expensive` rate limit.

## Rules enforced
- A plan belongs to one page and one baseline audit (default: the page's latest finished audit). A recommendation from another page or tenant is a 404. One checklist item per recommendation and plan (409 on repeat).
- Progress is calculated from the items on every read (Completed / total; Deferred counts in the total). Nothing client-submitted. Completing a plan needs every item Completed or Deferred; archived/completed plans are read-only until reopened (Active).
- Item status changes are conditional on the status the caller read (a concurrent change gives 409) and are recorded in the history with previous/new status, actor, notes and recommendation. Repeating the same status is a no-op.
- Re-audit calls `IPerformanceService.AnalyzePageAsync` (same page, the baseline's devices, same provider; plan limit, provider quota and the one-active-audit rule apply). Another audit running for a different page gives 409. `requested_by` records the initiator; the baseline and its metrics are never written.
- Comparison pairs metric rows of the same device, Lab/Field type and provider only; lower is better except the score; a missing side, a different provider or a zero baseline never produces a difference or percentage (`Unavailable` + reason / null percentage). Stored once per audit pair; a repeated request returns the stored rows. Neither audit measuring the page returns an explicit reason and stores nothing.
- The guide reads the catalog and any **stored** AI explanation; it never calls the AI provider or charges credits (use the Flow 1 explain endpoint). No endpoint changes or deploys website code.

## Deviations from the approved plan
- Concurrency: the status change uses a conditional update on the expected status instead of `ROWVERSION` + `If-Match` (no ETag is returned or read).
- Statuses are string-constant classes in `FixPlanModels.cs` (the Flow 1 pattern) instead of Domain enums.
- Admin-only archive was not added (any `OrgMember` can set Archived); a different provider makes a pair unavailable rather than "preferred".

## Frontend contract gap (not changed here)
`SpocOrbit-web` already has Flow 2 code (`api/performanceFixApi.ts`, `types/performanceFix.ts`, `features/onpage/performance/fixplan/*`) written against an ASSUMED contract (`DG-ON-012-F2-NOTES.md`). It differs from this backend, so both sides must be aligned before the screens work: create plan is `POST fix-plans` with `pageId` (backend: `POST pages/{pageId}/fix-plans`); re-audit path `re-audit` (backend `reaudit`); plan field `name` (backend `title`) and a `Draft` status; flat progress fields (backend nested `counts`); `If-Match`/`eTag` and `Idempotency-Key` (backend ignores them); list/history/comparison/timeline responses with filters, lookups, `canEdit` flags, trend series and paging (backend returns plain lists/pages).

## Not done
- Build and tests were not run (as instructed). Staging validation and a timeline test are outstanding.
- `SqlServerMigrationScriptsTests` is stale (asserts 23 scripts); not touched.

---

# DG-ON-012 follow-up: INP always "Unavailable"

## Cause
- Lighthouse lab runs (what PageSpeed Insights executes) never interact with the page, so they never return INP. The `interaction-to-next-paint` lab mapping could never match.
- Page-level CrUX field INP exists only for pages with enough Chrome traffic, and origin-level fallback data was ignored, so most pages had no INP at all.

## Change (supersedes "origin-level CrUX fallback is ignored" above)
- **Origin fallback:** when the page has no CrUX data (`origin_fallback` or no metrics), `originLoadingExperience` is used, flagged `FieldIsOrigin`, and stored with source `PageSpeed Insights (origin)`. All field metrics come from one level (never mixed per metric). Because the source differs, origin rows are never averaged, trended or compared with page-level rows, and they never raise page issues.
- **TBT:** `total-blocking-time` is stored as metric `TBT` (Lab only, the lab proxy for INP), rated with the Lighthouse bands 200 ms / 600 ms. It is not a Core Web Vital and never raises a metric issue. Migration `V102__performance_tbt_metric.sql` widens the metric-code CHECK.
- **Frontend:** `TBT` added to the metric names, page metrics table and comparison order; the page overview has a "TBT (lab proxy for INP)" card; origin rows show a "site-wide real-user data" note; unavailable INP has a specific reason.
- Existing audits keep their old rows; re-run an audit to get origin INP and TBT.
