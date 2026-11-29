/*
 Design gap 7 - raw source of each fetched sitemap file (SQL Server, dbo schema).
 Forward-only, additive and idempotent. No transaction control: the migrator wraps the script (batches split on GO).

 The Sitemap detail page shows the XML as it was downloaded during the audit and offers it as a file. One row per sitemap file of an audit
 (seo_sitemap_audits.id), written by the sitemap worker after the file is saved. content holds at most Analysis:Sitemap:MaxStoredSourceChars
 characters; truncated says the stored text is cut. Rows go with their sitemap file (ON DELETE CASCADE). No existing table is changed.
*/

IF OBJECT_ID(N'dbo.seo_sitemap_sources', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_sitemap_sources
    (
        id               uniqueidentifier  NOT NULL CONSTRAINT DF_seo_sitemap_sources_id DEFAULT NEWSEQUENTIALID(),
        organization_id  uniqueidentifier  NOT NULL,
        website_id       uniqueidentifier  NOT NULL,
        sitemap_audit_id uniqueidentifier  NOT NULL,
        content          nvarchar(max)     NOT NULL,
        stored_chars     int               NOT NULL,
        truncated        bit               NOT NULL CONSTRAINT DF_seo_sitemap_sources_truncated DEFAULT (0),
        created_at       datetimeoffset(7) NOT NULL CONSTRAINT DF_seo_sitemap_sources_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at       datetimeoffset(7) NOT NULL CONSTRAINT DF_seo_sitemap_sources_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT PK_seo_sitemap_sources PRIMARY KEY (id),
        CONSTRAINT FK_seo_sitemap_sources_audit FOREIGN KEY (sitemap_audit_id) REFERENCES dbo.seo_sitemap_audits (id) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_sitemap_sources_audit' AND object_id = OBJECT_ID(N'dbo.seo_sitemap_sources'))
    CREATE UNIQUE INDEX UX_seo_sitemap_sources_audit ON dbo.seo_sitemap_sources (sitemap_audit_id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_sitemap_sources_tenant' AND object_id = OBJECT_ID(N'dbo.seo_sitemap_sources'))
    CREATE INDEX IX_seo_sitemap_sources_tenant ON dbo.seo_sitemap_sources (organization_id, website_id);
GO
