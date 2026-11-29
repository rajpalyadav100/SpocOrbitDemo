# DG-ON-018 — On-Page SEO crawl completion email report (backend notes)

> Proposed in the backlog as "DG-ON-017". That id is already used in code for the On-Page Settings page, so this story is DG-ON-018.

## Decisions
- **Recipients:** organization members opt in for themselves through their own `notification_preferences` row. There is no recipient table, and the API never exposes a recipient list. Failure reports go to administrators only, the same rule as `AuditFailed`.
- **Defaults:** `report_on_scheduled_completion` and `report_on_manual_completion` default to **off** (V087). The existing toggles also gate the report: `audit_partial` for partial crawls, `audit_failed` for failed crawls, and `crawl_limit_reached` for crawls stopped at the plan limit. `email_enabled` is the global opt-out.
- **One professional email per crawl:** the plain one-line notices (`AuditEmailTemplates`) are gone. Every crawl email uses the branded `CrawlReportEmailTemplate`: logo, tagline, status badge, metric cards, severity chips, issue changes, CTA and footer.
  - A member who has not opted in to the report gets one consolidated email per crawl. It combines every event they want: completed, partial or failed; new, resolved and regressed issues; plan limit. The first wanted event is the dedupe key.
  - A member who has opted in gets only the full crawl report, which also includes module outcomes.
  - The scheduled-run notice uses the same branded layout.
- **Every selected module's results are in the email.** When the website runs post-crawl modules, both crawl emails wait until the `crawl_post_runs` row is Done. `IAuditNotificationRepository.GetJobModuleResultsAsync` reads each module's own latest run for the job (filtered by organization):
  - Technical SEO: pages analysed, errors, warnings and indexability score.
  - Metadata & Headings: pages analysed, metadata issues and heading issues.
  - Content Quality: pages analysed and issues.
  - Links & Images: links and images checked, and issues.
  - Sitemaps: sitemaps checked and issues.
  - Structured Data: pages processed, schema entities and issues.
  - Page Performance: pages measured, pages failed and performance issues.
  - Recommendations: total recommendations and high-priority recommendations.

  The post-crawl run now always waits, up to `MaxWaitMinutes` (120), for queued Metadata, Content, Links & Images, Sitemap and Structured Data runs before it is Done. Before this change it only waited when Recommendations was selected. Page Performance is still not waited for.
  A module shows "Completed" only when its own run says so. Otherwise it shows "Still processing", "Skipped" with the module's own reason, "Failed" or "Not run".
- **Cancelled crawls** send nothing. There is no one-click unsubscribe; the footer links to the On-Page settings page.

## How it works
- `IAuditNotificationService.NotifyCrawlReportAsync` returns without sending unless the job is Completed or Failed. It also returns early while the job has a `crawl_post_runs` row that is not Done.
- It is called from three places:
  - `CrawlExecutionService` when a job completes. This sends the report only if no post-crawl run was scheduled.
  - `CrawlExecutionService.FailAsync`.
  - `PostCrawlAnalysisService` when the run reaches `Done`, including when it gives up.
- **Outcome:** Failed, StoppedAtPlanLimit (`PageLimitReached`), Stopped (`TimeLimit` or `ConfiguredLimitReached`), Partial (failed or skipped pages, or a post-run with CompletedWithErrors or Failed), otherwise Completed.
- **Content** comes only from the job's own persisted data:
  - metrics from `crawl_jobs`; nullable values show as "Unavailable";
  - score and severity from the job's own `seo_audit_snapshots` row, left out when there is none;
  - module status from `crawl_post_runs.results_json`: Ran, Skipped, Failed or Not run. "Ran" means the module started; its own results may still be processing.
- **Delivery** uses `report_deliveries` with type `CrawlReport` and dedupe key `CrawlReport:{jobId}`, so each member gets at most one report per job. The existing 3-attempt retry in `AuditMaintenanceWorker` rebuilds the report from persisted data.
- **Link:** `{FrontendUrl}/on-page-seo/crawl-discovery?websiteId=…`. The page does not accept a job id yet.

## API (additive)
`GET` and `PUT /api/v1/websites/{id}/crawl-settings`: `notifications` gains `crawlPartial`, `reportOnScheduledCompletion` and `reportOnManualCompletion`. Omitted fields keep their saved value.

## Follow-ups
- FE: `SpocOrbit-web/src/types/crawlSettings.ts` still follows the draft contract. It has to be reconciled with the backend: `limitReached`, the new fields, int `dayOfWeek`.
- ~~Top issues are not included~~. Done in GAP-16 (see `DG-GAP-16-NOTES.md`): top 5 issue types from the job's own `seo_audit_snapshot_issues`. Severity counts and top issues cover crawl-time findings only.
