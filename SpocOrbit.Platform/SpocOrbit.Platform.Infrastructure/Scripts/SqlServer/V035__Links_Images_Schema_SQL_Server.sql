/*
DG-ON-007 — Internal Link and Image Analysis
Logical entities: SEO_PageLinks, SEO_PageImages
Physical SQL Server tables follow the existing dbo snake_case convention:
dbo.seo_page_links, dbo.seo_page_images.

Reuses dbo.websites, dbo.crawl_jobs and dbo.crawl_pages.
One row represents one extracted occurrence on a crawled page.
No separate audit-run or crawler tables are introduced.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.websites', N'U') IS NULL
        THROW 51000, 'Required dbo.websites table not found.', 1;
    IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NULL
        THROW 51001, 'Required dbo.crawl_jobs table not found.', 1;
    IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL
        THROW 51002, 'Required dbo.crawl_pages table not found.', 1;

    IF COL_LENGTH(N'dbo.websites', N'id') IS NULL
        THROW 51003, 'dbo.websites.id not found.', 1;
    IF COL_LENGTH(N'dbo.crawl_jobs', N'id') IS NULL
        THROW 51004, 'dbo.crawl_jobs.id not found.', 1;
    IF COL_LENGTH(N'dbo.crawl_pages', N'id') IS NULL
       OR COL_LENGTH(N'dbo.crawl_pages', N'crawl_job_id') IS NULL
        THROW 51005, 'Required dbo.crawl_pages columns not found.', 1;

    /* SEO_PageLinks */
    IF OBJECT_ID(N'dbo.seo_page_links', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.seo_page_links
        (
            id UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_seo_page_links_id DEFAULT NEWSEQUENTIALID(),
            organization_id UNIQUEIDENTIFIER NOT NULL,
            website_id UNIQUEIDENTIFIER NOT NULL,
            crawl_job_id UNIQUEIDENTIFIER NOT NULL,
            crawl_page_id UNIQUEIDENTIFIER NOT NULL,
            target_url NVARCHAR(MAX) NOT NULL, -- 4096 is invalid: max fixed nvarchar size is 4000
            normalized_target_url NVARCHAR(MAX) NULL,
            normalized_target_url_hash AS CAST(HASHBYTES('SHA2_256', normalized_target_url) AS BINARY(32)) PERSISTED,
            target_crawl_page_id UNIQUEIDENTIFIER NULL,
            link_type TINYINT NOT NULL, -- 1=Internal, 2=External
            anchor_text NVARCHAR(2000) NULL,
            rel_value NVARCHAR(500) NULL,
            is_nofollow BIT NOT NULL
                CONSTRAINT DF_seo_page_links_nofollow DEFAULT (0),
            link_location TINYINT NULL, -- 1=Main, 2=Navigation, 3=Footer, 4=Sidebar, 5=Other
            element_selector NVARCHAR(1000) NULL,
            check_status TINYINT NOT NULL
                CONSTRAINT DF_seo_page_links_check_status DEFAULT (0),
                -- 0=NotChecked, 1=Checked, 2=Skipped, 3=Failed
            http_status_code INT NULL,
            final_url NVARCHAR(MAX) NULL,
            redirect_hop_count INT NULL,
            is_broken BIT NULL,
            checked_at DATETIMEOFFSET NULL,
            check_error NVARCHAR(2000) NULL,
            occurrence_hash BINARY(32) NULL,
            extracted_at DATETIMEOFFSET NOT NULL
                CONSTRAINT DF_seo_page_links_extracted_at DEFAULT SYSDATETIMEOFFSET(),
            created_at DATETIMEOFFSET NOT NULL
                CONSTRAINT DF_seo_page_links_created_at DEFAULT SYSDATETIMEOFFSET(),

            CONSTRAINT PK_seo_page_links PRIMARY KEY (id),
            CONSTRAINT CK_seo_page_links_type CHECK (link_type IN (1,2)),
            CONSTRAINT CK_seo_page_links_check CHECK (check_status IN (0,1,2,3)),
            CONSTRAINT CK_seo_page_links_http CHECK
                (http_status_code IS NULL OR http_status_code BETWEEN 100 AND 599),
            CONSTRAINT CK_seo_page_links_hops CHECK
                (redirect_hop_count IS NULL OR redirect_hop_count >= 0),
            CONSTRAINT FK_seo_page_links_website FOREIGN KEY (website_id)
                REFERENCES dbo.websites(id),
            CONSTRAINT FK_seo_page_links_job FOREIGN KEY (crawl_job_id)
                REFERENCES dbo.crawl_jobs(id),
            CONSTRAINT FK_seo_page_links_source_page FOREIGN KEY (crawl_page_id)
                REFERENCES dbo.crawl_pages(id),
            CONSTRAINT FK_seo_page_links_target_page FOREIGN KEY (target_crawl_page_id)
                REFERENCES dbo.crawl_pages(id)
        );
    END;

    /* SEO_PageImages */
    IF OBJECT_ID(N'dbo.seo_page_images', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.seo_page_images
        (
            id UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_seo_page_images_id DEFAULT NEWSEQUENTIALID(),
            organization_id UNIQUEIDENTIFIER NOT NULL,
            website_id UNIQUEIDENTIFIER NOT NULL,
            crawl_job_id UNIQUEIDENTIFIER NOT NULL,
            crawl_page_id UNIQUEIDENTIFIER NOT NULL,
            image_url NVARCHAR(MAX) NOT NULL,
            normalized_image_url NVARCHAR(MAX) NULL,
            normalized_image_url_hash AS CAST(HASHBYTES('SHA2_256', normalized_image_url) AS BINARY(32)) PERSISTED,
            alt_text NVARCHAR(2000) NULL,
            is_decorative_candidate BIT NOT NULL
                CONSTRAINT DF_seo_page_images_decorative DEFAULT (0),
            width_attribute INT NULL,
            height_attribute INT NULL,
            natural_width INT NULL,
            natural_height INT NULL,
            file_size_bytes BIGINT NULL,
            content_type NVARCHAR(200) NULL,
            format_name NVARCHAR(50) NULL,
            loading_attribute NVARCHAR(50) NULL,
            srcset_value NVARCHAR(4000) NULL,
            image_status TINYINT NOT NULL
                CONSTRAINT DF_seo_page_images_status DEFAULT (0),
                -- 0=NotChecked, 1=Available, 2=Broken, 3=Skipped, 4=Failed
            http_status_code INT NULL,
            checked_at DATETIMEOFFSET NULL,
            check_error NVARCHAR(2000) NULL,
            occurrence_hash BINARY(32) NULL,
            extracted_at DATETIMEOFFSET NOT NULL
                CONSTRAINT DF_seo_page_images_extracted_at DEFAULT SYSDATETIMEOFFSET(),
            created_at DATETIMEOFFSET NOT NULL
                CONSTRAINT DF_seo_page_images_created_at DEFAULT SYSDATETIMEOFFSET(),

            CONSTRAINT PK_seo_page_images PRIMARY KEY (id),
            CONSTRAINT CK_seo_page_images_status CHECK (image_status IN (0,1,2,3,4)),
            CONSTRAINT CK_seo_page_images_dimensions CHECK
            (
                (width_attribute IS NULL OR width_attribute >= 0) AND
                (height_attribute IS NULL OR height_attribute >= 0) AND
                (natural_width IS NULL OR natural_width >= 0) AND
                (natural_height IS NULL OR natural_height >= 0)
            ),
            CONSTRAINT CK_seo_page_images_size CHECK
                (file_size_bytes IS NULL OR file_size_bytes >= 0),
            CONSTRAINT CK_seo_page_images_http CHECK
                (http_status_code IS NULL OR http_status_code BETWEEN 100 AND 599),
            CONSTRAINT FK_seo_page_images_website FOREIGN KEY (website_id)
                REFERENCES dbo.websites(id),
            CONSTRAINT FK_seo_page_images_job FOREIGN KEY (crawl_job_id)
                REFERENCES dbo.crawl_jobs(id),
            CONSTRAINT FK_seo_page_images_page FOREIGN KEY (crawl_page_id)
                REFERENCES dbo.crawl_pages(id)
        );
    END;

    /* Query indexes */
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_page_links') AND name=N'IX_seo_page_links_audit_page')
        CREATE INDEX IX_seo_page_links_audit_page ON dbo.seo_page_links(website_id, crawl_job_id, crawl_page_id);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_page_links') AND name=N'IX_seo_page_links_audit_type_status')
        CREATE INDEX IX_seo_page_links_audit_type_status ON dbo.seo_page_links(website_id, crawl_job_id, link_type, check_status, is_broken);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_page_links') AND name=N'IX_seo_page_links_target_url')
        CREATE INDEX IX_seo_page_links_target_url ON dbo.seo_page_links(website_id, crawl_job_id, normalized_target_url_hash);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_page_links') AND name=N'IX_seo_page_links_target_page')
        CREATE INDEX IX_seo_page_links_target_page ON dbo.seo_page_links(target_crawl_page_id)
        WHERE target_crawl_page_id IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_page_images') AND name=N'IX_seo_page_images_audit_page')
        CREATE INDEX IX_seo_page_images_audit_page ON dbo.seo_page_images(website_id, crawl_job_id, crawl_page_id);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_page_images') AND name=N'IX_seo_page_images_audit_status')
        CREATE INDEX IX_seo_page_images_audit_status ON dbo.seo_page_images(website_id, crawl_job_id, image_status);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_page_images') AND name=N'IX_seo_page_images_url')
        CREATE INDEX IX_seo_page_images_url ON dbo.seo_page_images(website_id, crawl_job_id, normalized_image_url_hash);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* Verify created columns and indexes */
SELECT t.name AS table_name, c.column_id, c.name AS column_name,
       TYPE_NAME(c.user_type_id) AS data_type, c.max_length, c.is_nullable
FROM sys.tables t
JOIN sys.columns c ON c.object_id=t.object_id
WHERE t.object_id IN (OBJECT_ID(N'dbo.seo_page_links'), OBJECT_ID(N'dbo.seo_page_images'))
ORDER BY t.name, c.column_id;
GO
