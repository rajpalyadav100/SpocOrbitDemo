-- DG-MON-002: Weekly Report & Notifications. (SQL Server port of V016)
-- Builds directly on DG-MON-001's comparison data.
-- Cascade note: website_id / user_id keep ON DELETE CASCADE; organization_id, comparison_id and
-- weekly_report_id (were SET NULL) carry no referential action because SQL Server rejects multiple
-- cascade paths.

-- Severity wasn't captured on comparison items before -- needed to decide whether New/Regressed
-- items are "critical" (Error) without re-joining back to seo_findings/a11y_findings at alert time.
IF COL_LENGTH(N'dbo.crawl_comparison_items', N'severity') IS NULL
ALTER TABLE dbo.crawl_comparison_items ADD severity INT NOT NULL CONSTRAINT df_crawl_comparison_items_severity DEFAULT 0;

IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NULL
CREATE TABLE dbo.notification_preferences (
    id                       UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id          UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id) ON DELETE CASCADE,
    user_id                  UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id) ON DELETE CASCADE,
    weekly_report_enabled    BIT               NOT NULL DEFAULT 1,
    critical_alerts_enabled  BIT               NOT NULL DEFAULT 1,
    created_at               DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at               DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_notification_prefs_org_user' AND object_id = OBJECT_ID(N'dbo.notification_preferences'))
CREATE UNIQUE INDEX ux_notification_prefs_org_user ON dbo.notification_preferences (organization_id, user_id);

IF OBJECT_ID(N'dbo.weekly_reports', N'U') IS NULL
CREATE TABLE dbo.weekly_reports (
    id                  UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id     UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id          UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    comparison_id       UNIQUEIDENTIFIER  NULL REFERENCES dbo.crawl_comparisons (id),
    period_start        DATETIMEOFFSET(7) NOT NULL,
    period_end          DATETIMEOFFSET(7) NOT NULL,
    new_count           INT               NOT NULL DEFAULT 0,
    resolved_count      INT               NOT NULL DEFAULT 0,
    regressed_count     INT               NOT NULL DEFAULT 0,
    unchanged_count     INT               NOT NULL DEFAULT 0,
    has_critical_issues BIT               NOT NULL DEFAULT 0,
    summary             NVARCHAR(MAX)     NOT NULL,
    generated_at        DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_weekly_reports_website' AND object_id = OBJECT_ID(N'dbo.weekly_reports'))
CREATE INDEX ix_weekly_reports_website ON dbo.weekly_reports (website_id, generated_at DESC);

-- The duplicate-notification-protection mechanism: one row per (recipient, notification, trigger).
-- dedup_key is e.g. "Weekly:{weeklyReportId}" or "CriticalAlert:{comparisonId}" -- a second attempt to
-- send the exact same notification to the exact same user hits the unique index and is a no-op.
IF OBJECT_ID(N'dbo.report_deliveries', N'U') IS NULL
CREATE TABLE dbo.report_deliveries (
    id                   UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id           UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    user_id              UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id) ON DELETE CASCADE,
    report_type          NVARCHAR(50)      NOT NULL,   -- "Weekly" | "CriticalAlert"
    dedup_key            NVARCHAR(300)     NOT NULL,
    weekly_report_id     UNIQUEIDENTIFIER  NULL REFERENCES dbo.weekly_reports (id),
    comparison_id        UNIQUEIDENTIFIER  NULL REFERENCES dbo.crawl_comparisons (id),
    status               INT               NOT NULL DEFAULT 0,  -- ReportDeliveryStatus: Pending=0, Sent=1, Failed=2
    provider_message_id  NVARCHAR(200)     NULL,
    error                NVARCHAR(MAX)     NULL,
    attempt_count        INT               NOT NULL DEFAULT 0,
    sent_at              DATETIMEOFFSET(7) NULL,
    created_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_report_deliveries_dedup' AND object_id = OBJECT_ID(N'dbo.report_deliveries'))
CREATE UNIQUE INDEX ux_report_deliveries_dedup ON dbo.report_deliveries (organization_id, website_id, user_id, dedup_key);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_report_deliveries_status' AND object_id = OBJECT_ID(N'dbo.report_deliveries'))
CREATE INDEX ix_report_deliveries_status ON dbo.report_deliveries (status) WHERE status IN (0, 2);
