# Phase 1 On-Page SEO: gap tasks

Gap analysis date: 2026-11-26. Sources: the code in `SpocOrbit-web` and `../SpocOrbit.Platform`, the `DG-ON-*` notes, and a local `npm run typecheck` and `npm test` run on that date.

Phase 1 scope: crawling and page discovery, technical SEO and indexability, metadata and headings, content quality, internal links and images, SEO issues and fix recommendations, crawl scheduling and reporting.

Every area has a backend API, a frontend API and types, and pages. Nothing is missing outright. The tasks below close partial features and quality gaps.

**Repo:** FE = `SpocOrbit-web`, BE = `../SpocOrbit.Platform`.
**Size:** S = up to 1 day, M = 2–3 days, L = about a week.

## Summary

| ID | Task | Phase 1 area | Repo | Size | Priority | Can start now? |
|---|---|---|---|---|---|---|
| GAP-01 | Fix frontend type errors | Quality | FE | S | P0 | Yes |
| GAP-02 | Fix failing On-Page frontend tests | Quality | FE | M | P0 | Yes |
| GAP-03 | Require org membership on crawl write endpoints | Crawling | BE | S | P0 | Yes |
| GAP-04 | Fix Center guidance for Content, Links, Images and Sitemap rules | Issues and fixes | BE | M | P0 | Yes |
| GAP-05 | CSV export for Technical SEO | Technical SEO | BE + FE | M | P1 | Yes |
| GAP-06 | CSV export for Sitemaps | Technical SEO | BE + FE | M | P1 | Yes |
| GAP-07 | CSV export for Structured Data | Technical SEO | BE + FE | M | P2 | Yes |
| GAP-08 | Show the results of the automatic post-crawl analyses | Scheduling and reporting | BE + FE | M | P1 | Yes |
| GAP-09 | Pass the selected website to Fix Center, Reports and History | Issues and reporting | FE | S | P1 | Yes |
| GAP-10 | "Mark as Fixed" and per-run Ignore for Links and Images | Links and images | BE + FE | M | P2 | Needs decision D3 |
| GAP-11 | Move the Links and Images change figures to the backend | Links and images | BE + FE | S | P2 | Yes |
| GAP-12 | Fix the stale backend migration test and duplicate script numbers | Quality | BE | S | P1 | Yes |
| GAP-13 | Fix the pre-existing failing backend tests | Quality | BE | M | P1 | Yes |
| GAP-14 | Connect On-Page usage metering to plan limits | Billing | BE + FE | L | P1 | Needs decision D2 |
| GAP-15 | Crawl runner safety: shared rate limit and duplicate runners | Crawling | BE | M | P2 | Yes |
| GAP-16 | Top issues in the crawl report email | Reporting | BE | S | P2 | Yes |
| GAP-17 | Staging validation of the Phase 1 flow | Quality | BE + FE | M | P0 (last) | After GAP-01 to GAP-04 |

Suggested order: GAP-01 → 02 → 03 → 04 → 12 → 13 → 05 → 06 → 08 → 09 → 17. Run the P2 tasks after the release if time is short.

---

## GAP-01: Fix frontend type errors

**Problem:** `npm run typecheck` reports 15 errors. CI runs only lint and build, so it doesn't catch them.

- `src/types/index.ts:29`: `ExtractionStatus` is exported by both `./pageFacts` and another type file, which makes the re-export ambiguous.
- In 11 On-Page test files, the minimal `configureStore` reducer map no longer matches the declared state type (TS2353). Files: `TechnicalSeoPage`, `SitemapsPage`, `SitemapDetailPage`, `SitemapIssueDetailPage`, `StructuredDataPage`, `StructuredDataIssueDetailPage`, `PerformancePage`, `RecommendationsPage`, and `performance/fixplan/{FixPlanDetailPage, ImplementationGuidePage, PerformanceComparisonPage}`.
- `src/features/seo/SeoIssuesPage.test.tsx:59` and `:63`: a value that may be undefined, and a `Problem` fixture used where a `SeoFinding` is expected (it is missing `evidence`).

