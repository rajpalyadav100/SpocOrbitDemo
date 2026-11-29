# DG-ON-001-BE — On-Page SEO Foundation & Backend Discovery

Status: discovery complete (static review of code and `Scripts/SqlServer/V001–V024`). No runtime code or embedded migration was added. Column facts come from migration scripts and must be re-verified against a live SQL Server (`sys.columns`, `sys.indexes`, `sys.foreign_keys`, `dbo.schema_migrations`) before any schema change.

## 0. Key findings

1. **No On-Page module exists.** `V023__remove_onpage_seo.sql` dropped all `onpage_*` tables, `onpage_*` plan features and the On-Page `crawl_pages` columns ("rebuilt from scratch"). `DG-ON-016-NOTES.md` describes code (V038 ledger, `IOnPageUsageMeter`, `OnPageFeatureCodes`, `/api/v1/onpage/*`) that is not in this codebase; treat it as history. `appsettings.Development.json` still has an unused `Features:OnPageSeo` block.
2. **Architecture is Clean/Hexagonal + MediatR**, not classic MVC. Still a single monolith and single database; follow CLAUDE.md.
3. **`crawl_pages` stores almost nothing per page**: url, status, status_code, title, content_hash, depth, error, fetched_at, plus `a11y_*` (V017). Meta description, headings, links, images, structured-data types, word count and timing are computed and discarded.
4. **No crawl-page read API exists.** `ICrawlPageRepository` has only `AddAsync` and `CountByJobAsync`.
5. **`crawl_pages` has no `organization_id` / `website_id`.** Tenant scoping is only through `crawl_jobs`.

## 1. Module → controller / service / repository / table mapping

All controllers: `[ApiVersion("1.0")]`, `[Authorize]` (no role policy except `OrganizationController`), route prefix `api/v1`, org id from JWT via `ICurrentUser`, responses `ApiResponse<T>`, handlers call `IServiceContainer`.

| Area | Controller + routes | Service → Repository | Tables |
|---|---|---|---|
| Website management | `WebsiteController` `/websites`: GET list, GET `{id}`, POST, PUT/PATCH `{id}`, POST `{id}/archive`, DELETE `{id}` | `WebsiteService` → `WebsiteRepository` | `websites` |
| Verification | `WebsiteController`: POST `{id}/verification/token`, GET `{id}/verification`, POST `{id}/verify`, DELETE `{id}/verification` | `WebsiteVerificationService` → `WebsiteVerificationRepository` | `website_verifications`, `website_verification_attempts` |
| Crawl jobs / schedule | `CrawlController` `/websites/{id}/crawl`: GET `status`, GET `jobs`, POST `jobs` (`expensive`, `Idempotency-Key`), POST `jobs/{jobId}/cancel`, PUT `schedule` | `CrawlService`, `CrawlExecutionService`, `CrawlSchedulerService` → `CrawlRepositories.cs` | `crawl_jobs`, `crawl_schedules` |
| Crawl pages | none | `ICrawlPageRepository` (`AddAsync`, `CountByJobAsync`) | `crawl_pages` |
| SEO findings | `SeoController` `/websites/{id}/seo`: GET `findings` (unpaged), PATCH `findings/{id}/status`, POST `findings/{id}/suggestion` | `SeoService`, `SeoScanner`, `SeoRuleEngine` → `SeoFindingRepository` | `seo_findings` |
| Accessibility | `AccessibilityController`: summary, findings (+detail), pages, global rules, PATCH status | `AccessibilityService`, `AccessibilityScanner` → 3 repositories | `a11y_findings`, `accessibility_rules`, `crawl_pages.a11y_*` |
| Unified problems | `ProblemsController` `/problems` (+ summary, filters, `{source}/{id}`) | `ProblemService` → `ProblemRepository` | `seo_findings`, `a11y_findings` |
| Fix recommendations / Fix Center / review marks | `FixesController`, `FixCenterController` | `FixService`, `FixCenterService` → `FixRepository`, `FixCenterRepository` | `fix_recommendations`, `fix_audit_log` (legacy), `fix_audit_events`, `fix_review_marks` |
| Resolution / verification | `VerificationController` (async runs, `Idempotency-Key`) | `VerificationService`, `ProblemResolutionService`, `VerificationRunnerWorker` → `VerificationRunRepository` | `verification_runs`, `problem_resolutions`, `fix_verifications` (legacy) |
| Comparison | `ComparisonsController` GET list, GET `{id}` | `RegressionEngineService` → `CrawlComparisonRepository` | `crawl_comparisons`, `crawl_comparison_items` |
| Reporting | `ReportsController`, `NotificationPreferencesController` | `ReportingService` → `ReportingRepository` | `weekly_reports`, `report_deliveries`, `notification_preferences` |

