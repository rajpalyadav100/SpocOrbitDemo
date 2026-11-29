-- DG-SEO-001: shared SEO finding persistence. (SQL Server port of V010)
-- Cascade note: website_id keeps ON DELETE CASCADE; organization_id and crawl_job_id (was SET NULL)
-- carry no referential action because SQL Server rejects multiple cascade paths.
IF OBJECT_ID(N'dbo.seo_findings', N'U') IS NULL
CREATE TABLE dbo.seo_findings (
    id              UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    crawl_job_id    UNIQUEIDENTIFIER  NULL REFERENCES dbo.crawl_jobs (id),
    rule_code       NVARCHAR(100)     NOT NULL,
    category        INT               NOT NULL,             -- SeoCategory
    severity        INT               NOT NULL,             -- SeoSeverity: Info=0, Warning=1, Error=2
    url             NVARCHAR(2048)    NOT NULL,
    evidence        NVARCHAR(MAX)     NULL,
    description     NVARCHAR(MAX)     NOT NULL,
    fingerprint     NVARCHAR(128)     NOT NULL,             -- stable hash(rule+url+evidence-key) → reproducible/dedup
    status          INT               NOT NULL DEFAULT 0,   -- FindingStatus: Open=0, Resolved=1, Ignored=2
    first_seen_at   DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    last_seen_at    DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    created_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

-- Re-running a crawl upserts the same finding (keeps status/first_seen) → reproducible, no duplicates.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_seo_findings_fingerprint' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
CREATE UNIQUE INDEX ux_seo_findings_fingerprint ON dbo.seo_findings (website_id, fingerprint);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_seo_findings_website_status' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
CREATE INDEX ix_seo_findings_website_status ON dbo.seo_findings (website_id, status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_seo_findings_website_rule' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
CREATE INDEX ix_seo_findings_website_rule ON dbo.seo_findings (website_id, rule_code);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_seo_findings_website_cat_status' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
CREATE INDEX ix_seo_findings_website_cat_status ON dbo.seo_findings (website_id, category, status);
