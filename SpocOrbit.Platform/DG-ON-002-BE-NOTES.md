# DG-ON-002 / BE-ON-002 — Crawl orchestration and safe URL discovery (backend notes)

Build, tests and staging validation were **not run** for this change (instruction: do not run builds/tests). Treat everything below as
"implemented, unverified" until `dotnet build` / `dotnet test` and a staging run pass.

## REUSE / EXTEND / BUILD

| Item | Decision |
|---|---|
| `websites`, `crawl_schedules`, `seo_findings`, `website_verifications` | REUSE |
| `crawl_jobs`, `crawl_pages` | REUSE + EXTEND (V026 columns now mapped in C#; V027 adds `options_json`, `heartbeat_at`) |
| `seo_audit_configurations` | EXTEND via **V027** (V025 created a narrow table; V026's guarded CREATE was a no-op) |
| Crawl worker / scheduler | REUSE (`CrawlRunnerWorker`, `CrawlExecutionService` extended; no new worker) |
| Config entity/repo/service, robots, sitemap, rate limiter, history service | BUILD |

## Database (V027, forward-only, idempotent, no `GO`)
* Adds the missing configuration columns, limit/JSON CHECK constraints and the FK to `websites` (only when no FK exists).
* Re-asserts the V026 `crawl_jobs` / `crawl_pages` columns (no-ops if present). New: `crawl_jobs.options_json` (run snapshot),
  `crawl_jobs.heartbeat_at` (worker lease), index `IX_crawl_jobs_running_heartbeat`, `IX_seo_findings_crawl_job`.
* **Rollback (manual):** drop the added constraints/indexes, then the added columns. No data is rewritten.
* The repo uses Dapper + embedded scripts, not EF Core; "EF migrations" in the story maps to this script.

## API (all under `/api/v1/websites/{websiteId}/crawl`, additive)
| Route | Notes |
|---|---|
| `GET configurations` | effective configuration (saved or server defaults), server maximums, sources, policy |
| `PUT configurations` / `PUT configurations/{configurationId}` | create/update; id must be the website's own (else 404); limits above server/plan maxima → 422 |
| `POST jobs` | now **202 Accepted** + `Location`; optional body `configurationId`, `sources`, `seedUrls`; `Idempotency-Key` header/body |
| `GET jobs/{jobId}` | counts, backend `progressPercent`, `elapsedSeconds`, `issuesFound` |
| `GET jobs` | unchanged list when no query; `?page=&pageSize=` returns the paged envelope |
| `POST jobs/{jobId}/cancel` | unchanged route; now also sets `cancelled_at`; a running job notices within `CancelPollMilliseconds` |

Status strings stay `Pending/Running/Completed/Failed/Cancelled` (not `Queued/Cancelling`) to keep the existing contract.

## Behaviour
* Job creation snapshots effective options (config or defaults, clamped to server ceilings **and** the plan's `max_pages_per_website`)
  into `options_json`. Jobs without a snapshot run with the previous homepage-only behaviour.
* Discovery: homepage, `robots.txt`-declared + `/sitemap.xml` sitemaps (index supported, `.gz` skipped), seed URLs. Every page row stores
  `discovery_source`, `final_url`, `redirect_chain_json`, `content_type`, `response_bytes`, timestamps.
* Robots exclusions, security blocks, oversize responses and out-of-time URLs are **Skipped** pages with `skipped_reason` (never Failed).
* Transient failures (timeout, network, 429/502/503/504) retry `MaxRetries` times with exponential backoff; blocked/permanent never retry.
* SSRF: forbidden host names (`localhost`, `*.internal`, `*.local`, single-label, metadata names), every redirect hop, and
  `SocketsHttpHandler.ConnectCallback` that connects only to the IPs it validated (DNS-rebinding window closed). Playwright sub-requests
  now check all resolved addresses.
* Stale `Running` jobs (no heartbeat for `StaleJobMinutes`) are re-queued by the runner; a restarted job clears its earlier pages.

## Settings (defaults in `CrawlerOptions`; no appsettings change was made)
`ServerMax*` ceilings, `MaxSeedUrls`, `MaxAllowedDomains`, `Default*`, `RuleSetVersion`, `MaxRetries`, `RetryBackoffMilliseconds`,
`MaxSitemapFiles`, `MaxSitemapBytes`, `MaxRobotsBytes`, `StaleJobMinutes`, `UserAgent`, `CancelPollMilliseconds`.
Override via the `Crawler` section / env `Crawler__...`. No secrets involved.

## Known gaps and decisions to confirm
1. **Frontend contract mismatch.** `SpocOrbit-web/src/types/crawl.ts` + `api/crawlApi.ts` already contain a different, speculative
   BE-ON-002 contract (`crawl/configuration`, `timeLimitMinutes`, `maxPageSizeMb`, `crawl/policy`, `crawl/summary`, `crawl/progress`,
   `history/trend`). It was **not** changed (frontend is out of scope); it must be reconciled with the routes above or the backend
   extended. `summary`, `progress`, `policy`, `trend` endpoints are not implemented.
2. ~~`issuesFound` counts `seo_findings.crawl_job_id`, which holds only the latest crawl that touched a finding, so older jobs under-report.~~
   Fixed by GAP-11: it reads the job's `seo_audit_snapshots.total_issues` and falls back to the live count without a snapshot.
3. ~~In-process per-host rate limiting: multiple runner instances multiply the effective rate.~~ Fixed by GAP-15 (`crawl_host_rate_slots`).
4. robots.txt now applies by default, which can reduce pages crawled for existing sites; 5xx robots = disallow all (RFC 9309).
5. A response larger than the job's size cap is now skipped instead of silently truncated.
6. `SqlServerMigrationScriptsTests` expects an outdated script inventory (pre-existing) and will still fail; V024/V026 contain `GO` /
   result sets and a nested transaction and may fail under the migrator (pre-existing, flagged in DG-ON-001 notes).
7. Not covered by automated tests: SQL of the new repositories, the `ConnectCallback`, Playwright check, worker loop, time-limit stop.

## Staging checklist
Apply migrations on a clean DB; run API with `Crawler:Runner:Enabled=true`; PUT a configuration; POST a job twice with one key
(same job, 202); watch counters on `GET jobs/{id}`; cancel mid-run; try seeds pointing at `127.0.0.1`, `169.254.169.254` and a host
that redirects to a private address; verify egress rules and structured logs (retries, stale re-queues, sitemap problems).