**Do:** Rename or explicitly re-export `ExtractionStatus`. Type the test stores the same way as `ProblemDashboardPage.test.tsx`. Fix the SEO Issues test fixture.

**Done when:** `npm run typecheck` exits with no errors.

## GAP-02: Fix failing On-Page frontend tests

**Problem:** `npm test` fails 25 of 795 tests in 21 files. These are the On-Page and issue-related files:

- `features/onpage/LinksImagesPage.test.tsx`, `LinksImagesIssueDetailPage.test.tsx`, `linksImages/lib.test.ts`
- `features/onpage/OnPageSettingsPage.test.tsx`, `AuditNotificationsPage.test.tsx`
- `features/onpage/StructuredDataEntityDetailPage.test.tsx`
- `features/onpage/reports/exports.test.tsx`
- `features/onpage/performance/fixplan/FixPlanDetailPage.test.tsx` (`getByText('Pending')` matches more than one element)
- `features/seo/SeoIssuesPage.test.tsx`, `features/problems/ProblemDashboardPage.test.tsx`, `features/fixes/components/ReviewMark.test.tsx`

**Do:** For each test, decide whether the test is out of date (a later story changed the UI or contract) or the code has a real bug. Fix the test or the code to match. Don't skip tests.

**Out of scope:** The failing tests outside On-Page (Off-Page, Dashboard, Pricing, Auth, Accessibility). List them for a separate ticket.

**Done when:** All On-Page, SEO, Problems and Fix Center test files pass.

## GAP-03: Require org membership on crawl write endpoints (BE)

**Problem:** In `SpocOrbit.Platform.WebApi/Controllers/v1/CrawlController.cs`, these endpoints only check that the user is signed in:

- `POST jobs` (start a crawl)
- `POST jobs/{jobId}/cancel`
- `PUT configurations` and `PUT configurations/{id}`
- `PUT schedule`

Other write endpoints in the platform require the `OrgMember` policy, which these don't.

**Do:** Add the same `OrgMember` policy that the other On-Page controllers use, for example `CrawlSettingsController`. Add controller or authorization tests.

**Done when:** A user who isn't a member of the organization gets 403 on each of these endpoints, and existing members can still use them.

## GAP-04: Fix Center guidance for Content, Links, Images and Sitemap rules (BE)

**Problem:** `Application/Fixes/FixTemplateCatalog.cs` has guidance for `TECH-*`, `META-*`, `HEAD-*`, `SD-*` and the older `SEO_*` rules only. These rules have none: `CONTENT-001…009`, `LINK-001…006`, `IMG-001…004`, `SM-001…011` and `KEYWORD-CANNIBALIZATION`. The "Create Fix Task" link for these issues opens a Fix Center rule page with no guidance.

**Do:** Add guidance-only `GuidanceTemplate` entries, the same pattern as DG-ON-004 and DG-ON-005:

- `fix.seo.content` for the `CONTENT-*` rules
- `fix.seo.links` for the `LINK-*` rules, or reuse `fix.seo.internal_links` and `fix.seo.broken_link` where they fit
- `fix.seo.images` for the `IMG-*` rules, or extend `fix.seo.image_alt`
- `fix.seo.sitemap` for the `SM-*` rules
- `fix.seo.cannibalization` for `KEYWORD-CANNIBALIZATION`

Take the remediation text from each module's rule catalog. Check that the frontend Fix Center rule page (`/fix-center/rules/:ruleCode`) renders the new templates.

**Done when:** Every rule code that any On-Page module produces returns a template from Fix Center. Add a test that checks this against all rule catalogs.

## GAP-05: CSV export for Technical SEO (BE + FE)

**Problem:** `TechnicalSeoController` has no export endpoint, so the Technical SEO page has no Export button (DG-ON-004 FE notes).

**Do:**
- **BE:** Add `GET .../technical-seo/audits/{auditId}/export`, following the `export` endpoint in `MetadataAnalysisController`. It should accept the same filters as `findings` and `indexability`, and use `scope` = `findings`, `indexability`, `canonicals` or `redirects`.
- **FE:** Add an export function to `api/technicalSeoApi.ts` and an Export button to `TechnicalSeoPage`, the same way as `MetadataHeadingPage`.

