/* DG-OFF-002 — Provider Framework
   Review against the existing database and EF Core model before applying.
*/

IF OBJECT_ID(N'dbo.SEO_DataProviders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SEO_DataProviders
    (
        id uniqueidentifier NOT NULL
            CONSTRAINT PK_SEO_DataProviders PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        provider_code nvarchar(100) NOT NULL,
        provider_name nvarchar(200) NOT NULL,
        description nvarchar(1000) NULL,
        provider_category nvarchar(100) NOT NULL,
        base_url nvarchar(1000) NULL,
        documentation_url nvarchar(1000) NULL,
        authentication_type nvarchar(50) NOT NULL,
        configuration_schema_json nvarchar(max) NULL,
        capabilities_json nvarchar(max) NULL,
        is_enabled bit NOT NULL CONSTRAINT DF_SEO_DataProviders_is_enabled DEFAULT (1),
        display_order int NOT NULL CONSTRAINT DF_SEO_DataProviders_display_order DEFAULT (0),
        created_at datetimeoffset NOT NULL CONSTRAINT DF_SEO_DataProviders_created_at DEFAULT (SYSDATETIMEOFFSET()),
        updated_at datetimeoffset NOT NULL CONSTRAINT DF_SEO_DataProviders_updated_at DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT UQ_SEO_DataProviders_provider_code UNIQUE (provider_code),
        CONSTRAINT CK_SEO_DataProviders_configuration_schema_json
            CHECK (configuration_schema_json IS NULL OR ISJSON(configuration_schema_json) = 1),
        CONSTRAINT CK_SEO_DataProviders_capabilities_json
            CHECK (capabilities_json IS NULL OR ISJSON(capabilities_json) = 1)
    );
END;
GO

IF OBJECT_ID(N'dbo.SEO_ProviderConnections', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SEO_ProviderConnections
    (
        id uniqueidentifier NOT NULL
            CONSTRAINT PK_SEO_ProviderConnections PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id uniqueidentifier NOT NULL,
        website_id uniqueidentifier NULL,
        provider_id uniqueidentifier NOT NULL,
        connection_name nvarchar(200) NOT NULL,
        authentication_type nvarchar(50) NOT NULL,
        credential_reference nvarchar(500) NULL,
        configuration_json nvarchar(max) NULL,
        connection_status nvarchar(30) NOT NULL
            CONSTRAINT DF_SEO_ProviderConnections_connection_status DEFAULT (N'NotConfigured'),
        is_enabled bit NOT NULL
            CONSTRAINT DF_SEO_ProviderConnections_is_enabled DEFAULT (1),
        last_validated_at datetimeoffset NULL,
        last_validation_status nvarchar(30) NULL,
        last_validation_message nvarchar(1000) NULL,
        created_by uniqueidentifier NULL,
        updated_by uniqueidentifier NULL,
        created_at datetimeoffset NOT NULL
            CONSTRAINT DF_SEO_ProviderConnections_created_at DEFAULT (SYSDATETIMEOFFSET()),
        updated_at datetimeoffset NOT NULL
            CONSTRAINT DF_SEO_ProviderConnections_updated_at DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT FK_SEO_ProviderConnections_SEO_DataProviders
            FOREIGN KEY (provider_id) REFERENCES dbo.SEO_DataProviders(id),
        CONSTRAINT CK_SEO_ProviderConnections_configuration_json
            CHECK (configuration_json IS NULL OR ISJSON(configuration_json) = 1),
        CONSTRAINT CK_SEO_ProviderConnections_connection_status
            CHECK (connection_status IN
                (N'NotConfigured', N'PendingValidation', N'Connected',
                 N'ValidationFailed', N'Disabled', N'Revoked')),
        CONSTRAINT CK_SEO_ProviderConnections_last_validation_status
            CHECK (last_validation_status IS NULL OR last_validation_status IN
                (N'Succeeded', N'Failed', N'NotRun'))
    );
END;
GO

IF OBJECT_ID(N'dbo.websites', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.websites', N'id') IS NOT NULL
   AND OBJECT_ID(N'dbo.SEO_ProviderConnections', N'U') IS NOT NULL
   AND NOT EXISTS
   (
       SELECT 1 FROM sys.foreign_keys
       WHERE name = N'FK_SEO_ProviderConnections_websites'
         AND parent_object_id = OBJECT_ID(N'dbo.SEO_ProviderConnections')
   )
BEGIN
    ALTER TABLE dbo.SEO_ProviderConnections
    ADD CONSTRAINT FK_SEO_ProviderConnections_websites
        FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.SEO_ProviderConnections') AND name = N'IX_SEO_ProviderConnections_organization_website')
    CREATE INDEX IX_SEO_ProviderConnections_organization_website
        ON dbo.SEO_ProviderConnections (organization_id, website_id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.SEO_ProviderConnections') AND name = N'IX_SEO_ProviderConnections_provider_status')
    CREATE INDEX IX_SEO_ProviderConnections_provider_status
        ON dbo.SEO_ProviderConnections (provider_id, connection_status, is_enabled);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.SEO_ProviderConnections') AND name = N'IX_SEO_ProviderConnections_created_at')
    CREATE INDEX IX_SEO_ProviderConnections_created_at
        ON dbo.SEO_ProviderConnections (created_at DESC);
GO