Cross-cutting: tenant filter is manual (`WHERE organization_id = @organizationId`); cross-tenant resource → `NotFoundException` (404). `ExceptionMiddleware` maps Domain exceptions (402 Entitlement with `upgradeRequired/feature/limit/used`, 422, 404, 401, 403, 409, 412, 428, 429, 502, 503). Plan limits are in `plan_features` seeds (V002, V004, V017), not code.

## 2. Module dependency map

Website → Verification (`EnsureVerifiedAsync` gates crawl) → Crawl job (scheduler/runner workers, one active job per website) → Crawl pages → SEO scan (rules → `seo_findings`) and A11y scan (axe → `a11y_findings`) → Comparison (`crawl_comparisons`) → Weekly report / delivery. Findings → Fix recommendations (template catalog) → Review marks → Verification runs → Problem resolutions.

## 3. Database mapping (REUSE / EXTEND / BUILD / DEFER)

| Table | Verdict | Notes |
|---|---|---|
| `websites` | REUSE | Unique `(organization_id, url_key)`; V009 `render_mode`; V018 `latest_classified_*` |
| `website_verifications` | REUSE | PK = `website_id` |
| `website_verification_attempts` | REUSE | `organization_id` has no FK |
| `crawl_schedules` | REUSE | Unique `website_id`; V024 adds an index |
| `crawl_jobs` | REUSE | Unique `(website_id, idempotency_key)`, one active job per website |
| `crawl_pages` | **EXTEND** | Add nullable per-page columns (section 6); no tenant column |
| `seo_findings` | REUSE | Unique `(website_id, fingerprint)`; fingerprint = SHA256(`RuleCode|Url`) |
| `accessibility_rules` | REUSE | Global reference data, no `organization_id` |
| `fix_recommendations` | REUSE (templates EXTEND) | New rule codes need a template or `FixService` throws `FIX.NO_TEMPLATE` |
| `fix_verifications` | REUSE | Legacy; superseded by `verification_runs` |
| `fix_audit_events` | REUSE | Append-only trigger; no FKs by design |
| `fix_audit_log` | REUSE | Legacy int-enum log; separate table |
| `fix_review_marks` | REUSE | |
| `problem_resolutions` | REUSE | Backed by `verification_runs` |
| `crawl_comparisons` / `_items` | REUSE | Finding-level only |
| `weekly_reports` / `report_deliveries` | REUSE | Runs after each completed crawl |

Not in the story's list but relevant: `a11y_findings`, `verification_runs`, `plan_features`, `usage_events`, `notification_preferences`. No keyword, link, image, heading, sitemap or performance tables exist.

## 4. On-Page capability classification

