# GAP-37: Regression comparison, critical alerts and weekly report miss post-crawl findings (BE)

Follow-up to the "Out of scope" item in `GAP-33-NOTES.md`.

## Confirmation
- **Confirmed from the code.** `CrawlComparisonRepository.GetCurrentFindingsAsync` reads only `seo_findings` / `a11y_findings` with this job's `crawl_job_id`. `CrawlExecutionService` called `RegressionEngine.RunComparisonAsync` and `ReportingService.ProcessComparisonAsync` at crawl completion, before the post-crawl modules wrote their findings. So TECH-, META-/HEAD-, CONTENT-, LINK-/IMG-, SM- and SD- findings were never in `crawl_comparison_items`, critical alerts or the weekly report.
- **Side effect.** `ApplyProblemStateAsync` set module findings that were not in the comparison to `is_current = 0`, so their Problem Dashboard state was wrong too.

## Change
- **Crawl completion.** When `IPostCrawlAnalysisService.ScheduleAsync` returns true, `CrawlExecutionService` skips the comparison and `ProcessComparisonAsync`, the same way as the snapshot (the flag is renamed `deferToPostCrawl`). It still runs them when no modules are selected or when scheduling throws.
- **Post-crawl run.** `PostCrawlAnalysisService` runs them once the analyses finished:
  - final stage: comparison → snapshot → save Done → `ProcessComparisonAsync` → crawl emails;
  - give-up after `MaxAttempts`: save Done/Failed → comparison → snapshot → `ProcessComparisonAsync` → crawl emails (GAP-33's save-first order is kept).
- **Retry safety.** Both calls are idempotent per job:
  - the comparison MERGEs `crawl_comparisons` on `crawl_job_id` and replaces its items;
  - `ApplyProblemStateAsync` advances counters once per job (`classified_crawl_job_id`);
  - critical alerts dedupe on `CriticalAlert:{comparisonId}`, and that id is stable;
  - a weekly report is not due again once saved.

## Contracts
- **`PostCrawlAnalysisService` constructor** gains optional parameters `IRegressionEngine? regressionEngine = null, IReportingService? reporting = null`. Both are already registered as scoped, so DI resolves them. There is no cycle.
- **Unchanged.** No API routes, DTOs, interfaces, enums, SQL or frontend changes. No migration.
- **Behaviour.** For websites with modules:
  - the comparison, Problem Dashboard classification, critical alerts and weekly report appear when the post-crawl run finishes, up to `Analysis:PostCrawl:MaxWaitMinutes` later;
  - counts now include module findings.

## Known limits
- **One-time "Regressed" findings after release (accepted).** On the first crawl after release, existing module findings are not in the previous comparison and their `first_seen_at` is older than the job's start. They are classified **Regressed**, and websites with high-severity (severity 2) module findings send one critical alert. From the next crawl on, they are Unchanged.
- **Overlapping crawls.** The previous and latest comparisons are picked by `created_at`. A crawl that completes while another job's post-crawl run is still waiting can save its comparison first, so the order can be inverted. Rare; not fixed here.
- **Late modules.** A module still running when `MaxWaitMinutes` runs out, or re-run manually from its tab later, is missing from that job's comparison. Its findings show as Regressed on the next crawl.
- **Site-level findings.** Sitemap and structured-data findings on URLs that are not crawled pages may never count as rechecked, so they show NotRechecked instead of Resolved. Already true for site-level scans.
- **Worker disabled.** No comparison or alerts until the post-crawl worker runs. The snapshot and crawl emails already depend on it.
- **Noted, out of scope.** Weekly report emails are lost on a crash between `SaveReportAsync` and the sends. `ReportingService` uses `DateTimeOffset.UtcNow` instead of `IClock`.

## Tests
- **`CrawlExecutionServiceTests`:**
  - the comparison and reporting are deferred when a post-crawl run is scheduled;
  - they run at completion when there is no run or scheduling throws.
- **`PostCrawlAnalysisServiceTests`:**
  - nothing runs while waiting;
  - order: comparison, snapshot, Done, alerts/weekly report, crawl report;
  - on give-up, both still run before the crawl report;
  - a failure after the comparison retries it for the same job, and reporting runs once.
- **`RegressionEngineServiceTests`:** a re-run for the same job saves the same items for that job, including a module rule code.

## Verification (dev DB)
1. Select Metadata for a site, crawl, and wait for `post_crawl_runs.stage = 'Done'`.
2. `SELECT i.rule_code FROM crawl_comparison_items i JOIN crawl_comparisons c ON c.id = i.comparison_id WHERE c.crawl_job_id = @job AND (i.rule_code LIKE 'META-%' OR i.rule_code LIKE 'HEAD-%')` returns rows.
3. A new severity-2 module finding on the next crawl creates a `report_deliveries` row with `CriticalAlert:{comparisonId}`.
4. With an empty module selection, the comparison exists right after the crawl completes.
