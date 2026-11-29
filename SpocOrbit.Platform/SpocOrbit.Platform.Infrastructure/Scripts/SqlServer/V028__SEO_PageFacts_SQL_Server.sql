/*
 DG-ON-003 — HTML Extraction and Normalized Page Facts
 Existing unified SpocOrbit SQL Server database; schema dbo.
 Reuses dbo.crawl_pages. Does not create duplicate crawl infrastructure.
 Does not retain raw HTML. main_content_text is optional and subject to retention policy.

 extraction_status: 0 Pending, 1 Completed, 2 Failed, 3 Skipped
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL
        THROW 51001, 'Required table dbo.crawl_pages does not exist. Apply the crawl foundation first.', 1;

    IF COL_LENGTH(N'dbo.crawl_pages', N'id') IS NULL
        THROW 51002, 'Required column dbo.crawl_pages.id does not exist.', 1;

    IF OBJECT_ID(N'dbo.SEO_PageFacts', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SEO_PageFacts
        (
            id uniqueidentifier NOT NULL
                CONSTRAINT DF_SEO_PageFacts_id DEFAULT NEWSEQUENTIALID(),
            crawl_page_id uniqueidentifier NOT NULL,
            extraction_status tinyint NOT NULL
                CONSTRAINT DF_SEO_PageFacts_extraction_status DEFAULT (0),
            extraction_version nvarchar(40) NOT NULL,
            content_hash nvarchar(256) NULL,

            page_title nvarchar(2000) NULL,
            meta_description nvarchar(4000) NULL,
            canonical_url nvarchar(max) NULL, -- 4096 is invalid: max fixed nvarchar size is 4000
            robots_meta nvarchar(1000) NULL,
            x_robots_tag nvarchar(1000) NULL,
            language nvarchar(20) NULL,
            viewport nvarchar(500) NULL,
            word_count int NULL,
            main_content_text nvarchar(max) NULL,

            headings_json nvarchar(max) NULL,
            images_json nvarchar(max) NULL,
            links_json nvarchar(max) NULL,
            structured_data_json nvarchar(max) NULL,
            open_graph_json nvarchar(max) NULL,
            social_metadata_json nvarchar(max) NULL,
            hreflang_json nvarchar(max) NULL,
            response_headers_json nvarchar(max) NULL,

            extraction_error_code nvarchar(100) NULL,
            extraction_error_message nvarchar(1000) NULL,
            extracted_at datetimeoffset NULL,
            created_at datetimeoffset NOT NULL
                CONSTRAINT DF_SEO_PageFacts_created_at DEFAULT SYSDATETIMEOFFSET(),
            updated_at datetimeoffset NOT NULL
                CONSTRAINT DF_SEO_PageFacts_updated_at DEFAULT SYSDATETIMEOFFSET(),

            CONSTRAINT PK_SEO_PageFacts PRIMARY KEY CLUSTERED (id),
            CONSTRAINT UQ_SEO_PageFacts_crawl_page_id UNIQUE (crawl_page_id),
            CONSTRAINT CK_SEO_PageFacts_extraction_status
                CHECK (extraction_status IN (0, 1, 2, 3)),
            CONSTRAINT CK_SEO_PageFacts_word_count
                CHECK (word_count IS NULL OR word_count >= 0),
            CONSTRAINT CK_SEO_PageFacts_headings_json
                CHECK (headings_json IS NULL OR ISJSON(headings_json) = 1),
            CONSTRAINT CK_SEO_PageFacts_images_json
                CHECK (images_json IS NULL OR ISJSON(images_json) = 1),
            CONSTRAINT CK_SEO_PageFacts_links_json
                CHECK (links_json IS NULL OR ISJSON(links_json) = 1),
            CONSTRAINT CK_SEO_PageFacts_structured_data_json
                CHECK (structured_data_json IS NULL OR ISJSON(structured_data_json) = 1),
            CONSTRAINT CK_SEO_PageFacts_open_graph_json
                CHECK (open_graph_json IS NULL OR ISJSON(open_graph_json) = 1),
            CONSTRAINT CK_SEO_PageFacts_social_metadata_json
                CHECK (social_metadata_json IS NULL OR ISJSON(social_metadata_json) = 1),
            CONSTRAINT CK_SEO_PageFacts_hreflang_json
                CHECK (hreflang_json IS NULL OR ISJSON(hreflang_json) = 1),
            CONSTRAINT CK_SEO_PageFacts_response_headers_json
                CHECK (response_headers_json IS NULL OR ISJSON(response_headers_json) = 1)
        );
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_SEO_PageFacts_crawl_pages'
          AND parent_object_id = OBJECT_ID(N'dbo.SEO_PageFacts')
    )
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.SEO_PageFacts pf
            LEFT JOIN dbo.crawl_pages cp ON cp.id = pf.crawl_page_id
            WHERE cp.id IS NULL
        )
            THROW 51003, 'Orphan SEO_PageFacts rows exist. Resolve them before adding the foreign key.', 1;

        ALTER TABLE dbo.SEO_PageFacts WITH CHECK
        ADD CONSTRAINT FK_SEO_PageFacts_crawl_pages
            FOREIGN KEY (crawl_page_id) REFERENCES dbo.crawl_pages (id);

        ALTER TABLE dbo.SEO_PageFacts CHECK CONSTRAINT FK_SEO_PageFacts_crawl_pages;
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.SEO_PageFacts')
          AND name = N'IX_SEO_PageFacts_extraction_status'
    )
        CREATE NONCLUSTERED INDEX IX_SEO_PageFacts_extraction_status
            ON dbo.SEO_PageFacts (extraction_status, updated_at DESC)
            INCLUDE (crawl_page_id, extraction_version, extracted_at);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.SEO_PageFacts')
          AND name = N'IX_SEO_PageFacts_content_hash'
    )
        CREATE NONCLUSTERED INDEX IX_SEO_PageFacts_content_hash
            ON dbo.SEO_PageFacts (content_hash)
            WHERE content_hash IS NOT NULL;

    COMMIT TRANSACTION;
    PRINT 'DG-ON-003 SEO_PageFacts schema deployment completed.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

SELECT c.column_id, c.name AS column_name,
       TYPE_NAME(c.user_type_id) AS data_type,
       c.max_length, c.is_nullable
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'dbo.SEO_PageFacts')
ORDER BY c.column_id;
GO

SELECT fk.name AS foreign_key_name,
       OBJECT_SCHEMA_NAME(fk.parent_object_id) + N'.' + OBJECT_NAME(fk.parent_object_id) AS parent_table,
       COL_NAME(fkc.parent_object_id, fkc.parent_column_id) AS parent_column,
       OBJECT_SCHEMA_NAME(fk.referenced_object_id) + N'.' + OBJECT_NAME(fk.referenced_object_id) AS referenced_table,
       COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id) AS referenced_column
FROM sys.foreign_keys fk
INNER JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
WHERE fk.parent_object_id = OBJECT_ID(N'dbo.SEO_PageFacts');
GO

SELECT i.name AS index_name, i.is_unique, i.type_desc
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID(N'dbo.SEO_PageFacts')
  AND i.name IS NOT NULL
ORDER BY i.name;
GO