**Done when:** The exported CSV matches the filtered table, and an empty result still gives a CSV with a header row.

## GAP-06: CSV export for Sitemaps (BE + FE)

Same pattern as GAP-05 for `SitemapsController`, `api/sitemapApi.ts` and `SitemapsPage`. Scopes: `issues` and `urls`.

## GAP-07: CSV export for Structured Data (BE + FE)

Same pattern as GAP-05 for `StructuredDataController`, `api/structuredDataApi.ts` and `StructuredDataPage`. Scopes: `issues` and `entities`. This also enables the Export CSV button, which is currently disabled (DG-ON-009 FE notes).

## GAP-08: Show the results of the automatic post-crawl analyses (BE + FE)

**Problem:** After each crawl, the enabled analyses run automatically, but their results are stored only in `crawl_post_runs.results_json`. No API or screen shows them, so a user can't tell whether an analysis was skipped or failed (DG-ON-XXX-POST-CRAWL notes).

**Do:**
- **BE:** Add `GET websites/{websiteId}/crawl/jobs/{jobId}/post-runs`. It returns, for each module: status (Done, Skipped or Failed), reason, and finish time.
- **FE:** Add a "Post-crawl analyses" panel to Crawl & Discovery (`CrawlDiscoveryPage`). List the modules in the order defined in `features/onpage/postCrawl.ts`.

**Done when:** After a crawl, the panel shows each selected module's result, and a module that wasn't selected is shown as "Not selected".

## GAP-09: Pass the selected website to Fix Center, Reports and History (FE)

**Problem:** Links from On-Page pages carry `?websiteId`, but Fix Center, Reports and Audit History ignore it, so the user has to pick the website again (DG-ON-001 and DG-ON-004 FE notes).

**Do:** In those pages, read `websiteId` with `useSearchParams` and preselect that website. If the website doesn't exist or the user can't access it, fall back to the current default.

**Done when:** Following a link from any On-Page tab opens the target page already filtered to the same website. Add one test per page.

## GAP-10: "Mark as Fixed" and per-run Ignore for Links and Images (BE + FE)

**Blocked by decision D3.**

**Problem:** The Links and Images issue status endpoint accepts only `Open` and `Ignored`, and Ignored applies to the whole website, including later audits. "Mark as Fixed" is shown disabled (DG-ON-007 FE notes). Structured Data (DG-ON-009) has the same limitation.

**Do, once D3 is decided:** Add the agreed statuses to the status `PATCH` endpoint, enable the button, and remove the explanatory note from the UI.

## GAP-11: Move the Links and Images change figures to the backend (BE + FE)

**Problem:** The change arrows on the Links and Images KPI cards are calculated in the browser. The page loads the summary of the previous audit and subtracts. This is the only figure in On-Page that the frontend derives itself (DG-ON-007 FE notes, item 6).

**Do:** Add `change` fields to the Links and Images summary DTO, as Content Quality (DG-ON-006) does. Remove the second summary request and the subtraction from the frontend.

## GAP-12: Fix the stale backend migration test and duplicate script numbers (BE)

**Problem:** `SqlServerMigrationScriptsTests` expects 23 scripts, but more than 80 exist. Script numbers V065 and V076 are each used by two scripts.

**Do:** Update the test so it checks the scripts that actually exist and fails when two scripts share a number. Agree with the team how to handle the duplicates without editing scripts that have already been applied.

## GAP-13: Fix the pre-existing failing backend tests (BE)

**Problem:** The DG-ON-014 notes report 14 backend test failures in crawl execution, migration scripts and URL handling. They existed before that work.

**Do:** Run `dotnet test`, then fix or update each failing test. GAP-12 covers the migration test.

**Done when:** `dotnet test` passes, with the opt-in live SQL and browser tests reported as skipped.

## GAP-14: Connect On-Page usage metering to plan limits (BE + FE)

**Blocked by decision D2.**

