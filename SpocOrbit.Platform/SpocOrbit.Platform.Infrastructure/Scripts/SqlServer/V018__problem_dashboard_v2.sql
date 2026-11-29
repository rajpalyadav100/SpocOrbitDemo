-- BE-PROB-001 / DG-PROB-001: Problem Dashboard v2 - change classification persisted on the findings rows.
-- Findings are one upserted row per (website_id, fingerprint), so the classifier writes change_status
-- straight onto that row (no carry-forward copies). Additive and idempotent. Columns used by indexes
-- created in the same batch go through EXEC so the batch compiles before the columns exist.
-- Rows that have never been classified keep change_status = NULL and stay visible (legacy fallback);
-- is_current is only meaningful once a website's latest completed crawl has been classified.

-- ---------- seo_findings ----------
IF COL_LENGTH(N'dbo.seo_findings', N'change_status') IS NULL
ALTER TABLE dbo.seo_findings ADD change_status NVARCHAR(20) NULL
    CONSTRAINT ck_seo_findings_change_status CHECK (change_status IS NULL OR change_status IN
        (N'Baseline', N'New', N'Unchanged', N'Regressed', N'Resolved', N'NotRechecked'));
IF COL_LENGTH(N'dbo.seo_findings', N'is_current') IS NULL
ALTER TABLE dbo.seo_findings ADD is_current BIT NOT NULL CONSTRAINT df_seo_findings_is_current DEFAULT 0;
IF COL_LENGTH(N'dbo.seo_findings', N'consecutive_crawls') IS NULL
ALTER TABLE dbo.seo_findings ADD consecutive_crawls INT NOT NULL CONSTRAINT df_seo_findings_consecutive_crawls DEFAULT 1;
IF COL_LENGTH(N'dbo.seo_findings', N'not_rechecked_crawls') IS NULL
ALTER TABLE dbo.seo_findings ADD not_rechecked_crawls INT NOT NULL CONSTRAINT df_seo_findings_not_rechecked DEFAULT 0;
IF COL_LENGTH(N'dbo.seo_findings', N'classified_crawl_job_id') IS NULL
ALTER TABLE dbo.seo_findings ADD classified_crawl_job_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.seo_findings', N'severity_rank') IS NULL
ALTER TABLE dbo.seo_findings ADD severity_rank AS (severity + 1) PERSISTED;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_seo_findings_problems_sort' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
EXEC(N'CREATE INDEX ix_seo_findings_problems_sort ON dbo.seo_findings (organization_id, is_current, severity_rank DESC, id)
    INCLUDE (website_id, change_status, status, rule_code)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_seo_findings_problems_change' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
EXEC(N'CREATE INDEX ix_seo_findings_problems_change ON dbo.seo_findings (organization_id, change_status, is_current)');

-- ---------- a11y_findings ----------
IF COL_LENGTH(N'dbo.a11y_findings', N'change_status') IS NULL
ALTER TABLE dbo.a11y_findings ADD change_status NVARCHAR(20) NULL
    CONSTRAINT ck_a11y_findings_change_status CHECK (change_status IS NULL OR change_status IN
        (N'Baseline', N'New', N'Unchanged', N'Regressed', N'Resolved', N'NotRechecked'));
IF COL_LENGTH(N'dbo.a11y_findings', N'is_current') IS NULL
ALTER TABLE dbo.a11y_findings ADD is_current BIT NOT NULL CONSTRAINT df_a11y_findings_is_current DEFAULT 0;
IF COL_LENGTH(N'dbo.a11y_findings', N'consecutive_crawls') IS NULL
ALTER TABLE dbo.a11y_findings ADD consecutive_crawls INT NOT NULL CONSTRAINT df_a11y_findings_consecutive_crawls DEFAULT 1;
IF COL_LENGTH(N'dbo.a11y_findings', N'not_rechecked_crawls') IS NULL
ALTER TABLE dbo.a11y_findings ADD not_rechecked_crawls INT NOT NULL CONSTRAINT df_a11y_findings_not_rechecked DEFAULT 0;
IF COL_LENGTH(N'dbo.a11y_findings', N'classified_crawl_job_id') IS NULL
ALTER TABLE dbo.a11y_findings ADD classified_crawl_job_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.a11y_findings', N'severity_rank') IS NULL
ALTER TABLE dbo.a11y_findings ADD severity_rank AS (severity + 1) PERSISTED;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_problems_sort' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
EXEC(N'CREATE INDEX ix_a11y_findings_problems_sort ON dbo.a11y_findings (organization_id, is_current, severity_rank DESC, id)
    INCLUDE (website_id, change_status, status, platform_rule_code)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_problems_change' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
EXEC(N'CREATE INDEX ix_a11y_findings_problems_change ON dbo.a11y_findings (organization_id, change_status, is_current)');

-- ---------- websites / crawl_jobs: classification bookkeeping (no FK: avoids a second cascade path) ----------
IF COL_LENGTH(N'dbo.websites', N'latest_classified_crawl_job_id') IS NULL
ALTER TABLE dbo.websites ADD latest_classified_crawl_job_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.websites', N'latest_classified_at') IS NULL
ALTER TABLE dbo.websites ADD latest_classified_at DATETIMEOFFSET(7) NULL;
IF COL_LENGTH(N'dbo.crawl_jobs', N'problems_classified_at') IS NULL
ALTER TABLE dbo.crawl_jobs ADD problems_classified_at DATETIMEOFFSET(7) NULL;

-- ---------- history lookups for the problem detail (last crawls a fingerprint was seen in) ----------
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_comparison_items_fingerprint' AND object_id = OBJECT_ID(N'dbo.crawl_comparison_items'))
CREATE INDEX ix_crawl_comparison_items_fingerprint ON dbo.crawl_comparison_items (source, fingerprint) INCLUDE (comparison_id, classification);
