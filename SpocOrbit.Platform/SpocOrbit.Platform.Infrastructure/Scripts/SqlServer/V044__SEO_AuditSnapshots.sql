/* ============================================================
   DG-ON-013 — Audit History
   Logical Entity: SEO_AuditSnapshots
   Database: SQL Server
   Physical Table: dbo.seo_audit_snapshots

   Reuse existing:
   dbo.websites
   dbo.crawl_jobs
   dbo.crawl_pages
   dbo.seo_findings
   dbo.crawl_comparisons
   dbo.weekly_reports

   Creates a snapshot only if an equivalent table does not exist.
   ============================================================ */

SET NOCOUNT ON;
GO

/* 1. Create Audit Snapshot Table */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_snapshots
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_audit_snapshots
            PRIMARY KEY DEFAULT NEWSEQUENTIALID(),

        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        crawl_job_id UNIQUEIDENTIFIER NOT NULL,

        snapshot_name NVARCHAR(250) NULL,
        snapshot_type NVARCHAR(50) NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_type
            DEFAULT N'Audit',

        audit_status NVARCHAR(30) NOT NULL,

        /* Audit summary */
        total_pages INT NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_total_pages DEFAULT 0,

        pages_crawled INT NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_pages_crawled DEFAULT 0,

        total_issues INT NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_total_issues DEFAULT 0,

        critical_issues INT NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_critical DEFAULT 0,

        high_issues INT NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_high DEFAULT 0,

        medium_issues INT NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_medium DEFAULT 0,

        low_issues INT NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_low DEFAULT 0,

        /* Optional audit scores */
        overall_score DECIMAL(5,2) NULL,
        technical_score DECIMAL(5,2) NULL,
        content_score DECIMAL(5,2) NULL,
        accessibility_score DECIMAL(5,2) NULL,
        performance_score DECIMAL(5,2) NULL,

        /* Snapshot data */
        summary_json NVARCHAR(MAX) NULL,
        metrics_json NVARCHAR(MAX) NULL,
        category_summary_json NVARCHAR(MAX) NULL,

        /* Audit context */
        audit_started_at DATETIMEOFFSET NULL,
        audit_completed_at DATETIMEOFFSET NULL,
        snapshot_created_at DATETIMEOFFSET NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_created_at
            DEFAULT SYSDATETIMEOFFSET(),

        created_by UNIQUEIDENTIFIER NULL,

        created_at DATETIMEOFFSET NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_created
            DEFAULT SYSDATETIMEOFFSET(),

        updated_at DATETIMEOFFSET NOT NULL
            CONSTRAINT DF_seo_audit_snapshots_updated
            DEFAULT SYSDATETIMEOFFSET(),

        CONSTRAINT CK_seo_audit_snapshots_status
            CHECK (audit_status IN
            (N'Queued', N'Running', N'Completed', N'Failed', N'Cancelled')),

        CONSTRAINT CK_seo_audit_snapshots_type
            CHECK (snapshot_type IN
            (N'Audit', N'Manual', N'Scheduled', N'Reaudit')),

        CONSTRAINT CK_seo_audit_snapshots_counts
            CHECK
            (
                total_pages >= 0
                AND pages_crawled >= 0
                AND total_issues >= 0
                AND critical_issues >= 0
                AND high_issues >= 0
                AND medium_issues >= 0
                AND low_issues >= 0
            ),

        CONSTRAINT CK_seo_audit_snapshots_scores
            CHECK
            (
                (overall_score IS NULL OR overall_score BETWEEN 0 AND 100)
                AND (technical_score IS NULL OR technical_score BETWEEN 0 AND 100)
                AND (content_score IS NULL OR content_score BETWEEN 0 AND 100)
                AND (accessibility_score IS NULL OR accessibility_score BETWEEN 0 AND 100)
                AND (performance_score IS NULL OR performance_score BETWEEN 0 AND 100)
            ),

        CONSTRAINT CK_seo_audit_snapshots_summary_json
            CHECK (summary_json IS NULL OR ISJSON(summary_json) = 1),

        CONSTRAINT CK_seo_audit_snapshots_metrics_json
            CHECK (metrics_json IS NULL OR ISJSON(metrics_json) = 1),

        CONSTRAINT CK_seo_audit_snapshots_category_json
            CHECK (category_summary_json IS NULL OR ISJSON(category_summary_json) = 1)
    );
END;
GO

/* 2. Website Foreign Key */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_seo_audit_snapshots_websites'
      AND parent_object_id = OBJECT_ID(N'dbo.seo_audit_snapshots')
)
BEGIN
    ALTER TABLE dbo.seo_audit_snapshots
    ADD CONSTRAINT FK_seo_audit_snapshots_websites
        FOREIGN KEY (website_id)
        REFERENCES dbo.websites(id);
END;
GO

/* 3. Crawl Job Foreign Key */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_seo_audit_snapshots_crawl_jobs'
      AND parent_object_id = OBJECT_ID(N'dbo.seo_audit_snapshots')
)
BEGIN
    ALTER TABLE dbo.seo_audit_snapshots
    ADD CONSTRAINT FK_seo_audit_snapshots_crawl_jobs
        FOREIGN KEY (crawl_job_id)
        REFERENCES dbo.crawl_jobs(id);
END;
GO

/* 4. One Snapshot Per Crawl Job */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UX_seo_audit_snapshots_crawl_job'
      AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshots')
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX
        UX_seo_audit_snapshots_crawl_job
    ON dbo.seo_audit_snapshots(crawl_job_id);
END;
GO

/* 5. Website Audit History Index */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_seo_audit_snapshots_website_created'
      AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshots')
)
BEGIN
    CREATE NONCLUSTERED INDEX
        IX_seo_audit_snapshots_website_created
    ON dbo.seo_audit_snapshots
    (
        organization_id,
        website_id,
        snapshot_created_at DESC
    )
    INCLUDE
    (
        crawl_job_id,
        audit_status,
        overall_score,
        total_issues
    );
END;
GO

/* 6. Audit Status Index */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_seo_audit_snapshots_status'
      AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshots')
)
BEGIN
    CREATE NONCLUSTERED INDEX
        IX_seo_audit_snapshots_status
    ON dbo.seo_audit_snapshots
    (
        organization_id,
        audit_status,
        snapshot_created_at DESC
    );
END;
GO

/* 7. Snapshot Type Index */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NOT NULL
AND NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_seo_audit_snapshots_type'
      AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshots')
)
BEGIN
    CREATE NONCLUSTERED INDEX
        IX_seo_audit_snapshots_type
    ON dbo.seo_audit_snapshots
    (
        website_id,
        snapshot_type,
        snapshot_created_at DESC
    );
END;
GO
