# DG-OFF-002 / BE-OFF-002 — Internal Web Discovery and Crawling Engine (backend notes)

Backend only. No frontend change: the discovery UI is a later ticket (no discovery screens exist in `SpocOrbit-web` yet).

## Reuse (nothing duplicated)
| Need | Reused |
|---|---|
| Websites / tenancy | `IWebsiteRepository.GetAsync(org, id)` (404 for another tenant), `IWebsiteVerificationService.EnsureVerifiedAsync` |
| Fetching / SSRF | `IPageFetcherResolver` -> `SafeHttpPageFetcher` (`SsrfGuard` on every hop, size/time caps), `ITextResourceFetcher` for robots.txt and sitemaps |
| robots / sitemap / URLs | `RobotsPolicy`, `SitemapDiscovery`/`SitemapParser`, `HostRateLimiter`, `HostPolicy`, `UrlNormalizer`, `HtmlAnalyzer.ExtractTitle` |
| Worker pattern | `CrawlRunnerWorker` shape: `Enabled` flag, scope per iteration, `UPDLOCK, READPAST` claim, stale-heartbeat requeue |
| Audit | `off_page_audit_events` via `IOffPageSettingsRepository.AddAuditEventAsync` (event type only, never URLs) |
| Plan gate | `FeatureCodes.OffPageSeo` (no `RecordUsageAsync`, same as the DG-OFF-001 toggle) |
| Schema | V056 tables, extended additively by V057 |

## Decisions and deviations from "reuse crawl_jobs"
- **Separate runner, shared primitives.** `crawl_jobs` allows one active job per website (`ux_crawl_jobs_active`) and `CrawlExecutionService` also runs On-Page SEO/accessibility steps, so discovery has its own `DiscoveryRunnerWorker` + `DiscoveryExecutionService`. `off_page_discovery_runs` is the queue (as `crawl_jobs` is for On-Page). No other scheduler, queue or fetcher was added. On-Page code paths are untouched (`RobotsPolicy` is unchanged; crawl-delay is parsed by the new `RobotsCrawlDelay`).
- **One run = one source** (V056 has `crawl_source_id NOT NULL`). The unique filtered index `UX_off_page_discovery_runs_active_source` allows one queued/running run per website+source.
- **V057** adds `idempotency_key`, `heartbeat_at`, `claimed_at`, `cancel_requested`, `attempt`, `parent_run_id`, `requested_by`, `correlation_id`, `pages_failed`, `pages_skipped` and three indexes. Forward-only, idempotent, no `GO`, no own transaction.
- **Competitors** are sources of type `competitor` (bare domain accepted, stored as `https://domain/`). No competitor table exists in the repository.
- **Existing crawl** source reads the pages fetched by the website's latest completed crawl job (tenant-checked through the job).
- **Retry** = a new run linked by `parent_run_id` (terminal runs are final). **Resume** = automatic: a running run with a stale heartbeat (`DiscoveryOptions.StaleRunMinutes`) is re-queued; results are upserts (unique per run), so a repeated run creates no duplicates. A run the user asked to cancel is cancelled instead of re-queued.
- **Cancel**: queued runs are cancelled at once; running runs are flagged and stop at the next progress checkpoint.
- **Idempotency key** is optional (as for `CreateCrawlJob`); the single active run per source already prevents duplicate submissions.
- **Relevance** is evidence-based keyword overlap (website name + saved business description against title, meta description, headings and anchors). No AI gateway call. Evidence (matched keywords) is stored with the page.
- Discovery data is stored without HTML. Per-page evidence (final URL, redirect chain, H1–H6, up to 50 outbound links with anchor and rel, matched keywords) is in `metadata_json`.
- `GET .../off-page/overview` (DG-OFF-001) is **not** changed (it still reports discovery as `not_available`); the new `GET .../off-page/discovery/overview` is the discovery dashboard. Switching the DG-OFF-001 indicators is left for the UI ticket so that existing contract and tests stay stable.

## Mandatory restrictions (not user-configurable)
robots.txt (incl. 5xx = disallow, Crawl-delay honoured up to `MaxCrawlDelaySeconds`), SSRF/redirect validation, response size and timeout caps, content-type allow-list (`text/html`, `application/xhtml+xml`), crawler user agent `SpocOrbitBot`, server ceilings for pages/depth/rate/domains/pages-per-run/run time. Source `settings` only expose `maxPages`, `maxDepth`, `requestsPerHostSecond`, `followLinks`, `includePatterns`, `excludePatterns`, all clamped.

## API (`/api/v1/websites/{websiteId}/off-page/discovery`)
Reads: `OrgMember`. Writes (sources, runs): `OrgAdmin`. Start/retry use rate-limit policy `expensive` and return 202 + `Location`.
`GET overview`, `GET|POST sources`, `PUT sources/{id}`, `PATCH sources/{id}/status` (`{ "enabled": bool }`), `POST|GET runs`, `GET runs/{id}`, `POST runs/{id}/cancel`, `POST runs/{id}/retry`, `GET domains`, `GET domains/{id}`, `GET pages`, `GET pages/{id}`. Lists take `page`/`pageSize` (1..100) and per-resource filters; relevance bands: high >= 70, medium 40–69, low < 40.

## Known gaps / risks
- Per-host rate limiting is per run and in-process (like On-Page). Several runner instances or concurrent runs can exceed a host's limit together.
- Gzip sitemaps are skipped (existing `SitemapDiscovery` behaviour). Extraction is regex-based (existing style); malformed HTML degrades per part and never fails the run.
- Duplicate-source detection is an application check (the 2048-char URL cannot be a unique index key); a race between two simultaneous creates could insert two identical sources.
- `Tests/Infrastructure/SqlServerMigrationScriptsTests` was already inconsistent with V001–V056 (script count, `GO`); not touched.
- No test exercises the SQL (claim, stale requeue, MERGE upserts, list filters): there is no SQL Server harness for these tables. Worker restart/interruption is covered only at the service level (re-run is idempotent) and by SQL review.
- Unrelated findings (not fixed, out of scope): hard-coded DB password in appsettings, no generic audit log, correlation id not pushed into Serilog `LogContext`.
