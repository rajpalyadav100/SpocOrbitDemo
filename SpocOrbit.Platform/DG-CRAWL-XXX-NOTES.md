# DG-CRAWL-XXX-BE — Crawl Count Accuracy & Plan-Based Page Limit Enforcement

> Replace `DG-CRAWL-XXX` (here and in code comments) with the assigned story id. FE task is blocked on this one.

## Decisions (approved 2026-11-21)
- **Free allowance:** `V083` (Free `max_pages_per_website` = 8) stays as an approved product decision. Crawler code and
  tests contain no plan values; limits come from `plan_features` through `PlanLimitLookup` / `EntitlementService`.
- **Quota policy (documented change):** *fetch attempts* (Fetched + Failed) consume the per-crawl allowance. Policy skips
  (robots.txt, network-security block, oversize, time limit), duplicates, invalid and out-of-scope URLs do not.
  Before: the limit capped *discovered* URLs, so robots/size skips also consumed it.
- **URL identity:** within one job, `http`/`https` and `www.`/apex variants of the website's host are one page.
- **Skipped-by-limit:** counter only (`crawl_jobs.pages_skipped_limit`), no `crawl_pages` rows.

## Root cause of "49 pages crawled" (BE-01)
Code facts:
- Before this change `CrawlExecutionService.Enqueue` stopped *discovering* at `MaxPages`, so a job could never report
  more crawled pages than its effective limit. A job showing 49 therefore ran with an effective limit of 49 or more.
- Paths to a limit of 49 or more:
  - `PlanLimitLookup` returns null (feature row missing or disabled; fail-open), so `CrawlerOptions.MaxPages = 50` is used.
  - A job with no `options_json` runs with `CrawlRunOptions.Legacy` (50, no plan clamp).
  - The org's effective plan is not Free.
- Why 8 real pages become many URLs: only exact strings were deduped. `http` vs `https`, `www.` vs apex (subdomains are
  in scope by default), redirect source + target, and query variants each counted as a page. The trailing-slash trim
  also ran over the query string.
- "Pages crawled" is always the per-job `crawl_jobs.pages_crawled` column. No query sums `crawl_pages` across jobs.
- If Billing shows 25 for Free, `V083` is not applied in that environment.

**To confirm in the affected environment (read-only; record the confirmed cause here).** For the website's jobs:
1. `id, status, created_at, schedule_id, JSON_VALUE(options_json,'$.maxPages'), pages_discovered, pages_crawled,
   pages_failed, pages_skipped`.
2. Whether `schema_migrations` contains `V083__free_plan_pages_per_website.sql`.
3. The org's `subscriptions` row and its plan's `plan_features` row for `max_pages_per_website`
   (`is_enabled`, `numeric_limit`).
4. `crawl_pages` of the job grouped by host, scheme, path without trailing slash, query present, `final_url`,
   `discovery_source`.
5. Which UI widget showed 49 and which field it binds to.

Confirmed cause: _pending (to be filled from the queries above; do not change historical counts)._

