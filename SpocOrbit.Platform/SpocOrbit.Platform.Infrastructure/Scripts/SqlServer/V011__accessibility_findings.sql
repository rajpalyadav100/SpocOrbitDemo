-- DG-A11Y-001: automated accessibility findings (axe-core), same lifecycle shape as seo_findings. (SQL Server port of V011)
-- Cascade note: see V010 (organization_id / crawl_job_id carry no referential action).
IF OBJECT_ID(N'dbo.a11y_findings', N'U') IS NULL
CREATE TABLE dbo.a11y_findings (
    id                   UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id           UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    crawl_job_id         UNIQUEIDENTIFIER  NULL REFERENCES dbo.crawl_jobs (id),
    axe_rule_id          NVARCHAR(200)     NOT NULL,            -- raw axe-core rule id, e.g. "color-contrast"
    platform_rule_code   NVARCHAR(100)     NOT NULL,            -- mapped platform code, e.g. "A11Y_COLOR_CONTRAST"
    impact               INT               NULL,                -- A11yImpact; NULL when needs_manual_review
    severity             INT               NOT NULL,            -- A11ySeverity: Info=0, Warning=1, Error=2
    url                  NVARCHAR(2048)    NOT NULL,
    selector             NVARCHAR(MAX)     NULL,                -- CSS selector(s) of the affected element(s)
    evidence             NVARCHAR(MAX)     NULL,                -- HTML snippet of the affected element (truncated)
    description          NVARCHAR(MAX)     NOT NULL,            -- axe rule help/description text
    help_url             NVARCHAR(2048)    NULL,                -- axe rule.helpUrl — fix guidance link
    needs_manual_review  BIT               NOT NULL DEFAULT 0,  -- axe "incomplete": couldn't auto-determine
    fingerprint          NVARCHAR(128)     NOT NULL,            -- stable hash(rule+url+selector) → reproducible/dedup
    status               INT               NOT NULL DEFAULT 0,  -- FindingStatus: Open=0, Resolved=1, Ignored=2
    first_seen_at        DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    last_seen_at         DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    created_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

-- Re-running a crawl upserts the same finding (keeps status/first_seen) → reproducible, no duplicates.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_a11y_findings_fingerprint' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
CREATE UNIQUE INDEX ux_a11y_findings_fingerprint ON dbo.a11y_findings (website_id, fingerprint);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_website_status' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
CREATE INDEX ix_a11y_findings_website_status ON dbo.a11y_findings (website_id, status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_website_rule' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
CREATE INDEX ix_a11y_findings_website_rule ON dbo.a11y_findings (website_id, platform_rule_code);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_website_sev_status' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
CREATE INDEX ix_a11y_findings_website_sev_status ON dbo.a11y_findings (website_id, severity, status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_website_review' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
CREATE INDEX ix_a11y_findings_website_review ON dbo.a11y_findings (website_id, needs_manual_review) WHERE needs_manual_review = 1;
