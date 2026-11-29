/*
 DG-ON-006 — Content Analysis
 Logical entity: SEO_PageContentAnalysis
 SQL Server table: dbo.seo_page_content_analysis

 Reuses dbo.websites, dbo.crawl_jobs and dbo.crawl_pages.
 Stores normalized metrics only; raw HTML/content is not retained.
 Review against the existing EF Core model before applying.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.websites', N'U') IS NULL
    THROW 51000, 'Required table dbo.websites was not found.', 1;
IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NULL
    THROW 51000, 'Required table dbo.crawl_jobs was not found.', 1;
IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL
    THROW 51000, 'Required table dbo.crawl_pages was not found.', 1;
IF COL_LENGTH(N'dbo.websites', N'id') IS NULL
    THROW 51000, 'Required column dbo.websites.id was not found.', 1;
IF COL_LENGTH(N'dbo.crawl_jobs', N'id') IS NULL
    THROW 51000, 'Required column dbo.crawl_jobs.id was not found.', 1;
IF COL_LENGTH(N'dbo.crawl_pages', N'id') IS NULL
    THROW 51000, 'Required column dbo.crawl_pages.id was not found.', 1;
GO

IF OBJECT_ID(N'dbo.seo_page_content_analysis', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_page_content_analysis
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT DF_seo_page_content_analysis_id DEFAULT NEWSEQUENTIALID(),
        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,
        crawl_job_id             UNIQUEIDENTIFIER NOT NULL,
        crawl_page_id            UNIQUEIDENTIFIER NOT NULL,

        analysis_version         NVARCHAR(40) NOT NULL,
        content_hash             VARBINARY(32) NULL,
        language_code            NVARCHAR(20) NULL,

        word_count               INT NULL,
        character_count          INT NULL,
        paragraph_count          INT NULL,
        sentence_count           INT NULL,
        heading_count            INT NULL,
        image_count              INT NULL,
        link_count               INT NULL,
        average_sentence_length  DECIMAL(10,2) NULL,
        text_html_ratio           DECIMAL(9,4) NULL,

        is_thin_content          BIT NULL,
        is_duplicate_content     BIT NULL,
        duplicate_group_hash     VARBINARY(32) NULL,

        extraction_status        TINYINT NOT NULL
            CONSTRAINT DF_seo_page_content_analysis_extraction_status DEFAULT (0),
        extraction_error_code    NVARCHAR(100) NULL,
        analyzed_at              DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_seo_page_content_analysis_analyzed_at DEFAULT SYSDATETIMEOFFSET(),
        created_at               DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_seo_page_content_analysis_created_at DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(7) NOT NULL
            CONSTRAINT DF_seo_page_content_analysis_updated_at DEFAULT SYSDATETIMEOFFSET(),

        CONSTRAINT PK_seo_page_content_analysis PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_seo_page_content_analysis_websites
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),
        CONSTRAINT FK_seo_page_content_analysis_crawl_jobs
            FOREIGN KEY (crawl_job_id) REFERENCES dbo.crawl_jobs(id),
        CONSTRAINT FK_seo_page_content_analysis_crawl_pages
            FOREIGN KEY (crawl_page_id) REFERENCES dbo.crawl_pages(id),
        CONSTRAINT CK_seo_page_content_analysis_counts CHECK
        (
            (word_count IS NULL OR word_count >= 0) AND
            (character_count IS NULL OR character_count >= 0) AND
            (paragraph_count IS NULL OR paragraph_count >= 0) AND
            (sentence_count IS NULL OR sentence_count >= 0) AND
            (heading_count IS NULL OR heading_count >= 0) AND
            (image_count IS NULL OR image_count >= 0) AND
            (link_count IS NULL OR link_count >= 0)
        ),
        CONSTRAINT CK_seo_page_content_analysis_ratio
            CHECK (text_html_ratio IS NULL OR (text_html_ratio >= 0 AND text_html_ratio <= 1)),
        CONSTRAINT CK_seo_page_content_analysis_status
            CHECK (extraction_status IN (0, 1, 2, 3))
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.seo_page_content_analysis')
      AND name = N'UX_seo_page_content_analysis_page_version')
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_page_content_analysis_page_version
        ON dbo.seo_page_content_analysis (crawl_page_id, analysis_version);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.seo_page_content_analysis')
      AND name = N'IX_seo_page_content_analysis_website_job')
BEGIN
    CREATE NONCLUSTERED INDEX IX_seo_page_content_analysis_website_job
        ON dbo.seo_page_content_analysis (website_id, crawl_job_id, analyzed_at DESC)
        INCLUDE (word_count, is_thin_content, is_duplicate_content, extraction_status);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.seo_page_content_analysis')
      AND name = N'IX_seo_page_content_analysis_duplicate_hash')
BEGIN
    CREATE NONCLUSTERED INDEX IX_seo_page_content_analysis_duplicate_hash
        ON dbo.seo_page_content_analysis (website_id, duplicate_group_hash)
        WHERE duplicate_group_hash IS NOT NULL;
END;
GO

SELECT s.name AS schema_name, t.name AS table_name, c.column_id,
       c.name AS column_name, ty.name AS data_type, c.max_length,
       c.precision, c.scale, c.is_nullable
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.columns c ON c.object_id = t.object_id
JOIN sys.types ty ON ty.user_type_id = c.user_type_id
WHERE s.name = N'dbo' AND t.name = N'seo_page_content_analysis'
ORDER BY c.column_id;
GO