## Metric semantics
| API field | Column | Meaning |
|---|---|---|
| `urlsFound` / `counts.found` | `urls_found` | Valid, in-scope candidates (homepage, seeds, sitemap, links) before dedupe |
| `duplicateUrls` / `counts.duplicates` | `urls_duplicate` | Candidates whose identity was already seen in this job, including redirect targets and DB-rejected rows |
| `pagesDiscovered` / `counts.discovered` | `pages_discovered` | Unique eligible URLs (no longer capped by the plan limit; bounded by `ServerMaxPages`) |
| `pagesCrawled` / `counts.crawled` | `pages_crawled` | Unique pages fetched successfully (2xx/3xx) in this job |
| `pagesFailed` / `counts.failed` | `pages_failed` | Unique eligible URLs whose fetch failed |
| `pagesSkipped` / `counts.skipped` | `pages_skipped` | Policy skips (robots, blocked, oversize, time limit) |
| `pagesSkippedByLimit` / `counts.skippedByLimit` | `pages_skipped_limit` | Unique eligible URLs not fetched because the allowance was used up |
| `pageLimit` | `page_limit` | Effective limit of the run: min(job snapshot, current plan) |
| `limitReached` | `limit_reached` | True when at least one unique eligible URL was skipped by limit |
| `stopReason` | `stop_reason` | `Completed`, `PageLimitReached` (the plan's allowance), `ConfiguredLimitReached` (a lower cap from crawl settings), `TimeLimit`, `Cancelled` or `Failed` |

- Invariants: `pagesCrawled + pagesFailed ≤ pageLimit`. At completion,
  `pagesDiscovered = pagesCrawled + pagesFailed + pagesSkipped + pagesSkippedByLimit`.
- Historical jobs return `null` for the new fields ("not measured"). `page_limit` is backfilled from `options_json`
  only, which is a traceable source.
- A run that stops at the allowance is `Completed`, with `error = null` and `stopReason = PageLimitReached`. It is not
  a failure.
- `pages-per-website` is a per-crawl cap. `monthly_scans` is metered separately and unchanged (`CrawlService.CreateJobAsync`).

### Default page cap (follow-up fix)
- **Reported:** an Agency website (2,000 pages per website) stopped at "49 / 50 pages" and was told "Your plan's limit
  of 50 was reached".
- **Cause:** with no saved crawl configuration, the run used the global `Crawler:MaxPages` (50, `appsettings.json`).
  The plan limit only ever lowered it. The stop reason also didn't say which cap applied.
- **Fix:**
  - `CrawlConfigurationRules.Defaults(o, planMax)` defaults an unconfigured website to its plan allowance (within
    `ServerMaxPages`). `Crawler:MaxPages` applies only when no plan limit is known.
  - A saved configuration's `max_pages` is still honoured.
  - When the cap that stopped the run is below the plan allowance, the stop reason is `ConfiguredLimitReached`, and
    the UI points to crawl settings, not Billing.
- **Existing jobs:** they keep their snapshot (for example 50); the next crawl uses the new default.

## URL identity (`UrlNormalizer.IdentityKey`)
On top of `NormalizeForCrawl` (lowercase scheme and host, no fragment, no default port, tracking parameters dropped,
query sorted, trailing slash trimmed from the path only):
- the scheme is ignored
- a leading `www.` is folded onto the website's host
- path case and the remaining query are kept, so genuinely distinct pages stay distinct

`crawl_pages.url_key` = SHA-256(identity), unique per job through the filtered index `ux_crawl_pages_job_urlkey`.

## Enforcement (`CrawlExecutionService`)
- The limit is re-resolved at run time from the existing entitlement service, so a downgrade after queueing still
  applies and legacy jobs are clamped too. A failed or empty lookup keeps the job snapshot and logs a Warning.
- A fetch slot is reserved under the run lock before a URL is scheduled. A batch completes before the next
  reservation, so parallel fetches cannot exceed the limit. Policy skips give their slot back.
- Redirects: when a fetch's final identity was already fetched in this job, the URL is counted as a duplicate (no row,
  no SEO or a11y scan). A later link to a redirect target is a duplicate at discovery.
- Reaching the limit is logged at Warning (`{JobId}`, `{Limit}`, `{Skipped}`).

## Schema
`V084__crawl_metrics_and_page_identity.sql`: nullable `crawl_jobs.urls_found`, `urls_duplicate`, `pages_skipped_limit`,
`page_limit`, `limit_reached`, `stop_reason`; `crawl_pages.url_key BINARY(32)` and filtered unique index
`ux_crawl_pages_job_urlkey`. Additive and idempotent; historical rows keep `url_key = NULL`.

## API (additive, `/api/v1`, no version bump)
- `CrawlJobDto` (+`urlsFound, duplicateUrls, pagesSkippedByLimit, pageLimit, limitReached, stopReason`)
- `CrawlCountsDto` (+`found, duplicates, skippedByLimit`)
- `CrawlJobDetailDto` (+`pageLimit, limitReached, stopReason`)
- `CrawlHistoryItemDto` (+`pagesSkippedByLimit, limitReached`)

FE hand-off: `src/types/crawl.ts` (optional fields), plus the label for "Pages per website" on Billing (a per-crawl
limit; `/v1/usage` reports `used = 0` because it is not metered).

## Known limitations / follow-ups
- Canonical tags are not used to merge pages (avoids joining distinct pages).
- ~~`PlaywrightPageFetcher` returns the requested URL as `FinalUrl`, so redirect dedupe applies to the HTTP fetcher only.~~ Fixed by
  GAP-11: rendered pages report the post-navigation URL and redirect chain (see `GAP-11-CRAWL-NOTES.md`).
- `PlanLimitLookup` fails open (missing or disabled feature means unlimited, capped at `ServerMaxPages`). Fail-closed
  is a product decision.
- Session and pagination query parameters remain distinct pages by design.
- Pre-existing, not fixed:
  - ~~a stale re-queue can put two runners on one job; `ResetRunAsync` deleting rows still being written~~ fixed by GAP-15
    (leased claim, owner-guarded writes; see `GAP-15-NOTES.md`)
  - ~~that DELETE can hit NO ACTION foreign keys (`SEO_PageFacts` and others)~~ fixed by GAP-15 (transactional, FK-ordered reset)
  - ~~the per-process rate limiter~~ fixed by GAP-15 for the crawl runner (shared `crawl_host_rate_slots`)
  - `WebsiteService.NormalizeUrl` is a separate normaliser
- `UrlNormalizer.Normalize` now trims a trailing slash from the path only. Other callers compare normalised values on
  both sides, so only URLs with a query after a trailing-slash path change form.
