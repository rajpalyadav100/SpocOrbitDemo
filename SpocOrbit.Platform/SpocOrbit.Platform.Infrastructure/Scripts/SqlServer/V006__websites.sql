-- DG-WEB-001: monitored websites, tenant-owned by organization. (SQL Server port of V006)
IF OBJECT_ID(N'dbo.websites', N'U') IS NULL
CREATE TABLE dbo.websites (
    id                  UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id     UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id) ON DELETE CASCADE,
    name                NVARCHAR(200)     NOT NULL,
    url                 NVARCHAR(2048)    NOT NULL,
    -- Case-insensitive URL hash: replaces PostgreSQL's expression index on lower(url) (an NVARCHAR(2048)
    -- key would exceed the index key-size limit). Computed + persisted so it is indexable.
    url_key             AS CAST(HASHBYTES('SHA2_256', LOWER(url)) AS BINARY(32)) PERSISTED,
    status              INT               NOT NULL DEFAULT 0,   -- WebsiteStatus: Active=0, Paused=1, Archived=2
    verification_status INT               NOT NULL DEFAULT 0,   -- WebsiteVerificationStatus: Pending=0, Verified=1, Failed=2
    created_at          DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at          DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

-- One URL per organization (case-insensitive); different orgs may track the same URL.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_websites_org_url' AND object_id = OBJECT_ID(N'dbo.websites'))
CREATE UNIQUE INDEX ux_websites_org_url ON dbo.websites (organization_id, url_key);
-- Common list/lookup path.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_websites_org_status' AND object_id = OBJECT_ID(N'dbo.websites'))
CREATE INDEX ix_websites_org_status ON dbo.websites (organization_id, status);
