/*
    DG-ON-008 — Sitemap Analysis
    SQL Server schema script
    Creates:
      dbo.seo_sitemap_audits
      dbo.seo_sitemap_urls

    Design notes:
      - Uses the existing dbo.websites and dbo.crawl_jobs entities.
      - One sitemap audit belongs to one website and one crawl/audit run.
      - Sitemap URL rows belong to one sitemap audit.
      - URL hashes are intended for URL de-duplication without indexing nvarchar(4096).
      - Idempotent by table/constraint/index name.
      - No cascading deletes.
    Review against the current database before applying.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.websites', N'U') IS NULL
        THROW 51000, 'Required table dbo.websites was not found.', 1;

    IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NULL
        THROW 51001, 'Required table dbo.crawl_jobs was not found.', 1;

    IF COL_LENGTH(N'dbo.websites', N'id') IS NULL
        THROW 51002, 'Required column dbo.websites.id was not found.', 1;

    IF COL_LENGTH(N'dbo.crawl_jobs', N'id') IS NULL
        THROW 51003, 'Required column dbo.crawl_jobs.id was not found.', 1;

    IF COL_LENGTH(N'dbo.crawl_jobs', N'website_id') IS NULL
        THROW 51004, 'Required column dbo.crawl_jobs.website_id was not found.', 1;

    /* ---------------------------------------------------------
       1. Sitemap audit header
       --------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.seo_sitemap_audits', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.seo_sitemap_audits
        (
            id                      uniqueidentifier NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_id DEFAULT NEWSEQUENTIALID(),
            organization_id         uniqueidentifier NOT NULL,
            website_id              uniqueidentifier NOT NULL,
            crawl_job_id            uniqueidentifier NOT NULL,

            sitemap_url             nvarchar(max) NOT NULL,
            sitemap_url_hash        binary(32) NOT NULL,
            sitemap_type            nvarchar(30) NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_sitemap_type DEFAULT N'Unknown',

            audit_status            nvarchar(30) NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_status DEFAULT N'Pending',
            http_status_code        int NULL,
            content_type             nvarchar(200) NULL,
            response_bytes          bigint NULL,
            sitemap_last_modified   datetimeoffset(7) NULL,

            discovered_url_count    int NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_discovered DEFAULT (0),
            processed_url_count     int NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_processed DEFAULT (0),
            valid_url_count         int NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_valid DEFAULT (0),
            invalid_url_count       int NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_invalid DEFAULT (0),
            error_url_count         int NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_error DEFAULT (0),

            error_code              nvarchar(100) NULL,
            error_message           nvarchar(max) NULL,
            started_at              datetimeoffset(7) NULL,
            completed_at            datetimeoffset(7) NULL,
            created_at              datetimeoffset(7) NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_created DEFAULT SYSDATETIMEOFFSET(),
            updated_at              datetimeoffset(7) NOT NULL
                CONSTRAINT DF_seo_sitemap_audits_updated DEFAULT SYSDATETIMEOFFSET(),

            CONSTRAINT PK_seo_sitemap_audits PRIMARY KEY CLUSTERED (id),
            CONSTRAINT CK_seo_sitemap_audits_status
                CHECK (audit_status IN (N'Pending', N'Running', N'Completed', N'CompletedWithErrors', N'Failed', N'Skipped')),
            CONSTRAINT CK_seo_sitemap_audits_type
                CHECK (sitemap_type IN (N'Unknown', N'UrlSet', N'SitemapIndex')),
            CONSTRAINT CK_seo_sitemap_audits_counts
                CHECK
                (
                    discovered_url_count >= 0 AND
                    processed_url_count >= 0 AND
                    valid_url_count >= 0 AND
                    invalid_url_count >= 0 AND
                    error_url_count >= 0
                ),
            CONSTRAINT CK_seo_sitemap_audits_response_bytes
                CHECK (response_bytes IS NULL OR response_bytes >= 0)
        );
    END;

    /* ---------------------------------------------------------
       2. Sitemap URL records
       --------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.seo_sitemap_urls', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.seo_sitemap_urls
        (
            id                      uniqueidentifier NOT NULL
                CONSTRAINT DF_seo_sitemap_urls_id DEFAULT NEWSEQUENTIALID(),
            sitemap_audit_id        uniqueidentifier NOT NULL,
            website_id              uniqueidentifier NOT NULL,
            crawl_job_id            uniqueidentifier NOT NULL,

            sitemap_source_url      nvarchar(max) NOT NULL,
            loc_url                 nvarchar(max) NOT NULL,
            loc_url_hash            binary(32) NOT NULL,

            lastmod_raw             nvarchar(100) NULL,
            last_modified_at        datetimeoffset(7) NULL,
            change_frequency        nvarchar(20) NULL,
            priority                decimal(3,2) NULL,

            validation_status       nvarchar(30) NOT NULL
                CONSTRAINT DF_seo_sitemap_urls_validation_status DEFAULT N'Pending',
            http_status_code        int NULL,
            is_valid                bit NULL,
            is_indexable            bit NULL,
            canonical_url           nvarchar(max) NULL,
            canonical_url_hash      binary(32) NULL,
            validation_error        nvarchar(1000) NULL,
            checked_at              datetimeoffset(7) NULL,

            created_at              datetimeoffset(7) NOT NULL
                CONSTRAINT DF_seo_sitemap_urls_created DEFAULT SYSDATETIMEOFFSET(),
            updated_at              datetimeoffset(7) NOT NULL
                CONSTRAINT DF_seo_sitemap_urls_updated DEFAULT SYSDATETIMEOFFSET(),

            CONSTRAINT PK_seo_sitemap_urls PRIMARY KEY CLUSTERED (id),
            CONSTRAINT CK_seo_sitemap_urls_validation_status
                CHECK (validation_status IN (N'Pending', N'Valid', N'Invalid', N'Error', N'Skipped')),
            CONSTRAINT CK_seo_sitemap_urls_priority
                CHECK (priority IS NULL OR (priority >= 0.00 AND priority <= 1.00)),
            CONSTRAINT CK_seo_sitemap_urls_change_frequency
                CHECK
                (
                    change_frequency IS NULL OR
                    change_frequency IN (N'always', N'hourly', N'daily', N'weekly',
                                         N'monthly', N'yearly', N'never')
                )
        );
    END;

    /* ---------------------------------------------------------
       3. Foreign keys — add only when the named FK is absent.
       --------------------------------------------------------- */
    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_seo_sitemap_audits_websites'
          AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_audits')
    )
    BEGIN
        ALTER TABLE dbo.seo_sitemap_audits WITH CHECK
        ADD CONSTRAINT FK_seo_sitemap_audits_websites
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_seo_sitemap_audits_crawl_jobs'
          AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_audits')
    )
    BEGIN
        ALTER TABLE dbo.seo_sitemap_audits WITH CHECK
        ADD CONSTRAINT FK_seo_sitemap_audits_crawl_jobs
            FOREIGN KEY (crawl_job_id) REFERENCES dbo.crawl_jobs(id);
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_seo_sitemap_urls_sitemap_audits'
          AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_urls')
    )
    BEGIN
        ALTER TABLE dbo.seo_sitemap_urls WITH CHECK
        ADD CONSTRAINT FK_seo_sitemap_urls_sitemap_audits
            FOREIGN KEY (sitemap_audit_id) REFERENCES dbo.seo_sitemap_audits(id);
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_seo_sitemap_urls_websites'
          AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_urls')
    )
    BEGIN
        ALTER TABLE dbo.seo_sitemap_urls WITH CHECK
        ADD CONSTRAINT FK_seo_sitemap_urls_websites
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_seo_sitemap_urls_crawl_jobs'
          AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_urls')
    )
    BEGIN
        ALTER TABLE dbo.seo_sitemap_urls WITH CHECK
        ADD CONSTRAINT FK_seo_sitemap_urls_crawl_jobs
            FOREIGN KEY (crawl_job_id) REFERENCES dbo.crawl_jobs(id);
    END;

    /* ---------------------------------------------------------
       4. Indexes
       --------------------------------------------------------- */
    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_sitemap_audits')
          AND name = N'IX_seo_sitemap_audits_website_crawl'
    )
        CREATE INDEX IX_seo_sitemap_audits_website_crawl
            ON dbo.seo_sitemap_audits (website_id, crawl_job_id, created_at DESC);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_sitemap_audits')
          AND name = N'UX_seo_sitemap_audits_crawl_sitemap'
    )
        CREATE UNIQUE INDEX UX_seo_sitemap_audits_crawl_sitemap
            ON dbo.seo_sitemap_audits (crawl_job_id, sitemap_url_hash);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_sitemap_audits')
          AND name = N'IX_seo_sitemap_audits_organization_status'
    )
        CREATE INDEX IX_seo_sitemap_audits_organization_status
            ON dbo.seo_sitemap_audits (organization_id, audit_status, created_at DESC);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_sitemap_urls')
          AND name = N'UX_seo_sitemap_urls_audit_loc_hash'
    )
        CREATE UNIQUE INDEX UX_seo_sitemap_urls_audit_loc_hash
            ON dbo.seo_sitemap_urls (sitemap_audit_id, loc_url_hash);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_sitemap_urls')
          AND name = N'IX_seo_sitemap_urls_website_crawl'
    )
        CREATE INDEX IX_seo_sitemap_urls_website_crawl
            ON dbo.seo_sitemap_urls (website_id, crawl_job_id);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_sitemap_urls')
          AND name = N'IX_seo_sitemap_urls_audit_validation'
    )
        CREATE INDEX IX_seo_sitemap_urls_audit_validation
            ON dbo.seo_sitemap_urls (sitemap_audit_id, validation_status, is_valid);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_sitemap_urls')
          AND name = N'IX_seo_sitemap_urls_loc_hash'
    )
        CREATE INDEX IX_seo_sitemap_urls_loc_hash
            ON dbo.seo_sitemap_urls (website_id, loc_url_hash);

    COMMIT TRANSACTION;

    PRINT 'DG-ON-008 sitemap schema created or already exists.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* -------------------------------------------------------------
   5. Schema verification
   ------------------------------------------------------------- */
SELECT
    s.name AS schema_name,
    t.name AS table_name,
    c.column_id,
    c.name AS column_name,
    ty.name AS data_type,
    c.max_length,
    c.precision,
    c.scale,
    c.is_nullable
FROM sys.tables t
INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
INNER JOIN sys.columns c ON c.object_id = t.object_id
INNER JOIN sys.types ty ON ty.user_type_id = c.user_type_id
WHERE s.name = N'dbo'
  AND t.name IN (N'seo_sitemap_audits', N'seo_sitemap_urls')
ORDER BY t.name, c.column_id;
GO

SELECT
    fk.name AS foreign_key_name,
    OBJECT_SCHEMA_NAME(fk.parent_object_id) AS schema_name,
    OBJECT_NAME(fk.parent_object_id) AS table_name,
    OBJECT_NAME(fk.referenced_object_id) AS referenced_table
FROM sys.foreign_keys fk
WHERE fk.parent_object_id IN
(
    OBJECT_ID(N'dbo.seo_sitemap_audits'),
    OBJECT_ID(N'dbo.seo_sitemap_urls')
)
ORDER BY table_name, foreign_key_name;
GO
