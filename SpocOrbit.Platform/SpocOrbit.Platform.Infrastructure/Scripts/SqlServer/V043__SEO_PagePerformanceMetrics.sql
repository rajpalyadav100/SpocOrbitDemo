/* ============================================================
   DG-ON-012 — Core Web Vitals
   Logical Entity: SEO_PagePerformanceMetrics
   Database: SQL Server
   Physical Table: dbo.seo_page_performance_metrics
   ============================================================ */

SET NOCOUNT ON;
GO

/* 1. Create table */

IF OBJECT_ID(N'dbo.seo_page_performance_metrics', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_page_performance_metrics
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_page_performance_metrics
            PRIMARY KEY DEFAULT NEWSEQUENTIALID(),

        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        crawl_job_id UNIQUEIDENTIFIER NULL,
        crawl_page_id UNIQUEIDENTIFIER NULL,

        page_url NVARCHAR(2048) NOT NULL,

        /* Lab or Field measurement */
        measurement_type NVARCHAR(20) NOT NULL,

        /* PageSpeed Insights, Lighthouse, CrUX, etc. */
        source NVARCHAR(100) NOT NULL,
        source_version NVARCHAR(50) NULL,

        /* Mobile, Desktop or Tablet */
        device_type NVARCHAR(20) NOT NULL,

        /* LCP, INP, CLS, FCP, TTFB, SI */
        metric_code NVARCHAR(20) NOT NULL,
        metric_name NVARCHAR(100) NOT NULL,

        metric_value DECIMAL(18, 4) NULL,
        metric_unit NVARCHAR(20) NOT NULL,

        /* Good, Needs Improvement, Poor, Unavailable */
        metric_rating NVARCHAR(30) NOT NULL
            CONSTRAINT DF_seo_page_performance_metrics_rating
            DEFAULT N'Unavailable',

        /* Measurement context */
        measured_at DATETIMEOFFSET NOT NULL,
        created_at DATETIMEOFFSET NOT NULL
            CONSTRAINT DF_seo_page_performance_metrics_created_at
            DEFAULT SYSDATETIMEOFFSET(),

        raw_data_json NVARCHAR(MAX) NULL,

        CONSTRAINT CK_seo_page_performance_metrics_measurement_type
            CHECK (measurement_type IN (N'Lab', N'Field')),

        CONSTRAINT CK_seo_page_performance_metrics_device_type
            CHECK (device_type IN (N'Mobile', N'Desktop', N'Tablet', N'Unknown')),

        CONSTRAINT CK_seo_page_performance_metrics_metric_code
            CHECK (metric_code IN
                (N'LCP', N'INP', N'CLS', N'FCP', N'TTFB', N'SI')),

        CONSTRAINT CK_seo_page_performance_metrics_rating
            CHECK (metric_rating IN
                (N'Good', N'Needs Improvement', N'Poor', N'Unavailable')),

        CONSTRAINT CK_seo_page_performance_metrics_raw_json
            CHECK (raw_data_json IS NULL OR ISJSON(raw_data_json) = 1)
    );
END;
GO

/* 2. Website foreign key */

IF NOT EXISTS
(
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_seo_page_performance_metrics_websites'
      AND parent_object_id =
          OBJECT_ID(N'dbo.seo_page_performance_metrics')
)
BEGIN
    ALTER TABLE dbo.seo_page_performance_metrics
    ADD CONSTRAINT FK_seo_page_performance_metrics_websites
        FOREIGN KEY (website_id)
        REFERENCES dbo.websites(id);
END;
GO

/* 3. Crawl job foreign key */

IF NOT EXISTS
(
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_seo_page_performance_metrics_crawl_jobs'
      AND parent_object_id =
          OBJECT_ID(N'dbo.seo_page_performance_metrics')
)
BEGIN
    ALTER TABLE dbo.seo_page_performance_metrics
    ADD CONSTRAINT FK_seo_page_performance_metrics_crawl_jobs
        FOREIGN KEY (crawl_job_id)
        REFERENCES dbo.crawl_jobs(id);
END;
GO

/* 4. Crawl page foreign key */

IF NOT EXISTS
(
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_seo_page_performance_metrics_crawl_pages'
      AND parent_object_id =
          OBJECT_ID(N'dbo.seo_page_performance_metrics')
)
BEGIN
    ALTER TABLE dbo.seo_page_performance_metrics
    ADD CONSTRAINT FK_seo_page_performance_metrics_crawl_pages
        FOREIGN KEY (crawl_page_id)
        REFERENCES dbo.crawl_pages(id);
END;
GO

/* 5. Website + measurement date index */

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_seo_page_performance_metrics_website_measured'
      AND object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics')
)
BEGIN
    CREATE NONCLUSTERED INDEX
        IX_seo_page_performance_metrics_website_measured
    ON dbo.seo_page_performance_metrics
    (
        website_id,
        measured_at DESC
    );
END;
GO

/* 6. Website + page + metric index */

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_seo_page_performance_metrics_page_metric'
      AND object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics')
)
BEGIN
    CREATE NONCLUSTERED INDEX
        IX_seo_page_performance_metrics_page_metric
    ON dbo.seo_page_performance_metrics
    (
        website_id,
        page_url,
        metric_code,
        measurement_type,
        device_type,
        measured_at DESC
    );
END;
GO

/* 7. Crawl job index */

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_seo_page_performance_metrics_crawl_job'
      AND object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics')
)
BEGIN
    CREATE NONCLUSTERED INDEX
        IX_seo_page_performance_metrics_crawl_job
    ON dbo.seo_page_performance_metrics
    (
        crawl_job_id
    )
    WHERE crawl_job_id IS NOT NULL;
END;
GO

/* 8. Organization + website index */

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_seo_page_performance_metrics_organization_website'
      AND object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics')
)
BEGIN
    CREATE NONCLUSTERED INDEX
        IX_seo_page_performance_metrics_organization_website
    ON dbo.seo_page_performance_metrics
    (
        organization_id,
        website_id
    );
END;
GO