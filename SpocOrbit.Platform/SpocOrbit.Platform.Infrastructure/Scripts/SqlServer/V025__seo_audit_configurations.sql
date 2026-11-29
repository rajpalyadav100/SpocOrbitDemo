
/*
    DG-ON-002
    Audit / Crawl Integration

    Existing tables reused:
      dbo.websites
      dbo.crawl_jobs
      dbo.crawl_schedules
      dbo.crawl_pages

    New table:
      dbo.seo_audit_configurations

    Assumption:
      One configuration per website.
*/

SET XACT_ABORT ON;
GO

IF OBJECT_ID(
    N'dbo.seo_audit_configurations',
    N'U'
) IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_configurations
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT DF_seo_audit_configurations_id
            DEFAULT NEWSEQUENTIALID(),

        website_id UNIQUEIDENTIFIER NOT NULL,

        organization_id UNIQUEIDENTIFIER NOT NULL,

        max_pages INT NOT NULL
            CONSTRAINT DF_seo_audit_configurations_max_pages
            DEFAULT (500),

        max_depth INT NOT NULL
            CONSTRAINT DF_seo_audit_configurations_max_depth
            DEFAULT (5),

        include_subdomains BIT NOT NULL
            CONSTRAINT DF_seo_audit_configurations_include_subdomains
            DEFAULT (0),

        respect_robots_txt BIT NOT NULL
            CONSTRAINT DF_seo_audit_configurations_respect_robots
            DEFAULT (1),

        is_active BIT NOT NULL
            CONSTRAINT DF_seo_audit_configurations_is_active
            DEFAULT (1),

        created_at DATETIMEOFFSET NOT NULL
            CONSTRAINT DF_seo_audit_configurations_created_at
            DEFAULT SYSDATETIMEOFFSET(),

        updated_at DATETIMEOFFSET NOT NULL
            CONSTRAINT DF_seo_audit_configurations_updated_at
            DEFAULT SYSDATETIMEOFFSET(),

        CONSTRAINT PK_seo_audit_configurations
            PRIMARY KEY (id),

        CONSTRAINT UQ_seo_audit_configurations_website
            UNIQUE (website_id),

        CONSTRAINT FK_seo_audit_configurations_websites
            FOREIGN KEY (website_id)
            REFERENCES dbo.websites(id),

        CONSTRAINT CK_seo_audit_configurations_max_pages
            CHECK (max_pages > 0),

        CONSTRAINT CK_seo_audit_configurations_max_depth
            CHECK (max_depth >= 0)
    );
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(
        N'dbo.seo_audit_configurations'
    )
    AND name = N'IX_seo_audit_configurations_organization'
)
BEGIN
    CREATE INDEX IX_seo_audit_configurations_organization
    ON dbo.seo_audit_configurations
    (
        organization_id,
        is_active
    );
END;
GO

-- Verify the new configuration table.
SELECT
    TABLE_SCHEMA,
    TABLE_NAME,
    COLUMN_NAME,
    DATA_TYPE,
    IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = N'dbo'
  AND TABLE_NAME = N'seo_audit_configurations'
ORDER BY ORDINAL_POSITION;
GO
