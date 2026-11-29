-- DG-ON-017: On-Page SEO crawl settings & auto-run configuration. Additive, idempotent, one batch.
-- Reuses seo_audit_configurations (one per website) and crawl_schedules; only the settings the existing model cannot store are added.
-- seo_audit_configurations:
--   crawl_source_mode     WebsiteUrl | XmlSitemap | ExistingUrls; NULL = derived from the existing discover_* flags.
--   sitemap_url           optional sitemap for XmlSitemap mode (NULL = robots.txt / default sitemap discovery).
--   include/exclude_patterns_json  JSON arrays of URL patterns ("*" glob or substring), applied before a fetch slot is used.
--   skip_unchanged_pages  skip expensive page-level analyses (Page Performance) for pages whose content hash did not change.
--   retry_failed_pages / max_page_retries  per-website retry of transient fetch failures (bounded by the server maximum).
--   updated_by            last user who saved the settings.
-- notification_preferences.crawl_limit_reached: per-user toggle for the "crawl stopped at the plan page limit" notice.
-- crawl_settings_events: append-only history of settings changes and Run Crawl Now requests (no generic audit table exists).

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'crawl_source_mode') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD crawl_source_mode NVARCHAR(20) NULL;

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'sitemap_url') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD sitemap_url NVARCHAR(2048) NULL;

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'include_patterns_json') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD include_patterns_json NVARCHAR(4000) NULL;

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'exclude_patterns_json') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD exclude_patterns_json NVARCHAR(4000) NULL;

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'skip_unchanged_pages') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD skip_unchanged_pages BIT NOT NULL
    CONSTRAINT DF_seo_audit_configurations_skip_unchanged DEFAULT 0;

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'retry_failed_pages') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD retry_failed_pages BIT NOT NULL
    CONSTRAINT DF_seo_audit_configurations_retry_failed DEFAULT 1;

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'max_page_retries') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD max_page_retries TINYINT NULL;

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'updated_by') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD updated_by UNIQUEIDENTIFIER NULL;

IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'crawl_limit_reached') IS NULL
ALTER TABLE dbo.notification_preferences ADD crawl_limit_reached BIT NOT NULL
    CONSTRAINT DF_notification_prefs_limit_reached DEFAULT 1;

IF OBJECT_ID(N'dbo.crawl_settings_events', N'U') IS NULL
CREATE TABLE dbo.crawl_settings_events
(
    id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_crawl_settings_events PRIMARY KEY
                                      CONSTRAINT DF_crawl_settings_events_id DEFAULT NEWSEQUENTIALID(),
    organization_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_crawl_settings_events_org REFERENCES dbo.organizations (id),
    website_id      UNIQUEIDENTIFIER  NOT NULL,
    event_type      NVARCHAR(30)      NOT NULL,
    previous_json   NVARCHAR(MAX)     NULL,
    new_json        NVARCHAR(MAX)     NULL,
    crawl_job_id    UNIQUEIDENTIFIER  NULL,
    actor_user_id   UNIQUEIDENTIFIER  NULL,
    created_at      DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_crawl_settings_events_created DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT CK_crawl_settings_events_type CHECK (event_type IN
        (N'SettingsUpdated', N'ScheduleEnabled', N'ScheduleDisabled', N'RunNowRequested')),
    CONSTRAINT CK_crawl_settings_events_json CHECK
        ((previous_json IS NULL OR ISJSON(previous_json) = 1) AND (new_json IS NULL OR ISJSON(new_json) = 1))
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_crawl_settings_events_org_website' AND object_id = OBJECT_ID(N'dbo.crawl_settings_events'))
EXEC (N'CREATE INDEX IX_crawl_settings_events_org_website ON dbo.crawl_settings_events (organization_id, website_id, created_at DESC)');

IF OBJECT_ID(N'dbo.trg_crawl_settings_events_append_only', N'TR') IS NULL
EXEC (N'CREATE TRIGGER dbo.trg_crawl_settings_events_append_only ON dbo.crawl_settings_events
       INSTEAD OF UPDATE, DELETE
       AS
       BEGIN
           SET NOCOUNT ON;
           THROW 51017, N''crawl_settings_events is append-only.'', 1;
       END');
