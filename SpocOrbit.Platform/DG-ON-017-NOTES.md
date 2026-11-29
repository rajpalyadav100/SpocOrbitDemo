# DG-ON-017-BE — On-Page SEO Crawl Settings & Auto-Run Configuration (backend notes)

> Proposed in the story as DG-ON-016; renumbered because DG-ON-016 is already used (Billing, Permissions, Notifications & Observability).

## Decisions
- **Facade, no new infrastructure.** `OnPageSettingsService` composes the existing crawl configuration (`seo_audit_configurations`),
  schedule (`crawl_schedules`, run by `CrawlSchedulerService`), post-crawl modules (`PostCrawlModules`, `crawl_post_runs`),
  `CrawlService.CreateJobAsync`, `EntitlementService` and `AuditNotificationService`.
- **robots.txt is always respected.** The settings API returns `respectRobotsTxt = true` and rejects `false` (422). A save writes
  `respect_robots_txt = 1`. The legacy `crawl/configurations` PUT is unchanged.
- **Run Crawl Now with an active crawl** returns that job (202, `alreadyRunning = true`), which is the existing `CreateJobAsync` behaviour.
- **Always on (read-only):** avoid overlapping jobs (`ux_crawl_jobs_active`) and stop at the plan page limit (re-resolved at run time).

## Module registry (`PostCrawlModules.Registry`)
| Code | Selectable | Default | Plan feature | Notes |
|---|---|---|---|---|
| TechnicalSeo, Metadata, ContentQuality, LinksImages, Sitemaps, StructuredData | yes | on | none | Metadata, Content, Links and Structured Data need extracted page facts |
| PagePerformance | yes | off | `onpage_performance_pages` | newly selecting it without the feature is a 402 |
| Recommendations | yes | on | none (rule-based) | depends on the 5 analyses (waits for them) |
| KeywordMapping | no | – | – | no automatic crawl step (CRUD only) |
| AuditMonitoring | no (always on) | – | – | snapshot, comparison and notifications run after every crawl |

Overview, Crawl & Discovery, Page Facts, Reports and Website Changes are not modules. Any code outside `PostCrawlModules.All` is a 422.

## API (additive, `/api/v1`, website-scoped per DG-ON-012/013)
- `GET websites/{id}/crawl-settings`: returns saved settings or defaults, the registry with availability and entitlement, the plan
  page limit, the next run and the caller's crawl notifications.
- `PUT websites/{id}/crawl-settings` (OrgMember):
  - Sections `schedule`, `modules`, `scope`, `execution` and `notifications` are all optional; an omitted section or field keeps its saved value.
  - 422 field keys: `modules`, `scope.sourceMode`, `scope.maxPages`, `scope.maxDepth`, `scope.sitemapUrl`, `scope.includePatterns`,
    `scope.excludePatterns`, `scope.respectRobotsTxt`, `execution.maxRetries`, `schedule.frequency`, `schedule.timezone`,
    `schedule.timeOfDay`, `schedule.dayOfWeek`.
  - 402: a Daily schedule without `crawl_frequency_daily`, or a newly selected plan-gated module.
- `POST websites/{id}/crawl-settings/run-now` (OrgMember, rate limit "expensive"): 202 with `{ jobId, status, alreadyRunning }`.
- `audit-notifications/preferences` gains an optional `crawlLimitReached` (default true).

## Defaults
- Schedule: Weekly, Monday 02:00 UTC, disabled.
- Modules: `PostCrawlModules.Defaults`.
- Source: Website URL.
- Max pages: the plan allowance (within `ServerMaxPages`). Depth: `Crawler:MaxDepth`.
- Retries: on, `Crawler:MaxRetries` (bounded by `Crawler:ServerMaxRetries` = 3; the delay stays `RetryBackoffMilliseconds`).
- Skip unchanged: off.

## Schedule semantics
- Daily and Weekly only (the existing scheduler). Next run comes from `ScheduleCalculator` in the chosen timezone and is DST aware.
- A disabled schedule is saved with `next_run_at = NULL` and is never dispatched.
- The schedule row is the same one the Audit Schedules pages edit; the last save wins.
- "Website timezone": websites have no timezone column. The saved schedule timezone is used, else UTC; the frontend pre-selects the
  browser's zone.

## Crawl scope and execution
- **Source modes** map onto the existing discovery flags:
  - WebsiteUrl: homepage and links.
  - XmlSitemap: sitemap (optional `sitemapUrl`, read before the robots.txt sitemaps) and links.
  - ExistingUrls: homepage plus the URLs fetched successfully by the previous completed crawl, and links.
  - If the source is not changed, the saved flags are kept.
- **Include/exclude patterns:** `UrlPatternSet` (`*` glob or substring) applied to the path and query at enqueue time. A filtered URL
  is out of scope and uses no allowance. The homepage is never filtered; an exclude match wins.
- **Retries:** the per-job `MaxRetries` is snapshotted into `options_json`. 0 means no retry. Only transient failures are retried.
- **Skip unchanged pages:** Page Performance measures only pages that are new or whose `content_hash` changed since the previous
  completed crawl. If none changed, the module is recorded as Skipped. Crawl-time SEO rules still run on every page, so issue
  lifecycle and snapshots stay correct.

## Notifications
- Crawl completed maps to `audit_completed` and crawl failed to `audit_failed`.
- New `CrawlLimitReached` event when `stop_reason = PageLimitReached`, gated by `notification_preferences.crawl_limit_reached`.
- Dedupe key `CrawlLimitReached:{jobId}` in `report_deliveries`; failed deliveries are retried by `AuditMaintenanceWorker`.

## Audit trail
`crawl_settings_events` (append-only) records:
- `SettingsUpdated` (previous and new JSON, actor), written in the same transaction as the configuration and schedule.
- `ScheduleEnabled` / `ScheduleDisabled`.
- `RunNowRequested` (with the job).

Scheduled dispatches remain traceable through `crawl_jobs.schedule_id`; module outcomes through `crawl_post_runs.results_json`.

## Schema
`V086__crawl_settings.sql` (additive, idempotent) adds:
- configuration columns `crawl_source_mode`, `sitemap_url`, `include_patterns_json`, `exclude_patterns_json`, `skip_unchanged_pages`,
  `retry_failed_pages`, `max_page_retries`, `updated_by`;
- `notification_preferences.crawl_limit_reached`;
- the `crawl_settings_events` table with an append-only trigger.

## Known limitations / follow-ups
- Notification preferences are per member, not per website; the Settings page edits the caller's own choices.
- An older client that PUTs `audit-notifications/preferences` without `crawlLimitReached` turns it back on (default true).
- Rows saved earlier through `crawl/configurations` with `respect_robots_txt = 0` keep that until saved from the Settings page.
- Skip unchanged covers Page Performance only. Other analyses are job-level and cheap, and copying findings would corrupt history.
- If a changed page is not eligible for performance measurement, the performance service rejects the run and the module is Skipped.
- Frontend (DG-ON-017-FE): Settings tab in `OnPageHeader.tsx`/`lib.ts`, `types/crawlSettings.ts`, `api/crawlSettingsApi.ts`, plus the
  optional `crawlLimitReached` in `types/auditNotification.ts`.
- Pre-existing, not fixed:
  - `CrawlController` has no `OrgMember` policy on configuration save or job creation.
  - Duplicate V065/V076 script numbers.
  - `include_subdomains` is unused. GAP-11 retired it as reserved: the global `Crawler:AllowSubdomains` is the only switch.
  - `DG-ON-016-NOTES.md` describes code that is not in the tree.
