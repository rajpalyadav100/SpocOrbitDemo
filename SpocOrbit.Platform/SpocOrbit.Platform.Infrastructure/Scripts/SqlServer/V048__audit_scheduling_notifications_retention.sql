/* ============================================================
   DG-ON-013 Flow 2 - Recurring audits, audit notifications, retention and cleanup (SQL Server)

   Forward-only, additive and idempotent. Applied scripts (V008, V016, V044, V047) are NOT edited.
   - crawl_schedules: timezone, day/time, page scope, owner, status and last-run outcome columns (one schedule per website is kept).
   - notification_preferences: per-event and per-channel audit toggles (same table, no new settings model).
   - Retention: policy, append-only policy change log, cleanup run history, and a snapshot archive side table
     (snapshots stay immutable - archiving never updates or deletes them).
   - plan_features: crawl_frequency_daily and audit_retention_days (product values to confirm; NOT MATCHED only).
   ============================================================ */

SET NOCOUNT ON;
GO

/* 1. Schedule configuration and last-run outcome. */

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'name') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD name NVARCHAR(150) NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'timezone') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD timezone NVARCHAR(100) NOT NULL CONSTRAINT DF_crawl_schedules_timezone DEFAULT N'UTC';
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'day_of_week') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD day_of_week INT NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'time_of_day') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD time_of_day TIME(0) NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'page_scope') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD page_scope NVARCHAR(20) NOT NULL CONSTRAINT DF_crawl_schedules_page_scope DEFAULT N'All';
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'selected_pages_json') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD selected_pages_json NVARCHAR(MAX) NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'created_by') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD created_by UNIQUEIDENTIFIER NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'status') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD status NVARCHAR(20) NOT NULL CONSTRAINT DF_crawl_schedules_status DEFAULT N'Active';
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'last_run_status') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD last_run_status NVARCHAR(30) NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'last_error') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD last_error NVARCHAR(1000) NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'last_job_id') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD last_job_id UNIQUEIDENTIFIER NULL;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'consecutive_failures') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD consecutive_failures INT NOT NULL CONSTRAINT DF_crawl_schedules_failures DEFAULT 0;
GO

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_crawl_schedules_status')
    ALTER TABLE dbo.crawl_schedules ADD CONSTRAINT CK_crawl_schedules_status CHECK (status IN (N'Active', N'Disabled', N'Archived'));
GO

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_crawl_schedules_page_scope')
    ALTER TABLE dbo.crawl_schedules ADD CONSTRAINT CK_crawl_schedules_page_scope CHECK (page_scope IN (N'All', N'Selected'));
GO

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_crawl_schedules_day_of_week')
    ALTER TABLE dbo.crawl_schedules ADD CONSTRAINT CK_crawl_schedules_day_of_week CHECK (day_of_week IS NULL OR day_of_week BETWEEN 0 AND 6);
GO

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_crawl_schedules_selected_json')
    ALTER TABLE dbo.crawl_schedules ADD CONSTRAINT CK_crawl_schedules_selected_json CHECK (selected_pages_json IS NULL OR ISJSON(selected_pages_json) = 1);
GO

/* Schedules that were disabled before this migration keep that state in the new status column. */
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
    UPDATE dbo.crawl_schedules SET status = N'Disabled' WHERE enabled = 0 AND status = N'Active';
GO

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_crawl_schedules_org_status' AND object_id = OBJECT_ID(N'dbo.crawl_schedules'))
    CREATE NONCLUSTERED INDEX IX_crawl_schedules_org_status ON dbo.crawl_schedules(organization_id, status, next_run_at);
GO

IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_crawl_jobs_schedule' AND object_id = OBJECT_ID(N'dbo.crawl_jobs'))
    CREATE NONCLUSTERED INDEX IX_crawl_jobs_schedule ON dbo.crawl_jobs(schedule_id, requested_at DESC) WHERE schedule_id IS NOT NULL;
GO

/* 2. Audit notification preferences (same table as the DG-MON-002 preferences; defaults on except the scheduled-run notice). */

IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'email_enabled') IS NULL
    ALTER TABLE dbo.notification_preferences ADD email_enabled BIT NOT NULL CONSTRAINT DF_notification_prefs_email DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'in_app_enabled') IS NULL
    ALTER TABLE dbo.notification_preferences ADD in_app_enabled BIT NOT NULL CONSTRAINT DF_notification_prefs_in_app DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'audit_completed') IS NULL
    ALTER TABLE dbo.notification_preferences ADD audit_completed BIT NOT NULL CONSTRAINT DF_notification_prefs_completed DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'audit_partial') IS NULL
    ALTER TABLE dbo.notification_preferences ADD audit_partial BIT NOT NULL CONSTRAINT DF_notification_prefs_partial DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'audit_failed') IS NULL
    ALTER TABLE dbo.notification_preferences ADD audit_failed BIT NOT NULL CONSTRAINT DF_notification_prefs_failed DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'new_issues') IS NULL
    ALTER TABLE dbo.notification_preferences ADD new_issues BIT NOT NULL CONSTRAINT DF_notification_prefs_new DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'resolved_issues') IS NULL
    ALTER TABLE dbo.notification_preferences ADD resolved_issues BIT NOT NULL CONSTRAINT DF_notification_prefs_resolved DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'regressed_issues') IS NULL
    ALTER TABLE dbo.notification_preferences ADD regressed_issues BIT NOT NULL CONSTRAINT DF_notification_prefs_regressed DEFAULT 1;
