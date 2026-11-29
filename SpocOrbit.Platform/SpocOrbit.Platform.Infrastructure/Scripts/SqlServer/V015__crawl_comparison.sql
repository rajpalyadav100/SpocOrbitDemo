-- DG-MON-001: Baseline & Regression Engine. (SQL Server port of V015)
-- Findings already have stable fingerprints (seo_findings/a11y_findings.fingerprint, unique per
-- website, set at DG-SEO-001/DG-A11Y-001) -- nothing to change there. What's new here is comparing
-- two specific crawl runs against each other and persisting the classification as durable history.
--
-- Design note: comparison_items for a job store EVERY fingerprint considered present in that job
-- (Baseline/New/Unchanged/Regressed) plus the ones that vanished (Resolved). The non-Resolved rows
-- for job N double as "the snapshot of what job N found" for job N+1's comparison -- deliberately
-- NOT relying on seo_findings/a11y_findings.crawl_job_id for historical lookups, since that column
-- gets overwritten to the latest job on every re-detection.
--
-- Cascade note: website_id keeps ON DELETE CASCADE on crawl_comparisons and comparison_id on items;
-- organization_id, crawl_job_id, previous_crawl_job_id and items.website_id carry no referential
-- action because SQL Server rejects multiple cascade paths.

IF OBJECT_ID(N'dbo.crawl_comparisons', N'U') IS NULL
CREATE TABLE dbo.crawl_comparisons (
    id                     UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id        UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id             UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    crawl_job_id           UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.crawl_jobs (id),
    previous_crawl_job_id  UNIQUEIDENTIFIER  NULL REFERENCES dbo.crawl_jobs (id),
    is_baseline            BIT               NOT NULL,   -- true when there was no usable previous comparison
    new_count              INT               NOT NULL DEFAULT 0,
    resolved_count         INT               NOT NULL DEFAULT 0,
    unchanged_count        INT               NOT NULL DEFAULT 0,
    regressed_count        INT               NOT NULL DEFAULT 0,
    baseline_count         INT               NOT NULL DEFAULT 0,
    created_at             DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

-- One comparison per crawl job (re-running comparison for the same job replaces it).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_crawl_comparisons_job' AND object_id = OBJECT_ID(N'dbo.crawl_comparisons'))
CREATE UNIQUE INDEX ux_crawl_comparisons_job ON dbo.crawl_comparisons (crawl_job_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_comparisons_website_history' AND object_id = OBJECT_ID(N'dbo.crawl_comparisons'))
CREATE INDEX ix_crawl_comparisons_website_history ON dbo.crawl_comparisons (website_id, created_at DESC);

IF OBJECT_ID(N'dbo.crawl_comparison_items', N'U') IS NULL
CREATE TABLE dbo.crawl_comparison_items (
    id               UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    comparison_id    UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.crawl_comparisons (id) ON DELETE CASCADE,
    organization_id  UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id       UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id),
    source           NVARCHAR(30)      NOT NULL,   -- "Seo" | "Accessibility"
    finding_id       UNIQUEIDENTIFIER  NOT NULL,   -- seo_findings.id or a11y_findings.id (never deleted, always resolvable)
    fingerprint      NVARCHAR(128)     NOT NULL,
    rule_code        NVARCHAR(100)     NOT NULL,
    classification   NVARCHAR(30)      NOT NULL,   -- "Baseline" | "New" | "Resolved" | "Unchanged" | "Regressed"
    created_at       DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_comparison_items_comparison' AND object_id = OBJECT_ID(N'dbo.crawl_comparison_items'))
CREATE INDEX ix_crawl_comparison_items_comparison ON dbo.crawl_comparison_items (comparison_id, classification);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_comparison_items_website' AND object_id = OBJECT_ID(N'dbo.crawl_comparison_items'))
CREATE INDEX ix_crawl_comparison_items_website ON dbo.crawl_comparison_items (website_id, classification);
