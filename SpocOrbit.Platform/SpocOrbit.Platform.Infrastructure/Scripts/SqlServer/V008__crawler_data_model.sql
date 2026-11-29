-- DG-CRAWL-001: crawler data model — schedules, jobs, page results. (SQL Server port of V008)
-- Cascade note: website_id keeps ON DELETE CASCADE; the redundant organization_id and the
-- schedule_id (was SET NULL) FKs carry no referential action because SQL Server rejects
-- multiple cascade paths. Deleting a website still removes all of its crawl data.

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NULL
CREATE TABLE dbo.crawl_schedules (
    id              UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    website_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    organization_id UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    frequency       INT               NOT NULL DEFAULT 0,   -- CrawlFrequency: Manual=0, Daily=1, Weekly=2
    enabled         BIT               NOT NULL DEFAULT 1,
    next_run_at     DATETIMEOFFSET(7) NULL,
    last_run_at     DATETIMEOFFSET(7) NULL,
    created_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_crawl_schedules_website' AND object_id = OBJECT_ID(N'dbo.crawl_schedules'))
CREATE UNIQUE INDEX ux_crawl_schedules_website ON dbo.crawl_schedules (website_id);
-- Scheduler lookup: due, enabled schedules.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_schedules_next_run' AND object_id = OBJECT_ID(N'dbo.crawl_schedules'))
CREATE INDEX ix_crawl_schedules_next_run ON dbo.crawl_schedules (next_run_at) WHERE enabled = 1;

IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NULL
CREATE TABLE dbo.crawl_jobs (
    id              UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    website_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    organization_id UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    schedule_id     UNIQUEIDENTIFIER  NULL REFERENCES dbo.crawl_schedules (id),
    status          INT               NOT NULL DEFAULT 0,   -- CrawlJobStatus: Pending=0, Running=1, Completed=2, Failed=3, Cancelled=4
    idempotency_key NVARCHAR(200)     NULL,
    requested_at    DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    started_at      DATETIMEOFFSET(7) NULL,
    completed_at    DATETIMEOFFSET(7) NULL,
    pages_crawled   INT               NOT NULL DEFAULT 0,
    error           NVARCHAR(MAX)     NULL,
    created_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_jobs_website_status' AND object_id = OBJECT_ID(N'dbo.crawl_jobs'))
CREATE INDEX ix_crawl_jobs_website_status ON dbo.crawl_jobs (website_id, status);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_jobs_org' AND object_id = OBJECT_ID(N'dbo.crawl_jobs'))
CREATE INDEX ix_crawl_jobs_org ON dbo.crawl_jobs (organization_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_jobs_status' AND object_id = OBJECT_ID(N'dbo.crawl_jobs'))
CREATE INDEX ix_crawl_jobs_status ON dbo.crawl_jobs (status);
-- Idempotency: at most one job per (website, client-supplied key).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_crawl_jobs_idem' AND object_id = OBJECT_ID(N'dbo.crawl_jobs'))
CREATE UNIQUE INDEX ux_crawl_jobs_idem
    ON dbo.crawl_jobs (website_id, idempotency_key) WHERE idempotency_key IS NOT NULL;
-- Duplicate-job prevention: at most one active (Pending/Running) job per website.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_crawl_jobs_active' AND object_id = OBJECT_ID(N'dbo.crawl_jobs'))
CREATE UNIQUE INDEX ux_crawl_jobs_active
    ON dbo.crawl_jobs (website_id) WHERE status IN (0, 1);

IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL
CREATE TABLE dbo.crawl_pages (
    id            UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    crawl_job_id  UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.crawl_jobs (id) ON DELETE CASCADE,
    url           NVARCHAR(2048)    NOT NULL,
    status        INT               NOT NULL DEFAULT 0,   -- CrawlPageStatus: Pending=0, Fetched=1, Failed=2
    status_code   INT               NULL,
    title         NVARCHAR(MAX)     NULL,
    content_hash  NVARCHAR(128)     NULL,
    depth         INT               NOT NULL DEFAULT 0,
    error         NVARCHAR(MAX)     NULL,
    fetched_at    DATETIMEOFFSET(7) NULL,
    created_at    DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_pages_job' AND object_id = OBJECT_ID(N'dbo.crawl_pages'))
CREATE INDEX ix_crawl_pages_job ON dbo.crawl_pages (crawl_job_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_pages_job_status' AND object_id = OBJECT_ID(N'dbo.crawl_pages'))
CREATE INDEX ix_crawl_pages_job_status ON dbo.crawl_pages (crawl_job_id, status);
