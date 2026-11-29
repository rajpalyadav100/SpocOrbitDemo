/*
 V061 - DG-OFF-004 (BE-OFF-004): storage the Competitor Intelligence UI contract needs on top of V060 (V060 is not edited).

 Adds:
   off_page_competitors.industry                      free-text industry/category of a competitor.
   off_page_competitor_domains                        target_url, anchor_text, link_type, observed_pages: the link evidence per referring domain.
   off_page_competitor_settings                       one row per website: analysis scope, scheduled refresh (days) and whether AI summaries are generated.
   off_page_competitor_suggestion_dismissals          suggestions a user dismissed, so they are not offered again.
 Single batch, no GO, no explicit transaction (the migrator wraps the script); safe to re-run.
 Rollback (manual): drop the two tables, then the added columns.
*/

SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.off_page_competitors', N'industry') IS NULL
    ALTER TABLE dbo.off_page_competitors ADD industry NVARCHAR(200) NULL;

IF COL_LENGTH(N'dbo.off_page_competitor_domains', N'target_url') IS NULL
    ALTER TABLE dbo.off_page_competitor_domains ADD target_url NVARCHAR(2048) NULL;

IF COL_LENGTH(N'dbo.off_page_competitor_domains', N'anchor_text') IS NULL
    ALTER TABLE dbo.off_page_competitor_domains ADD anchor_text NVARCHAR(500) NULL;

IF COL_LENGTH(N'dbo.off_page_competitor_domains', N'link_type') IS NULL
    ALTER TABLE dbo.off_page_competitor_domains ADD link_type NVARCHAR(30) NULL;

IF COL_LENGTH(N'dbo.off_page_competitor_domains', N'observed_pages') IS NULL
    ALTER TABLE dbo.off_page_competitor_domains ADD observed_pages INT NOT NULL CONSTRAINT DF_off_page_competitor_domains_pages DEFAULT (1);

IF OBJECT_ID(N'dbo.off_page_competitor_settings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_competitor_settings
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_competitor_settings_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        analysis_scope NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_competitor_settings_scope DEFAULT (N'active'),
        refresh_days INT NULL,
        include_ai_summary BIT NOT NULL CONSTRAINT DF_off_page_competitor_settings_ai DEFAULT (1),
        updated_by UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_settings_created DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_settings_updated DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_competitor_settings PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_competitor_settings_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT UQ_off_page_competitor_settings_website UNIQUE (website_id),
        CONSTRAINT CK_off_page_competitor_settings_scope CHECK (analysis_scope IN (N'active', N'all')),
        CONSTRAINT CK_off_page_competitor_settings_refresh CHECK (refresh_days IS NULL OR refresh_days BETWEEN 1 AND 365)
    );
END;

IF OBJECT_ID(N'dbo.off_page_competitor_suggestion_dismissals', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_competitor_suggestion_dismissals
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_competitor_dismissals_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        domain NVARCHAR(253) NOT NULL,
        domain_hash BINARY(32) NOT NULL,
        dismissed_by UNIQUEIDENTIFIER NULL,
        dismissed_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_dismissals_at DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_competitor_dismissals PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_competitor_dismissals_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT UQ_off_page_competitor_dismissals_website_domain UNIQUE (website_id, domain_hash)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_competitor_settings_refresh' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_settings'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_competitor_settings_refresh
            ON dbo.off_page_competitor_settings (refresh_days) WHERE refresh_days IS NOT NULL');
