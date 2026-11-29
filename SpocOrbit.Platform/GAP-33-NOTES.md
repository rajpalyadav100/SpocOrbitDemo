# GAP-33: Issue Lifecycle misses findings from post-crawl analyses (BE)

Follow-up to risk R1 in `GAP-24-NOTES.md`.

## Confirmation
- **Confirmed from the code.** The post-crawl modules write their findings to `seo_findings` with this job's `crawl_job_id` only when they run (for example `MetadataAnalysisRepository.UpsertFindingAsync`). The snapshot was taken at crawl completion, before they ran, and it copies only `seo_findings WHERE crawl_job_id = @crawlJobId`. So META-/HEAD-, TECH-, SM-, CONTENT-, LINK-/IMG- and SD- findings were missing from that job's snapshot and totals.
- **Worse than reported.** `GetResolvableAbsentStatesAsync` treats an open lifecycle state that is absent from the snapshot (on a page that was fetched) as fixed. So the open module issues were marked **Resolved** at every crawl and came back as **Regressed** on the next one.
- **Data check (one crawl).** Not run yet. Use these queries on a dev DB with Metadata selected, after the post-crawl run is Done:
  - `SELECT COUNT(*) FROM seo_findings WHERE crawl_job_id=@job AND (rule_code LIKE 'META-%' OR rule_code LIKE 'HEAD-%')`
  - the same filter on `seo_audit_snapshot_issues` for the job's snapshot (0 before this change)
  - `seo_issue_lifecycle_events` with `crawl_job_id=@job AND new_classification='Resolved'` for META-/HEAD- (the false resolves)

## Change
- **Decision.** The snapshot is deferred, not appended to. Nothing is appended to an existing snapshot, so V047's immutability and the `seo_audit_snapshots` header triggers are unchanged.
- **Crawl completion.** `CrawlExecutionService` no longer takes the audit snapshot when `IPostCrawlAnalysisService.ScheduleAsync` reports that the job has a post-crawl run. It still takes it when no modules are selected or when scheduling throws.
- **Post-crawl run.** `PostCrawlAnalysisService` takes the snapshot (`IAuditSnapshotService.CreateForCompletedJobAsync`) once the analyses finished:
  - in the final stage, after Recommendations and **before** Done is saved, so a crash in between retries the stage; the snapshot is idempotent per job;
  - on give-up after `MaxAttempts`, because the crawl itself completed;
  - in both cases before the crawl emails (`NotifyJobFinishedAsync` / `NotifyCrawlReportAsync`).
- **Result.** The snapshot issues, the header totals (`total/high/medium/low`, `category_summary_json`), the lifecycle state/events, the GAP-16 email top issues and the lifecycle counts all include the module findings. Open module issues are no longer falsely Resolved.

## Contracts
- **`IPostCrawlAnalysisService.ScheduleAsync`** now returns `Task<bool>`. True means the job has a post-crawl run, either created now or already there. Its only caller is `CrawlExecutionService`.
- **`PostCrawlAnalysisService` constructor** gains an optional last parameter `IAuditSnapshotService? snapshots = null`. Both services are already registered, so DI resolves it. There is no cycle.
- **Unchanged.** No API routes, DTOs, enums, SQL or frontend changes. No migration.
- **Behaviour.** For websites with modules, the Audit History entry, the snapshot and the lifecycle transitions appear when the post-crawl run finishes, up to `Analysis:PostCrawl:MaxWaitMinutes` later. Emails already waited this long.

## Known limits
- **Late modules.** A module still running when `MaxWaitMinutes` runs out, or re-run manually from its tab later, is not in that job's snapshot. Its absent lifecycle states can still be resolved by mistake. An append path could cover this later.
- **Worker disabled.** If the post-crawl worker is off, a scheduled run produces no snapshot until the worker runs. The crawl emails already depend on this worker in the same way.
- **Existing data.** Past snapshots are not backfilled, because they are immutable. Issues that were falsely Resolved show as Regressed once on the next crawl and are Persistent after that.
- **Out of scope.** `RegressionEngine.RunComparisonAsync` and `ReportingService.ProcessComparisonAsync` (DG-MON) still run at crawl completion and have the same timing gap for module findings.

## Tests
- **`CrawlExecutionServiceTests`:**
  - the snapshot is deferred when a post-crawl run is scheduled;
  - it is taken at completion when no run exists or scheduling throws.
- **`PostCrawlAnalysisServiceTests`:**
  - `ScheduleAsync` returns true (also for an existing run) or false (empty selection);
  - the snapshot is taken only after the analyses finished, before Done and before the crawl report;
  - it is still taken on give-up, before the report.
