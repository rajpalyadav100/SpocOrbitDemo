/*
    DG-ON-005 — Metadata and Heading Analysis
    Database: Existing unified SQL Server database
    Schema: dbo

    Logical entities:
      SEO_PageMetadata  -> dbo.seo_page_metadata
      SEO_PageHeadings  -> dbo.seo_page_headings

    Parent:
      dbo.crawl_pages

    Notes:
      - Reuses dbo.crawl_pages; audit/crawl linkage is inherited through crawl_job_id.
      - Creates these tables only when they do not already exist.
      - Does not create duplicate website, crawl, audit, issue, or page-facts tables.
      - Review existing page-facts storage before deployment. If equivalent metadata
        or heading data is already persisted, extend/reuse it instead of creating
        duplicate storage.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL
    THROW 51001, 'Required parent table dbo.crawl_pages does not exist.', 1;

IF COL_LENGTH(N'dbo.crawl_pages', N'id') IS NULL
    THROW 51002, 'Required column dbo.crawl_pages.id does not exist.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    /* =========================================================
       1. SEO_PageMetadata
       One metadata snapshot per crawled page record.
       ========================================================= */
    IF OBJECT_ID(N'dbo.seo_page_metadata', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.seo_page_metadata
        (
            id UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_seo_page_metadata_id DEFAULT NEWSEQUENTIALID(),

            crawl_page_id UNIQUEIDENTIFIER NOT NULL,

            page_title NVARCHAR(MAX) NULL,
            title_length INT NULL,

            meta_description NVARCHAR(MAX) NULL,
            meta_description_length INT NULL,

            canonical_url NVARCHAR(MAX) NULL,
            robots_meta NVARCHAR(1000) NULL,
            x_robots_tag NVARCHAR(1000) NULL,

            language_code NVARCHAR(35) NULL,
            viewport_content NVARCHAR(500) NULL,

            og_title NVARCHAR(1000) NULL,
            og_description NVARCHAR(MAX) NULL,
            og_type NVARCHAR(100) NULL,
            og_url NVARCHAR(MAX) NULL,
            og_image_url NVARCHAR(MAX) NULL,

            twitter_title NVARCHAR(1000) NULL,
            twitter_description NVARCHAR(MAX) NULL,
            twitter_card NVARCHAR(100) NULL,

            extraction_status TINYINT NOT NULL
                CONSTRAINT DF_seo_page_metadata_extraction_status DEFAULT (0),
            extraction_error_code NVARCHAR(100) NULL,
            extraction_error_message NVARCHAR(2000) NULL,

            extraction_version NVARCHAR(50) NULL,
            content_hash NVARCHAR(256) NULL,
            extracted_at DATETIMEOFFSET(7) NULL,

            created_at DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_seo_page_metadata_created_at DEFAULT SYSDATETIMEOFFSET(),
            updated_at DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_seo_page_metadata_updated_at DEFAULT SYSDATETIMEOFFSET(),

            CONSTRAINT PK_seo_page_metadata PRIMARY KEY (id),
            CONSTRAINT UQ_seo_page_metadata_crawl_page UNIQUE (crawl_page_id),
            CONSTRAINT FK_seo_page_metadata_crawl_pages
                FOREIGN KEY (crawl_page_id)
                REFERENCES dbo.crawl_pages(id),
            CONSTRAINT CK_seo_page_metadata_title_length
                CHECK (title_length IS NULL OR title_length >= 0),
            CONSTRAINT CK_seo_page_metadata_description_length
                CHECK (meta_description_length IS NULL OR meta_description_length >= 0),
            CONSTRAINT CK_seo_page_metadata_extraction_status
                CHECK (extraction_status IN (0, 1, 2, 3))
        );
    END;

    /* =========================================================
       2. SEO_PageHeadings
       One row per extracted H1-H6 heading, preserving DOM order.
       ========================================================= */
    IF OBJECT_ID(N'dbo.seo_page_headings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.seo_page_headings
        (
            id UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_seo_page_headings_id DEFAULT NEWSEQUENTIALID(),

            crawl_page_id UNIQUEIDENTIFIER NOT NULL,

            heading_level TINYINT NOT NULL,
            heading_text NVARCHAR(MAX) NULL,
            heading_order INT NOT NULL,

            is_empty BIT NOT NULL
                CONSTRAINT DF_seo_page_headings_is_empty DEFAULT (0),

            created_at DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_seo_page_headings_created_at DEFAULT SYSDATETIMEOFFSET(),

            CONSTRAINT PK_seo_page_headings PRIMARY KEY (id),
            CONSTRAINT FK_seo_page_headings_crawl_pages
                FOREIGN KEY (crawl_page_id)
                REFERENCES dbo.crawl_pages(id),
            CONSTRAINT CK_seo_page_headings_level
                CHECK (heading_level BETWEEN 1 AND 6),
            CONSTRAINT CK_seo_page_headings_order
                CHECK (heading_order >= 1)
        );
    END;

    /* =========================================================
       3. Indexes
       ========================================================= */
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_page_metadata')
          AND name = N'IX_seo_page_metadata_extraction_status'
    )
    BEGIN
        CREATE INDEX IX_seo_page_metadata_extraction_status
            ON dbo.seo_page_metadata(extraction_status, extracted_at);
    END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_page_metadata')
          AND name = N'IX_seo_page_metadata_content_hash'
    )
    BEGIN
        CREATE INDEX IX_seo_page_metadata_content_hash
            ON dbo.seo_page_metadata(content_hash)
            WHERE content_hash IS NOT NULL;
    END;

    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_page_headings')
          AND name = N'IX_seo_page_headings_page_level_order'
    )
    BEGIN
        CREATE INDEX IX_seo_page_headings_page_level_order
            ON dbo.seo_page_headings(crawl_page_id, heading_level, heading_order);
    END;

    /* =========================================================
       4. Schema verification
       ========================================================= */
    SELECT
        s.name AS schema_name,
        t.name AS table_name,
        c.column_id,
        c.name AS column_name,
        TYPE_NAME(c.user_type_id) AS data_type,
        c.max_length,
        c.is_nullable
    FROM sys.tables t
    INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
    INNER JOIN sys.columns c ON c.object_id = t.object_id
    WHERE s.name = N'dbo'
      AND t.name IN (N'seo_page_metadata', N'seo_page_headings')
    ORDER BY t.name, c.column_id;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
