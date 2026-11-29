# DG-OFF-011 — BE notes

Backlink monitoring alerts on top of DG-OFF-003. Routes: `/api/v1/websites/{websiteId}/off-page/monitoring/...` (OrgMember reads and everyday alert actions; OrgAdmin assign, reopen, run, settings, rules).

## Story vs repo (decisions taken)
- Repo is MediatR + Dapper + embedded T-SQL, not EF Core/MVC. No EF migration was added.
- Schedule and runs reuse DG-OFF-003 (`off_page_backlink_monitoring`, `off_page_backlink_runs` kind `monitoring`, executed by `BacklinkRunnerWorker`), not `crawl_schedules`/`crawl_jobs`. No new scheduler, run table or crawler job.
- DG-OFF-010 does not exist: no campaign-linked integration.
- Alerts table is V073 (not edited). `V075__backlink_alerts_reconcile.sql` (V074 belongs to DG-OFF-012) adds: `NewBacklinkDetected` to the alert-type CHECK, the `backlink_id` FK, `off_page_backlink_alert_rules` (per website) and `off_page_backlink_alert_prefs` (per website and user). Existing `notification_preferences` is org/user level and cannot hold website/severity settings; delivery status/history stay in `report_deliveries`.
- Lifecycle audit reuses `off_page_audit_events` (event type + `alert:<id>` reference, no URLs). There is no alert event table. The activity endpoint filters the newest 500 website events by that reference.
- In-app channel: the alerts list is the feed (no in-app notification store exists).

## Added
- Domain `BacklinkAlertValues` (types, severities, statuses, transition table, audit events); `ReportDeliveryType.BacklinkAlert`.
- Pure `BacklinkAlertDetector` (maps committed DG-OFF-003 history events and observed values; deterministic fingerprint without timestamps).
- Services: `BacklinkAlertGenerationService` (best-effort, never throws), `BacklinkAlertNotifier` (report_deliveries + IEmailSender, failures swallowed), `BacklinkAlertService`, `BacklinkMonitoringService`; Dapper `BacklinkAlertRepository` / `BacklinkAlertSettingsRepository`.
- Hooks (optional ctor parameter, so DG-OFF-003/005 behaviour is unchanged when absent): `BacklinkExecutionService.ApplyAsync` after a committed check, monitoring run failure, and `BacklinkQualityExecutionService` after a score save with a different score under the same rule set.
- `BacklinkAlertWorker` (`OffPage:Backlinks:Alerts:Runner:Enabled`, 60 s): atomically re-opens expired snoozes and notifies.
- 12 commands, 12 queries, `OffPageBacklinkMonitoringController`. Backlink detail, changes, website history and settings reuse the DG-OFF-003 requests.

## Rules
- Lost alert only from DG-OFF-003's confirmed `lost` event (LostConfirmations); timeout/robots/blocked produce `VerificationFailed` (Low), never lost.
- Active dedupe: UPDATE-then-INSERT on the V073 filtered unique index; a lost race retries the UPDATE. Only a newly created alert notifies. Resolved/dismissed alerts keep their evidence; a recurrence creates a new row.
- Transitions are validated server-side and written as one guarded UPDATE (legal source status + optional row version, base64 `rowVersion` token). Resolve needs a note. On an assigned alert, resolve/dismiss need the assignee or an admin; reopen is admin only; snooze must be future and within 90 days.
- Bulk supports acknowledge, snooze and dismiss only (max 100); each alert succeeds or fails on its own.
- Metrics (scope: website + period, default 30 days): new/lost/changed are alerts first detected in the period; retention % = 100 x (1 - distinct lost backlinks / active backlinks in the first daily snapshot of the period), null without a snapshot; unavailable values are null, never zero.

## Assumptions / not done
- Noindex change and "suspicious change" are not detected: DG-OFF-003 stores no robots/noindex evidence for the source page. The types exist for later use.
- Retry/grace is the existing DG-OFF-003 `LostConfirmations`; it is not per-website configurable.
- Quiet hours, digest delivery and organization-level notification policy are not supported (no existing model); email only, honouring per-user website preferences and the website minimum severity.
- No retention/purge of alert evidence was added (no retention policy exists for alerts).
- Frontend contract files (`devgrowth-web/src/types`, `src/api`) were not added; the UI is a separate story.
- Nothing was built or run (per instruction): compile and run `dotnet test` before merging. Existing fakes were extended minimally (`FakeBacklinks.Snapshots`, `EnqueueMonitoringChecksAsync` returns 0, `FakeBacklinkRuns.ListAsync` filters kind/status).
