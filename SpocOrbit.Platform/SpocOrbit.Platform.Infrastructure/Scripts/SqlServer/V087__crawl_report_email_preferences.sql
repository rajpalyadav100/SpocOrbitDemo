-- DG-ON-018: crawl completion email report preferences. Additive, idempotent, one batch.
-- Reuses the per-member notification_preferences row (no new settings or recipients table). Both toggles default to OFF so
-- no member is silently subscribed; partial / failed / plan-limit reports reuse audit_partial, audit_failed and crawl_limit_reached.
--   report_on_scheduled_completion  email the crawl report after a scheduled crawl reaches a final state.
--   report_on_manual_completion     email the crawl report after a manual (Run Crawl Now / API) crawl reaches a final state.
-- Deliveries, dedupe ('CrawlReport:{crawlJobId}') and retries reuse dbo.report_deliveries.

IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'report_on_scheduled_completion') IS NULL
ALTER TABLE dbo.notification_preferences ADD report_on_scheduled_completion BIT NOT NULL
    CONSTRAINT DF_notification_prefs_report_scheduled DEFAULT 0;

IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'report_on_manual_completion') IS NULL
ALTER TABLE dbo.notification_preferences ADD report_on_manual_completion BIT NOT NULL
    CONSTRAINT DF_notification_prefs_report_manual DEFAULT 0;