**Problem:** The usage meter described in the DG-ON-016 notes (`IOnPageUsageMeter`, `OnPageFeatureCodes`, the `onpage/usage` API) doesn't exist in the code. Plan limits are checked separately in each module, a missing plan row means "unlimited", and the page-limit lookup also falls back to unlimited.

**Do:** Build or restore the meter. Connect it to crawled pages, performance measurements, AI, reports, CMS changes and keyword mappings. Seed the approved limits. Show usage on the frontend Billing page.

## GAP-15: Crawl runner safety (BE)

**Problem** (DG-CRAWL-XXX notes):
- Rate limiting per website host happens inside each runner process, so several runners multiply the crawl rate.
- A job that gets requeued can end up with two runners at once. `ResetRunAsync` can then delete rows that the other runner is still writing, and it can hit `SEO_PageFacts` foreign keys.

**Do:** Store the rate limit in the database or another shared store, and make the requeue claim a job only when its lease has expired, using the `UPDLOCK, READPAST` lease pattern from the analysis workers.

## GAP-16: Top issues in the crawl report email (BE)

**Problem:** The crawl completion email (DG-ON-018) has no "top issues" section, because the snapshot doesn't keep a reliable top-issue list for each crawl job.

**Do:** Take the top 5 issues by severity and number of affected pages from `seo_audit_snapshot_issues` for the job, and add them to `CrawlReportEmailTemplate`.

## GAP-17: Staging validation of the Phase 1 flow

**Problem:** Several stories record that they were never built, tested or run against a real environment: DG-ON-002, 009, 011 and 012. Responsive layout hasn't been checked in a browser for DG-ON-008, 009 and 011.

**Do:** On staging, run through the whole flow once:

1. Add and verify a website.
2. Start a manual crawl.
3. Check that the automatic analyses ran (GAP-08).
4. Open each On-Page tab.
5. Open an issue, then follow it to Fix Center.
6. Generate a report and download it as PDF and CSV.
7. Schedule a crawl and wait for it to run.
8. Receive the crawl email.

Check each page at 375px, 768px and 1280px widths. Record what you find in this file.

---

## Product decisions needed (these block tasks)

| ID | Decision | Blocks |
|---|---|---|
| D1 | Scoring weights in `OnPageScoring`, and the definition of "Critical" (today: a high-severity indexability finding). **Decided (2026-11-27):** accept the default for Phase 1: issue weights Critical 10 / High 5 / Medium 2 / Low 0.5 (Technical: Error 5 / Warning 2 / Info 0.5), Critical = a High finding in the Indexability category, method `weighted-severity-density-v1`. | Report scores |
| D2 | Plan limit values for On-Page features (pages, performance, AI, reports, CMS), and whether a missing plan row should mean unlimited or blocked | GAP-14 |
| D3 | Whether Ignore applies to one run or to the whole website, and whether users can mark an issue as Fixed before it is verified. **Decided (2026-11-26):** offer both (Ignore This Run per audit, Ignore Rule website-wide); Fixed is an unverified per-audit claim, separate from verified Resolved. | GAP-10 |
| D4 | Whether at least one analysis must be selected when automatic crawling is on. **Decided (2026-11-27):** accept the default for Phase 1: not required; an automatic crawl may run with no post-crawl analysis selected. | Settings validation |
| D5 | Whether in-app crawl notifications and crawl report emails should both stay. **Decided (2026-11-27):** accept the default for Phase 1: keep both; crawl report emails stay opt-in per member and are off by default (V087). | Notification settings |
| D6 | Whether to use a provider for keyword volume and rank data. Today none is connected, so these figures always show as unavailable. **Decided (2026-11-27):** accept the default for Phase 1: no provider; the figures show as unavailable (`NullKeywordMetricsProvider`). | Keyword Mapping figures |

## Not in Phase 1 (noted only)

- A task workflow in Fix Center. "Create Fix Task" is a link everywhere except Page Performance Fix Plans.
- CSV import for keyword mapping.
- A crawl-job detail page.
- Using canonical tags to merge duplicate pages during a crawl.
