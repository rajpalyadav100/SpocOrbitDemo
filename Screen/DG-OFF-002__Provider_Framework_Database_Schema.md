# DG-OFF-002 — Provider Framework Database Schema

**Module:** Off-Page SEO  
**Database:** Existing application database | **Schema:** `dbo` | **Platform:** SQL Server  
**Entities:** `dbo.SEO_DataProviders`, `dbo.SEO_ProviderConnections`

## 1. Design

- `SEO_DataProviders` is the application-managed catalog of supported providers.
- `SEO_ProviderConnections` stores an organization's or website's connection to a catalog provider.
- Reuse the existing application database and shared Organization, Website, User, Entitlement, Integration, Credential and Audit infrastructure. Do not create duplicates.
- Store only a secret-manager reference in `credential_reference`; never store raw credentials or tokens in this database.

## 2. dbo.SEO_DataProviders

| Column | SQL Server type | Null | Description |
|---|---|---:|---|
| id | uniqueidentifier | No | Primary key |
| provider_code | nvarchar(100) | No | Stable unique provider identifier |
| provider_name | nvarchar(200) | No | Display name |
| description | nvarchar(1000) | Yes | Provider description |
| provider_category | nvarchar(100) | No | Provider category, e.g. backlink data |
| base_url | nvarchar(1000) | Yes | Provider API base URL |
| documentation_url | nvarchar(1000) | Yes | Provider documentation |
| authentication_type | nvarchar(50) | No | Supported authentication type |
| configuration_schema_json | nvarchar(max) | Yes | Schema for non-secret connection settings |
| capabilities_json | nvarchar(max) | Yes | Supported capability metadata |
| is_enabled | bit | No | Available for new connections |
| display_order | int | No | UI ordering |
| created_at | datetimeoffset | No | Creation timestamp |
| updated_at | datetimeoffset | No | Update timestamp |

**Constraints:** PK on `id`; unique index/constraint on `provider_code`; JSON validity checks for the two JSON columns. Disabling a provider must not delete its existing connections.

## 3. dbo.SEO_ProviderConnections

| Column | SQL Server type | Null | Description |
|---|---|---:|---|
| id | uniqueidentifier | No | Primary key |
| organization_id | uniqueidentifier | No | Existing organization identifier |
| website_id | uniqueidentifier | Yes | Existing website identifier; NULL means organization-scoped |
| provider_id | uniqueidentifier | No | FK to `SEO_DataProviders.id` |
| connection_name | nvarchar(200) | No | User-defined connection name |
| authentication_type | nvarchar(50) | No | Authentication method for this connection |
| credential_reference | nvarchar(500) | Yes | Secret-manager reference only |
| configuration_json | nvarchar(max) | Yes | Non-secret provider settings |
| connection_status | nvarchar(30) | No | Connection lifecycle state |
| is_enabled | bit | No | Whether this connection can be used |
| last_validated_at | datetimeoffset | Yes | Latest validation timestamp |
| last_validation_status | nvarchar(30) | Yes | Succeeded, Failed or NotRun |
| last_validation_message | nvarchar(1000) | Yes | Safe, non-sensitive validation message |
| created_by | uniqueidentifier | Yes | Existing user identifier |
| updated_by | uniqueidentifier | Yes | Existing user identifier |
| created_at | datetimeoffset | No | Creation timestamp |
| updated_at | datetimeoffset | No | Update timestamp |

**Constraints and relationships:**
- PK on `id`.
- FK `provider_id` → `dbo.SEO_DataProviders.id`.
- FK `website_id` → `dbo.websites.id` (assuming existing `dbo.websites.id` is `uniqueidentifier`).
- Validate that `organization_id` owns `website_id` using the existing organization/website ownership model.
- Do not add Organization/User FKs until their exact existing physical table names and key definitions are confirmed.
- Do not cascade-delete connections when a provider is disabled.

**Connection status values:** `NotConfigured`, `PendingValidation`, `Connected`, `ValidationFailed`, `Disabled`, `Revoked`.

**Validation status values:** `Succeeded`, `Failed`, `NotRun`.

## 4. SQL Server DDL

The script below assumes `dbo.websites.id` is `uniqueidentifier`, consistent with the existing website schema. It deliberately does not create organization or user tables or guess their physical names.

```sql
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
```

## 5. Implementation notes

1. `credential_reference` must point to the existing secret manager (Azure Key Vault in the documented target setup). Never store API keys, OAuth tokens, passwords or client secrets in `configuration_json`.
2. Validate organization ownership of the selected website in the application/service layer.
3. `configuration_schema_json` and `capabilities_json` describe provider setup and capabilities; validate them in the application.
4. Provider catalog records are application-managed. Disabling a provider must not silently delete customer connections.
5. Use existing audit infrastructure for connection create/update/validate/enable/disable/revoke operations. Do not add a duplicate audit table.
6. Review existing physical tables, EF Core mappings and naming conventions before applying. This is a proposed schema, not a claim that the script has been executed.

## 6. Relationship overview

```text
dbo.SEO_DataProviders (1)
        |
        | provider_id
        |
dbo.SEO_ProviderConnections (many)
        |-- organization_id -> existing Organization (application-enforced until physical table is confirmed)
        |-- website_id      -> dbo.websites.id (nullable for organization-scoped connection)
        |-- created_by      -> existing User (application-enforced until physical table is confirmed)
        |-- updated_by      -> existing User (application-enforced until physical table is confirmed)
```