| Capability | Verdict | Basis |
|---|---|---|
| Website / org association | REUSE | `websites` + JWT org |
| SEO audit execution, scheduling | REUSE | Crawl job lifecycle, `crawl_schedules` |
| Page-level crawl information | EXTEND | Few columns persisted; no read API |
| SEO issue detection | REUSE | 19 finding codes, 6 categories (`IRule`, reflection-registered) |
| Title / meta description | EXTEND | Rules exist; values not persisted; no duplicate detection |
| Headings | EXTEND | Only H1 count / first H1; regex parsing |
| Content / word count | BUILD | Nothing stored |
| Internal / external links | EXTEND | Internal extraction only, not persisted |
| Images | EXTEND | Alt-missing rule only |
| Sitemap / robots.txt | BUILD | Only a `/sitemap.xml` status probe |
| Structured data | EXTEND | JSON-LD presence / validity only |
| Canonical / indexability | REUSE (+ X-Robots-Tag EXTEND) | Headers not captured in `FetchedPage` |
| Hreflang / Open Graph | DEFER | None exist |
| Keyword mapping / cannibalization | DEFER | No entity or API; keyword work is out of scope |
| Performance metrics | DEFER | `response_time_ms` was dropped by V023; no timing in fetchers |
| Recommendations | REUSE + EXTEND | Template per new rule code |
| Audit history / comparison | REUSE | No per-page diff (BUILD if wanted) |
| Entitlements | EXTEND | `FeatureCodes` has no On-Page constants |

## 5. Endpoint gaps

Existing endpoints satisfy website, verification, crawl, finding, recommendation, resolution, comparison and report needs. Missing: a paged **crawl-page list / detail** endpoint (model on `GET .../accessibility/pages`: `ListA11yPages` → `AccessibilityService.ListScannedPagesAsync` → `AccessibilityPageRepository`, joining `crawl_jobs` for the organization filter). Do not change the existing unpaged `GET .../seo/findings`; add a paged variant if needed. All new routes are additive under `/api/v1`.

## 6. Database change recommendation (DRAFT — not applied, not embedded)

Reason: persist per-page facts that the crawler already computes, without a new table. Impact: additive nullable columns on `crawl_pages`; no change to existing contracts. Hold until open questions 1–4 (section 8) are answered.

Proposed `V025__crawl_pages_onpage_facts.sql` (single batch, no `GO`, idempotent). Each column is guarded and added with the same shape:

    IF COL_LENGTH(N'dbo.crawl_pages', N'<column>') IS NULL
        ALTER TABLE dbo.crawl_pages ADD <column> <type> NULL;

| Column | Type |
|---|---|
| `final_url` | NVARCHAR(2048) |
| `content_type` | NVARCHAR(200) |
| `response_time_ms` | INT |
| `bytes_read` | INT |
| `meta_description` | NVARCHAR(1000) |
| `canonical_url` | NVARCHAR(2048) |
| `meta_robots` | NVARCHAR(200) |
| `h1_count` | INT |
| `word_count` | INT |

Child inventories (links, images, headings, structured-data types, sitemap URLs) become new tables only if a ticket justifies them as 1:N data. Each must carry `organization_id` plus `crawl_job_id` or `website_id`, use `ux_ / ix_ / fk_` names, and stay in `dbo`. Keyword and cannibalization tables are deferred.

## 7. Implementation sequence for follow-on tickets

1. Migration cleanup (V024 compliance, stale `SqlServerMigrationScriptsTests`) and V025.
2. Fetcher enrichment: response time, bytes, headers, true final URL (`FetchedPage`, `SafeHttpPageFetcher`, `PlaywrightPageFetcher`).
3. Persist page facts in `CrawlExecutionService`; add read methods to `ICrawlPageRepository`.
4. Crawl-pages list / detail query (`add-cqrs-query`).
5. DOM parser decision, then new `IRule`s, `FixTemplateCatalog` templates and tests.
6. Site-level checks: sitemap, robots.txt, duplicate title / description (cross-page rules need a stable group key for the fingerprint).
7. Link, image and structured-data inventories.
8. On-Page feature codes via a seed migration, with `EnsureWithinLimitAsync` / `RecordUsageAsync`.
9. Comparison and report extensions.
10. Deferred: keywords, cannibalization, performance, hreflang / Open Graph.

## 8. Risks, questions, assumptions

