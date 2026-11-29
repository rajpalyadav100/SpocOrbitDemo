/*
    DG-OFF-001 — Off-Page SEO Foundation and Module Configuration
    Database object: dbo.off_page_website_settings
    Platform: Microsoft SQL Server

    Purpose:
      Stores website-specific Off-Page SEO configuration.

    Existing application reuse:
      - References dbo.websites(id).
      - organization_id is retained for tenant-scoped querying.
      - Organization ownership consistency must be validated by the application
        against dbo.websites.organization_id because the existing organization
        table name and its key definition were not supplied.

    Important:
      Review the existing dbo.websites definition and project naming conventions
      before applying this script to a production database.
*/

SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.off_page_website_settings', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_website_settings
        (
            id                  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_website_settings_id
                DEFAULT NEWSEQUENTIALID(),

            organization_id     UNIQUEIDENTIFIER NOT NULL,
            website_id          UNIQUEIDENTIFIER NOT NULL,

            enabled             BIT NOT NULL
                CONSTRAINT DF_off_page_website_settings_enabled
                DEFAULT (1),

            target_country      NVARCHAR(100) NULL,
            target_language     NVARCHAR(20) NULL,
            business_description NVARCHAR(2000) NULL,

            created_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_website_settings_created_at
                DEFAULT (SYSDATETIMEOFFSET()),

            updated_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_website_settings_updated_at
                DEFAULT (SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_website_settings
                PRIMARY KEY CLUSTERED (id),

            -- One Off-Page SEO settings record per website.
            CONSTRAINT UQ_off_page_website_settings_website_id
                UNIQUE (website_id),

            CONSTRAINT FK_off_page_website_settings_websites
                FOREIGN KEY (website_id)
                REFERENCES dbo.websites (id)
                ON DELETE CASCADE
        );
    END;

    -- Supports tenant-scoped settings lookups.
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE name = N'IX_off_page_website_settings_organization_id'
          AND object_id = OBJECT_ID(N'dbo.off_page_website_settings')
    )
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_website_settings_organization_id
            ON dbo.off_page_website_settings (organization_id);
    END;

    -- Supports enabled settings queries within an organization.
    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes
        WHERE name = N'IX_off_page_website_settings_org_enabled'
          AND object_id = OBJECT_ID(N'dbo.off_page_website_settings')
    )
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_website_settings_org_enabled
            ON dbo.off_page_website_settings (organization_id, enabled)
            INCLUDE (website_id, target_country, target_language);
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
GO

/*
    Update guidance:
      - Set updated_at = SYSDATETIMEOFFSET() in the application/service layer
        whenever a settings record is modified.
      - Validate that the supplied organization_id matches the organization_id
        on dbo.websites for the supplied website_id.
      - Do not accept organization_id or website_id from an untrusted client
        without checking the authenticated user's tenant and website access.
*/
