# DG-ON-013 Flow 1 — Audit History, Snapshots, Comparison, Issue Lifecycle (backend notes)

## What exists
- **Snapshot**: `seo_audit_snapshots` (V044) is now used. `AuditSnapshotService` is called from `CrawlExecutionService` right after the regression comparison, only for `Completed` jobs (failed/cancelled never snapshot; no partial snapshots). One snapshot per crawl job (unique `crawl_job_id`), created together with a copy of the job's findings in `seo_audit_snapshot_issues` (`seo_findings` is overwritten per fingerprint, so history must be copied). Both tables are immutable (V047 INSTEAD OF triggers).
- **Lifecycle**: `IssueLifecycleEngine` (pure) classifies by finding fingerprint: New, Persistent, Resolved, Regressed (a Resolved issue that reappears). State in `seo_issue_lifecycle_state`; every transition (and every review-status change, with the actor) is appended to `seo_issue_lifecycle_events`. An absent issue is only marked Resolved when its page was not skipped/failed in that crawl.
- **Review status** (`None/InReview/Accepted/Ignored`) lives on the lifecycle state, independent of the classification. The engine never changes it; a reappearing issue keeps its prior decision and shows as Regressed.
- **Comparison**: `SnapshotComparer` (pure) compares any two snapshots of one website by fingerprint, discloses rule-set version differences, marks missing history as `Partial`, and adds score, category and page-level differences. Results are stored once per `(organization, from, to)` in `seo_audit_snapshot_comparisons`. The older `crawl_comparisons` (sequential, per job) is untouched.
- **Routes** (website-scoped per DG-ON-012-NOTES; `/on-page-seo/...` in the story maps to `websites/{websiteId}/...`): `audit-monitoring/overview`, `audit-history` (+ `/{snapshotId}`, `/issues`, `/pages`, `/recommendations`, `POST /compare`, `/comparisons`, `/comparisons/{id}`), `issues/lifecycle`, `issues/{findingId}/history`, `PATCH issues/{findingId}/review-status`. Writes need `OrgMember`.

## Assumptions (open questions from the analysis, defaulted)
- Severity: Error→High, Warning→Medium, Info→Low; Critical is always 0 until defined.
- Category/overall scores are NULL (no scoring formula exists yet); score differences are returned only when both snapshots have them.
- Snapshot type is `Scheduled` when the job has a schedule, else `Manual`; `Reaudit` is never produced for crawl audits.
- Review statuses are stored on the lifecycle state only; they are not mirrored into `fix_review_marks`/`fix_audit_events` (their action sets do not cover Accepted/Ignored).
- Regressed in a comparison = absent from the older snapshot, present in the newer, and seen in a snapshot older than the "from" one.
- No backfill: audits completed before V047 have no snapshot (their findings were overwritten, so issue-level history cannot be rebuilt).
- Snapshot "audit logs where authorized" are returned as the audit's lifecycle transitions (`activity`) to any authorized org member; no separate role gate.
- Snapshot creation is best-effort and idempotent; a failure is logged and not retried automatically.

# Flow 2 — Scheduling, Notifications, Retention and Cleanup

## What exists
- **Schedules**: `crawl_schedules` is reused (one per website, V048 adds timezone, day/time, page scope, owner, status, last-run outcome). `ScheduleCalculator` computes the timezone-aware next run (Daily/Weekly only). `CrawlSchedulerService` still executes them: a missed schedule runs once then jumps to the next future slot; unverified/plan-blocked runs are recorded as Skipped and advance; a failed attempt keeps `next_run_at` (retried next tick) and the schedule disables itself after 5 consecutive failures. `selected` page scope runs with seed URLs only. Daily needs the `crawl_frequency_daily` plan feature (seeded: off on Free).
- **Routes** (website-scoped): `GET audit-schedules` (org-wide), `GET/POST websites/{id}/audit-schedules`, `GET/PUT/DELETE .../{scheduleId}` (DELETE archives), `PATCH .../{scheduleId}/status`, `GET .../{scheduleId}/executions`. Writes need OrgMember.
- **Notifications**: `AuditNotificationService` reuses `notification_preferences` (new columns), `report_deliveries` (dedupe key `{event}:{jobId}`, status) and `IEmailSender`. Called from `CrawlExecutionService` (finished/failed) and the scheduler (scheduled run). Failure and scheduled-run notices go to administrators only; everything else follows each member's own preference. Failed deliveries are retried (3 attempts total) by `AuditMaintenanceWorker`. Routes: `GET/PUT audit-notifications/preferences` (caller's own), `GET audit-notifications/history` (OrgAdmin). In-app channel is stored as a preference only; there is no inbox yet.
- **Retention**: `seo_audit_retention_policies` (org-wide or per website), append-only `seo_audit_retention_policy_events`, `seo_audit_cleanup_runs`, plan limit `audit_retention_days` (30/90/365/730 on Free/Starter/Pro/Agency, product values to confirm). Routes (OrgAdmin): `GET/PUT audit-retention[?websiteId]`, `GET audit-retention/cleanup-status`, `GET audit-retention/cleanup-history`.
- **Cleanup** (`AuditRetentionService.RunCleanupAsync`, driven by `AuditMaintenanceWorker`): (1) delete expired comparisons, (2) archive old snapshots via `seo_audit_snapshot_archives` (snapshots, their issue copy and lifecycle history are never updated or deleted; archived snapshots disappear from history/overview), (3) purge page-level data of old finished audits. Never touched: running/pending jobs, the website's latest completed audit, its newest snapshot and newest comparison, pages with performance fix plans/history/comparisons or page recommendations. Page dependents are deleted in foreign-key order discovered from `sys.foreign_keys` at run time, in one transaction per batch. One run per policy and day (`UX_seo_audit_cleanup_runs_key`); a Failed run is retried up to 3 times; re-running finds nothing left.

## Configuration / rollout
- `Audit:Maintenance:Enabled` (default true) hosts the worker; `Audit:Maintenance:CleanupEnabled` (default **false**) turns cleanup on. Keep it off until validated in staging: check `GET audit-retention/cleanup-status` eligible counts (dry run) first.
- Rollback: set `CleanupEnabled=false` (and/or disable the policy's auto cleanup). Archived snapshots can be restored by deleting their row in `seo_audit_snapshot_archives`. Purged page data and deleted comparisons cannot be restored. V048 is additive.

## Assumptions
- One schedule per website; no Monthly; scheduled runs do not consume `monthly_scans`; default retention when no policy exists = plan limit capped at 365 days with auto cleanup off.
- Retention minimums: snapshots/comparisons 30 days, page data 7 days; page data cannot outlive snapshots.
- `crawl_pages` deletes also remove the page rows referenced by older snapshots' page lists (snapshot issue copies remain).