Open questions (block any schema script):
1. **V024 likely fails under `SqlScriptMigrator`.** The runner sends each file as one batch, but V024 contains `GO`, `PRINT`, `SET NOCOUNT` and a result-set SELECT. Is V024 applied anywhere? If yes, fix forward in a new script; if no, correcting it is a separate decision.
2. **V024 adds a global unique index on `idempotency_key`** while V008 already has `(website_id, idempotency_key)`. It is stricter and can collide across websites. It also duplicates existing indexes under mixed-case names.
3. **`SqlServerMigrationScriptsTests` is stale.** It expects V001–V020 plus V039–V041; the repo has V001–V024. Databases that recorded the old names in `schema_migrations` may re-run scripts under the new names (the scripts are idempotent).
4. **Why was On-Page removed in V023?** Confirm that re-adding the same `crawl_pages` columns is acceptable. Expanding what the crawler persists needs separate approval per the story's out-of-scope rule.

Risks:
- Missing tenant column on `crawl_pages`: every new query must join `crawl_jobs`.
- `SeoHtml` / `HtmlAnalyzer` are regex-based. Heading, link, image and schema analysis needs a DOM parser, which is a new dependency and needs approval.
- Rules see one page only; cross-page rules need a site-level pass like `SeoScanner.ScanSiteAsync`.
- Hand-written test fakes break at compile time when ports or `FetchedPage` change.
- Pre-existing, noted and not fixed: interrupted Running crawl jobs are never resumed; the Playwright path loses redirects and content type; robots.txt is not honored; a DNS-rebinding window in `SsrfGuard`; rule exceptions are swallowed silently and per-rule timing is not logged; `MaxPagesPerWebsite` is not enforced; the hard-coded DB password in appsettings; the legacy / v2 table overlap (`fix_audit_log` vs `fix_audit_events`, `fix_verifications` vs `verification_runs`).

Assumptions: "MVC" means the existing layered monolith; hreflang, Open Graph, keywords and performance are DEFER unless stakeholders decide otherwise; the script-derived schema matches the live database.

## 9. Implemented: On-Page SEO overview (read-only, no migration)
Confirmed contracts (all under `/api/v1`, website-scoped; the story's top-level `/crawl/jobs`, `/seo/findings`, `/comparisons` do not exist):
- Websites `GET /websites` (`WebsiteSummary`); verification `POST /websites/{id}/verification/token`, `GET /websites/{id}/verification`, `POST /websites/{id}/verify`.
- Crawl `GET|POST /websites/{id}/crawl/jobs`, `GET /websites/{id}/crawl/status` (`CrawlJobDto`; unpaged, newest 50; create returns the active job with 200, 403 if unverified).
- Findings `GET /websites/{id}/seo/findings` (category/severity/status only; no `isCurrent`); comparisons `GET /websites/{id}/comparisons?limit=`.

New: `GET /api/v1/websites/{websiteId}/seo/overview?crawlJobId=` → `ApiResponse<SeoOverviewDto>` (`SeoController`, `GetSeoOverview` query, `SeoService.GetOverviewAsync`).
- Tables read: `websites`, `crawl_jobs`, `seo_findings` (no schema change; uses `ix_seo_findings_problems_sort`, `ix_seo_findings_website_rule`, V024 crawl_jobs indexes).
- "Current" finding = `status = 0 AND (is_current = 1 OR change_status IS NULL)` (Problems convention). Counts are website-wide current findings, not a per-crawl snapshot (`seo_findings.crawl_job_id` is overwritten on re-detection).
- `latestCrawl` = requested crawl, else newest Completed, else newest of any status, else null. `summary`/lists are null/empty unless that crawl is Completed (never "zero issues" for a missing crawl). `totalIssues` = errors + warnings + info.
- `pagesAffected` = distinct URLs per rule; `percentageOfPages` = pagesAffected / `crawl_jobs.pages_crawled` (null when 0). Top lists take 5.
- 404 for another tenant's website, or a `crawlJobId` that is not this org's/website's.
- Added `ICrawlJobRepository.GetLatestCompletedByWebsiteAsync`; `SeoService` now also takes `ICrawlJobRepository`.
- Not done (deferred): `isCurrent` on `SeoFindingDto`, findings paging/`crawlJobId` filter.
