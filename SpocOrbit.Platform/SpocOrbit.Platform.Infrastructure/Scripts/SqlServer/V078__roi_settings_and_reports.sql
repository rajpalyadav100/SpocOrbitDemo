/*
DG-OFF-012 - ROI attribution settings and report exports (forward-only, additive, idempotent; V074/V076 untouched).

  1. dbo.off_page_roi_settings  - one row per website: the attribution model whose events count toward ROI (row_version for optimistic concurrency).
  2. dbo.off_page_roi_reports   - generated report/export jobs and their file (CSV bytes), so a report can be downloaded later exactly as generated.

No credentials, tokens or personal data are stored. Organization/website consistency is enforced by the service layer.
*/

IF OBJECT_ID(N'dbo.off_page_roi_settings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_roi_settings
    (
        id                   UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_roi_settings PRIMARY KEY
            CONSTRAINT DF_off_page_roi_settings_id DEFAULT NEWSEQUENTIALID(),
        organization_id      UNIQUEIDENTIFIER NOT NULL,
        website_id           UNIQUEIDENTIFIER NOT NULL,
        attribution_model    NVARCHAR(40) NOT NULL CONSTRAINT DF_off_page_roi_settings_model DEFAULT N'LastTouch',
        updated_by_user_id   UNIQUEIDENTIFIER NULL,
        created_at           DATETIMEOFFSET(0) NOT NULL CONSTRAINT DF_off_page_roi_settings_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at           DATETIMEOFFSET(0) NOT NULL CONSTRAINT DF_off_page_roi_settings_updated DEFAULT SYSDATETIMEOFFSET(),
        row_version          ROWVERSION NOT NULL,
        CONSTRAINT FK_off_page_roi_settings_website FOREIGN KEY (website_id) REFERENCES dbo.websites(id),
        CONSTRAINT UQ_off_page_roi_settings_website UNIQUE (organization_id, website_id),
        CONSTRAINT CK_off_page_roi_settings_model CHECK (attribution_model IN
            (N'FirstTouch', N'LastTouch', N'Linear', N'TimeDecay', N'PositionBased', N'RuleBased', N'External', N'Unassigned'))
    );
END;

IF OBJECT_ID(N'dbo.off_page_roi_reports', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_roi_reports
    (
        id                    UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_roi_reports PRIMARY KEY
            CONSTRAINT DF_off_page_roi_reports_id DEFAULT NEWSEQUENTIALID(),
        organization_id       UNIQUEIDENTIFIER NOT NULL,
        website_id            UNIQUEIDENTIFIER NOT NULL,
        report_type           NVARCHAR(40) NOT NULL,
        format                NVARCHAR(10) NOT NULL,
        status                NVARCHAR(20) NOT NULL,
        filters_json          NVARCHAR(MAX) NULL,
        columns_json          NVARCHAR(MAX) NULL,
        file_name             NVARCHAR(200) NULL,
        content_type          NVARCHAR(100) NULL,
        content               VARBINARY(MAX) NULL,
        error_message         NVARCHAR(500) NULL,
        requested_by_user_id  UNIQUEIDENTIFIER NOT NULL,
        idempotency_key       NVARCHAR(100) NULL,
        created_at            DATETIMEOFFSET(0) NOT NULL CONSTRAINT DF_off_page_roi_reports_created DEFAULT SYSDATETIMEOFFSET(),
        completed_at          DATETIMEOFFSET(0) NULL,
        CONSTRAINT FK_off_page_roi_reports_website FOREIGN KEY (website_id) REFERENCES dbo.websites(id),
        CONSTRAINT CK_off_page_roi_reports_type CHECK (report_type IN
            (N'campaign_performance', N'referral_traffic', N'leads_conversions', N'costs', N'roi', N'attribution_summary')),
        CONSTRAINT CK_off_page_roi_reports_format CHECK (format IN (N'csv')),
        CONSTRAINT CK_off_page_roi_reports_status CHECK (status IN (N'queued', N'processing', N'success', N'failed')),
        CONSTRAINT CK_off_page_roi_reports_filters CHECK (filters_json IS NULL OR ISJSON(filters_json) = 1),
        CONSTRAINT CK_off_page_roi_reports_columns CHECK (columns_json IS NULL OR ISJSON(columns_json) = 1)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_roi_reports_website' AND object_id = OBJECT_ID(N'dbo.off_page_roi_reports'))
    CREATE INDEX IX_off_page_roi_reports_website ON dbo.off_page_roi_reports (organization_id, website_id, created_at DESC);

-- A retried request with the same Idempotency-Key returns the same report instead of creating a second one.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_roi_reports_idempotency' AND object_id = OBJECT_ID(N'dbo.off_page_roi_reports'))
    CREATE UNIQUE INDEX UX_off_page_roi_reports_idempotency ON dbo.off_page_roi_reports (organization_id, website_id, idempotency_key) WHERE idempotency_key IS NOT NULL;
