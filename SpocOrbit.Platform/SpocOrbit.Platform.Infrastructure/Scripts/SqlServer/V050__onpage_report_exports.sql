/*
 V050 - DG-ON-014 Flow 2: On-Page report export jobs, secure downloads and file retention.

 Flow 1 (V049) stores one generated file per report on the report row. Flow 2 needs several exports per report (a PDF and any CSV dataset),
 each with its own queue state, retry data, file and expiry, so this script only adds:
   1. dbo.onpage_report_exports        one row per export job: status (+ transition history), progress, retry/lease data, idempotency key,
                                       the generated file (size-capped varbinary), expiry, download counters, archive markers
   2. dbo.onpage_report_cleanup_runs   one row per organization and day for the export-file cleanup (idempotent claim, counts, error);
                                       seo_audit_cleanup_runs is not reused because its columns are audit-specific counts
   3. plan_features seed for onpage_report_exports_per_month
 Nothing existing is altered, dropped or deleted. Cleanup only ever NULLs file_bytes: export rows, reports and audit snapshots are kept.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.onpage_report_exports', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.onpage_report_exports
    (
        id                  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_onpage_report_exports PRIMARY KEY,
        organization_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_report_exports_org REFERENCES dbo.organizations (id),
        website_id          UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_report_exports_website REFERENCES dbo.websites (id),
        report_id           UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_report_exports_report REFERENCES dbo.onpage_reports (id),
        name                NVARCHAR(200)     NOT NULL,
        format              NVARCHAR(10)      NOT NULL,
        dataset             NVARCHAR(40)      NOT NULL,
        filters_json        NVARCHAR(MAX)     NOT NULL CONSTRAINT DF_onpage_report_exports_filters DEFAULT N'{}' CONSTRAINT CK_onpage_report_exports_filters CHECK (ISJSON(filters_json) = 1),
        status              NVARCHAR(20)      NOT NULL CONSTRAINT DF_onpage_report_exports_status DEFAULT N'Queued',
        progress_percent    INT               NOT NULL CONSTRAINT DF_onpage_report_exports_progress DEFAULT 0,
        status_history_json NVARCHAR(MAX)     NOT NULL CONSTRAINT DF_onpage_report_exports_history DEFAULT N'[]' CONSTRAINT CK_onpage_report_exports_history CHECK (ISJSON(status_history_json) = 1),
        idempotency_key     NVARCHAR(100)     NULL,
        requested_by        UNIQUEIDENTIFIER  NOT NULL,
        requested_at        DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_onpage_report_exports_requested DEFAULT SYSDATETIMEOFFSET(),
        started_at          DATETIMEOFFSET(7) NULL,
        completed_at        DATETIMEOFFSET(7) NULL,
        error               NVARCHAR(1000)    NULL,
        error_kind          NVARCHAR(20)      NULL,
        attempt_count       INT               NOT NULL CONSTRAINT DF_onpage_report_exports_attempts DEFAULT 0,
        lease_expires_at    DATETIMEOFFSET(7) NULL,
        not_before          DATETIMEOFFSET(7) NULL,
        file_name           NVARCHAR(200)     NULL,
        content_type        NVARCHAR(100)     NULL,
        size_bytes          BIGINT            NULL,
        checksum            NVARCHAR(64)      NULL,
        file_bytes          VARBINARY(MAX)    NULL,
        expires_at          DATETIMEOFFSET(7) NULL,
        file_deleted_at     DATETIMEOFFSET(7) NULL,
        archived_at         DATETIMEOFFSET(7) NULL,
        last_downloaded_at  DATETIMEOFFSET(7) NULL,
        download_count      INT               NOT NULL CONSTRAINT DF_onpage_report_exports_downloads DEFAULT 0,
        created_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_onpage_report_exports_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_onpage_report_exports_updated DEFAULT SYSDATETIMEOFFSET()
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onpage_report_exports_history' AND object_id = OBJECT_ID(N'dbo.onpage_report_exports'))
    CREATE INDEX IX_onpage_report_exports_history ON dbo.onpage_report_exports (organization_id, requested_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onpage_report_exports_report' AND object_id = OBJECT_ID(N'dbo.onpage_report_exports'))
    CREATE INDEX IX_onpage_report_exports_report ON dbo.onpage_report_exports (report_id);

-- Idempotent creation: one export per requester and key (NULL keys are exempt).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_onpage_report_exports_idempotency' AND object_id = OBJECT_ID(N'dbo.onpage_report_exports'))
    CREATE UNIQUE INDEX ux_onpage_report_exports_idempotency ON dbo.onpage_report_exports (organization_id, requested_by, idempotency_key) WHERE idempotency_key IS NOT NULL;

-- No duplicate active request: at most one Queued/Processing/Finalizing export per report, format and dataset.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_onpage_report_exports_active' AND object_id = OBJECT_ID(N'dbo.onpage_report_exports'))
    CREATE UNIQUE INDEX ux_onpage_report_exports_active ON dbo.onpage_report_exports (report_id, format, dataset) WHERE status IN (N'Queued', N'Processing', N'Finalizing');

-- Worker claim: only in-flight rows are scanned.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onpage_report_exports_claim' AND object_id = OBJECT_ID(N'dbo.onpage_report_exports'))
    CREATE INDEX IX_onpage_report_exports_claim ON dbo.onpage_report_exports (status, requested_at) WHERE status IN (N'Queued', N'Processing', N'Finalizing');

-- Retention: files that still have to be removed once expired.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_onpage_report_exports_expiry' AND object_id = OBJECT_ID(N'dbo.onpage_report_exports'))
    CREATE INDEX IX_onpage_report_exports_expiry ON dbo.onpage_report_exports (expires_at, organization_id) WHERE file_deleted_at IS NULL AND expires_at IS NOT NULL;

IF OBJECT_ID(N'dbo.onpage_report_cleanup_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.onpage_report_cleanup_runs
    (
        id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_onpage_report_cleanup_runs PRIMARY KEY,
        organization_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_onpage_report_cleanup_runs_org REFERENCES dbo.organizations (id),
        idempotency_key NVARCHAR(100)     NOT NULL,
        status          NVARCHAR(20)      NOT NULL CONSTRAINT DF_onpage_report_cleanup_runs_status DEFAULT N'Running',
        attempt_count   INT               NOT NULL CONSTRAINT DF_onpage_report_cleanup_runs_attempts DEFAULT 1,
        files_removed   INT               NOT NULL CONSTRAINT DF_onpage_report_cleanup_runs_files DEFAULT 0,
        bytes_freed     BIGINT            NOT NULL CONSTRAINT DF_onpage_report_cleanup_runs_bytes DEFAULT 0,
        error           NVARCHAR(500)     NULL,
        started_at      DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_onpage_report_cleanup_runs_started DEFAULT SYSDATETIMEOFFSET(),
        completed_at    DATETIMEOFFSET(7) NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_onpage_report_cleanup_runs_key' AND object_id = OBJECT_ID(N'dbo.onpage_report_cleanup_runs'))
    CREATE UNIQUE INDEX UX_onpage_report_cleanup_runs_key ON dbo.onpage_report_cleanup_runs (organization_id, idempotency_key);

-- Plan feature: onpage_report_exports_per_month (monthly export jobs). Limits are product assumptions to confirm (DG-ON-016 owns plan entitlements). NOT MATCHED only.
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'onpage_report_exports_per_month' AS feature_code,
           CAST(CASE p.code WHEN 0 THEN 20 WHEN 1 THEN 200 WHEN 2 THEN 1000 ELSE 5000 END AS BIGINT) AS numeric_limit,
           CAST(1 AS BIT) AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
