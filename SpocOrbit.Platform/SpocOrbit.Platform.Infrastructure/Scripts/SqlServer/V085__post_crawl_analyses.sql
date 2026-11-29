-- DG-ON-XXX: automatic On-Page analyses after every completed crawl. Additive, idempotent, one batch.
-- seo_audit_configurations.post_crawl_modules_json: the website's chosen modules (JSON array of PostCrawlModules codes);
-- NULL = not chosen yet, so the defaults apply (every module except PagePerformance).
-- crawl_post_runs: one orchestration row per completed crawl job (unique), claimed by PostCrawlAnalysisWorker with
-- UPDLOCK/READPAST + lease. It only queues/starts each module's existing run; module results stay in their own tables.

IF COL_LENGTH(N'dbo.seo_audit_configurations', N'post_crawl_modules_json') IS NULL
ALTER TABLE dbo.seo_audit_configurations ADD post_crawl_modules_json NVARCHAR(1000) NULL;

IF OBJECT_ID(N'dbo.crawl_post_runs', N'U') IS NULL
CREATE TABLE dbo.crawl_post_runs
(
    id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_crawl_post_runs PRIMARY KEY,
    organization_id  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_crawl_post_runs_org REFERENCES dbo.organizations (id),
    website_id       UNIQUEIDENTIFIER  NOT NULL,
    crawl_job_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_crawl_post_runs_job REFERENCES dbo.crawl_jobs (id) ON DELETE CASCADE,
    modules_json     NVARCHAR(1000)    NOT NULL,
    stage            NVARCHAR(30)      NOT NULL,
    status           NVARCHAR(30)      NOT NULL,
    results_json     NVARCHAR(4000)    NULL,
    attempt_count    INT               NOT NULL CONSTRAINT DF_crawl_post_runs_attempts DEFAULT 0,
    next_attempt_at  DATETIMEOFFSET(7) NOT NULL,
    lease_until      DATETIMEOFFSET(7) NULL,
    created_at       DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_crawl_post_runs_created DEFAULT SYSDATETIMEOFFSET(),
    updated_at       DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_crawl_post_runs_updated DEFAULT SYSDATETIMEOFFSET(),
    completed_at     DATETIMEOFFSET(7) NULL
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_crawl_post_runs_job' AND object_id = OBJECT_ID(N'dbo.crawl_post_runs'))
EXEC (N'CREATE UNIQUE INDEX ux_crawl_post_runs_job ON dbo.crawl_post_runs (crawl_job_id)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_post_runs_due' AND object_id = OBJECT_ID(N'dbo.crawl_post_runs'))
EXEC (N'CREATE INDEX ix_crawl_post_runs_due ON dbo.crawl_post_runs (status, next_attempt_at) INCLUDE (lease_until)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_post_runs_org_website' AND object_id = OBJECT_ID(N'dbo.crawl_post_runs'))
EXEC (N'CREATE INDEX ix_crawl_post_runs_org_website ON dbo.crawl_post_runs (organization_id, website_id, created_at DESC)');