IF OBJECT_ID(N'dbo.notification_preferences', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.notification_preferences', N'scheduled_run') IS NULL
    ALTER TABLE dbo.notification_preferences ADD scheduled_run BIT NOT NULL CONSTRAINT DF_notification_prefs_scheduled DEFAULT 0;
GO

IF OBJECT_ID(N'dbo.report_deliveries', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_report_deliveries_history' AND object_id = OBJECT_ID(N'dbo.report_deliveries'))
    CREATE NONCLUSTERED INDEX IX_report_deliveries_history ON dbo.report_deliveries(organization_id, website_id, created_at DESC);
GO

/* 3. Retention policy (organization-wide when website_id is NULL, otherwise a per-website override). */

IF OBJECT_ID(N'dbo.seo_audit_retention_policies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_retention_policies
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_seo_audit_retention_policies PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NULL CONSTRAINT FK_seo_audit_retention_policies_website REFERENCES dbo.websites(id),
        snapshot_retention_days INT NOT NULL,
        page_data_retention_days INT NOT NULL,
        comparison_retention_days INT NOT NULL,
        auto_cleanup_enabled BIT NOT NULL CONSTRAINT DF_seo_audit_retention_policies_auto DEFAULT 0,
        created_by UNIQUEIDENTIFIER NULL,
        updated_by UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_retention_policies_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_retention_policies_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_audit_retention_policies_days CHECK
            (snapshot_retention_days > 0 AND page_data_retention_days > 0 AND comparison_retention_days > 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_audit_retention_policies', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_audit_retention_policies_org' AND object_id = OBJECT_ID(N'dbo.seo_audit_retention_policies'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_audit_retention_policies_org ON dbo.seo_audit_retention_policies(organization_id) WHERE website_id IS NULL;
GO

IF OBJECT_ID(N'dbo.seo_audit_retention_policies', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_audit_retention_policies_website' AND object_id = OBJECT_ID(N'dbo.seo_audit_retention_policies'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_audit_retention_policies_website ON dbo.seo_audit_retention_policies(organization_id, website_id) WHERE website_id IS NOT NULL;
GO

/* 3b. Append-only log of policy changes. */

IF OBJECT_ID(N'dbo.seo_audit_retention_policy_events', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_retention_policy_events
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_seo_audit_retention_policy_events PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NULL,
        policy_id UNIQUEIDENTIFIER NOT NULL,
        action NVARCHAR(20) NOT NULL,
        previous_json NVARCHAR(MAX) NULL,
        new_json NVARCHAR(MAX) NOT NULL,
        actor_user_id UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_retention_policy_events_created DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_audit_retention_policy_events_action CHECK (action IN (N'Created', N'Updated')),
        CONSTRAINT CK_seo_audit_retention_policy_events_json CHECK ((previous_json IS NULL OR ISJSON(previous_json) = 1) AND ISJSON(new_json) = 1)
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_audit_retention_policy_events', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_audit_retention_policy_events_org' AND object_id = OBJECT_ID(N'dbo.seo_audit_retention_policy_events'))
    CREATE NONCLUSTERED INDEX IX_seo_audit_retention_policy_events_org ON dbo.seo_audit_retention_policy_events(organization_id, created_at DESC);
GO

IF OBJECT_ID(N'dbo.trg_seo_audit_retention_policy_events_append_only', N'TR') IS NULL
EXEC(N'CREATE TRIGGER dbo.trg_seo_audit_retention_policy_events_append_only ON dbo.seo_audit_retention_policy_events
       INSTEAD OF UPDATE, DELETE
       AS
       BEGIN
           SET NOCOUNT ON;
           THROW 51004, N''seo_audit_retention_policy_events is append-only.'', 1;
       END');
GO

/* 4. Cleanup run history; (organization_id, idempotency_key) makes a run claim atomic and a re-run a no-op. */

IF OBJECT_ID(N'dbo.seo_audit_cleanup_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_cleanup_runs
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_seo_audit_cleanup_runs PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NULL,
        idempotency_key NVARCHAR(120) NOT NULL,
        status NVARCHAR(20) NOT NULL,
        attempt_count INT NOT NULL CONSTRAINT DF_seo_audit_cleanup_runs_attempts DEFAULT 1,
        started_at DATETIMEOFFSET NOT NULL,
        completed_at DATETIMEOFFSET NULL,
        page_data_pages_purged INT NOT NULL CONSTRAINT DF_seo_audit_cleanup_runs_pages DEFAULT 0,
        comparisons_deleted INT NOT NULL CONSTRAINT DF_seo_audit_cleanup_runs_comparisons DEFAULT 0,
        snapshots_archived INT NOT NULL CONSTRAINT DF_seo_audit_cleanup_runs_snapshots DEFAULT 0,
        error NVARCHAR(1000) NULL,
        created_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_cleanup_runs_created DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_audit_cleanup_runs_status CHECK (status IN (N'Running', N'Completed', N'Failed'))
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_audit_cleanup_runs', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_audit_cleanup_runs_key' AND object_id = OBJECT_ID(N'dbo.seo_audit_cleanup_runs'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_audit_cleanup_runs_key ON dbo.seo_audit_cleanup_runs(organization_id, idempotency_key);
GO

IF OBJECT_ID(N'dbo.seo_audit_cleanup_runs', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_audit_cleanup_runs_org' AND object_id = OBJECT_ID(N'dbo.seo_audit_cleanup_runs'))
    CREATE NONCLUSTERED INDEX IX_seo_audit_cleanup_runs_org ON dbo.seo_audit_cleanup_runs(organization_id, started_at DESC);
GO

/* 5. Snapshot archive: archiving a snapshot is a row here; the immutable snapshot and its issue copy are never touched. */

IF OBJECT_ID(N'dbo.seo_audit_snapshot_archives', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_snapshot_archives
    (
        snapshot_id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_audit_snapshot_archives PRIMARY KEY
            CONSTRAINT FK_seo_audit_snapshot_archives_snapshot REFERENCES dbo.seo_audit_snapshots(id),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        archived_at DATETIMEOFFSET NOT NULL,
        cleanup_run_id UNIQUEIDENTIFIER NULL
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_audit_snapshot_archives', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_audit_snapshot_archives_website' AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshot_archives'))
    CREATE NONCLUSTERED INDEX IX_seo_audit_snapshot_archives_website ON dbo.seo_audit_snapshot_archives(organization_id, website_id);
GO

/* 6. Plan features. Values are product assumptions to confirm; an existing row is never overwritten. */

MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'crawl_frequency_daily' AS feature_code,
           CAST(NULL AS BIGINT) AS numeric_limit,
           CAST(CASE p.code WHEN 0 THEN 0 ELSE 1 END AS BIT) AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
GO

MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'audit_retention_days' AS feature_code,
           CAST(CASE p.code WHEN 0 THEN 30 WHEN 1 THEN 90 WHEN 2 THEN 365 ELSE 730 END AS BIGINT) AS numeric_limit,
           CAST(1 AS BIT) AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
GO
