/*
 V049 - DG-ON-014 Flow 1: On-Page SEO report generation.

 The existing report tables (weekly_reports, report_deliveries; V016) only describe emailed weekly digests: they have no report type, configuration,
 generation status, file reference or idempotency key, so they cannot hold a generated report. This script only adds:
   1. dbo.onpage_reports     one row per requested report: configuration, selected sections, status (+ transition history), progress, error,
                             idempotency key and the generated file (size-capped varbinary) with retention expiry
   2. plan_features seed for onpage_reports_per_month (monthly report generations)
 audit_snapshot_id is the "audit run" the user picked (audit history id); crawl_job_id is the crawl behind it. Nothing existing is altered or dropped.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.onpage_reports', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.onpage_reports
    (
        id                  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_onpage_reports PRIMARY KEY,
        organization_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_reports_org REFERENCES dbo.organizations (id),
        website_id          UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_reports_website REFERENCES dbo.websites (id),
        audit_snapshot_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_reports_snapshot REFERENCES dbo.seo_audit_snapshots (id),
        crawl_job_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_reports_job REFERENCES dbo.crawl_jobs (id),
        name                NVARCHAR(150)     NOT NULL,
        report_type         NVARCHAR(40)      NOT NULL,
        export_format       NVARCHAR(10)      NOT NULL,
        config_json         NVARCHAR(MAX)     NOT NULL CONSTRAINT CK_onpage_reports_config CHECK (ISJSON(config_json) = 1),
        sections_json       NVARCHAR(MAX)     NOT NULL CONSTRAINT CK_onpage_reports_sections CHECK (ISJSON(sections_json) = 1),
        status              NVARCHAR(20)      NOT NULL CONSTRAINT DF_onpage_reports_status DEFAULT N'Queued',
        progress_percent    INT               NOT NULL CONSTRAINT DF_onpage_reports_progress DEFAULT 0,
        status_history_json NVARCHAR(MAX)     NOT NULL CONSTRAINT DF_onpage_reports_history DEFAULT N'[]' CONSTRAINT CK_onpage_reports_history CHECK (ISJSON(status_history_json) = 1),
        idempotency_key     NVARCHAR(100)     NULL,
        requested_by        UNIQUEIDENTIFIER  NOT NULL,
        requested_at        DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_onpage_reports_requested DEFAULT SYSDATETIMEOFFSET(),
        started_at          DATETIMEOFFSET(7) NULL,
        completed_at        DATETIMEOFFSET(7) NULL,
        error               NVARCHAR(1000)    NULL,
        attempt_count       INT               NOT NULL CONSTRAINT DF_onpage_reports_attempts DEFAULT 0,
        lease_expires_at    DATETIMEOFFSET(7) NULL,
        file_name           NVARCHAR(200)     NULL,
        content_type        NVARCHAR(100)     NULL,
        size_bytes          BIGINT            NULL,
        checksum            NVARCHAR(64)      NULL,
        file_bytes          VARBINARY(MAX)    NULL,
        expires_at          DATETIMEOFFSET(7) NULL,
        created_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_onpage_reports_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_onpage_reports_updated DEFAULT SYSDATETIMEOFFSET()
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onpage_reports_history' AND object_id = OBJECT_ID(N'dbo.onpage_reports'))
    CREATE INDEX IX_onpage_reports_history ON dbo.onpage_reports (organization_id, website_id, requested_at DESC);

-- Idempotent creation: one report per requester and key (NULL keys are exempt).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_onpage_reports_idempotency' AND object_id = OBJECT_ID(N'dbo.onpage_reports'))
    CREATE UNIQUE INDEX ux_onpage_reports_idempotency ON dbo.onpage_reports (organization_id, requested_by, idempotency_key) WHERE idempotency_key IS NOT NULL;

-- Worker claim: only Queued rows and Processing/Finalizing rows with an expired lease are ever scanned.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onpage_reports_claim' AND object_id = OBJECT_ID(N'dbo.onpage_reports'))
    CREATE INDEX IX_onpage_reports_claim ON dbo.onpage_reports (status, requested_at) WHERE status IN (N'Queued', N'Processing', N'Finalizing');

-- Plan feature: onpage_reports_per_month. Limits are product assumptions to confirm (DG-ON-016 owns plan entitlements). NOT MATCHED only: an existing row is never overwritten.
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'onpage_reports_per_month' AS feature_code,
           CAST(CASE p.code WHEN 0 THEN 5 WHEN 1 THEN 50 WHEN 2 THEN 250 ELSE 1000 END AS BIGINT) AS numeric_limit,
           CAST(1 AS BIT) AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
