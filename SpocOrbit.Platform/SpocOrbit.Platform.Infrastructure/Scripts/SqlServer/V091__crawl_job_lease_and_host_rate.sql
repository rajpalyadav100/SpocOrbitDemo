-- GAP-15: crawl runner safety. Additive, idempotent, one batch; applied scripts are not edited.
-- crawl_jobs.lease_owner / lease_until: the claiming runner's token and lease. A Running job is reclaimed only once its lease
--   has expired (UPDLOCK, READPAST claim), and every runner write is guarded by lease_owner, so a job never has two writers.
--   NULL for jobs claimed before GAP-15 (the claim then falls back to heartbeat_at + the stale window).
-- crawl_host_rate_slots: shared per-host request pacing for every runner process. NOT tenant data: a target host is paced
--   across all organizations on purpose (politeness), so the table has no organization_id.

IF COL_LENGTH(N'dbo.crawl_jobs', N'lease_owner') IS NULL
ALTER TABLE dbo.crawl_jobs ADD lease_owner UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.crawl_jobs', N'lease_until') IS NULL
ALTER TABLE dbo.crawl_jobs ADD lease_until DATETIMEOFFSET(7) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_crawl_jobs_running_lease' AND object_id = OBJECT_ID(N'dbo.crawl_jobs'))
EXEC (N'CREATE INDEX IX_crawl_jobs_running_lease ON dbo.crawl_jobs (status, lease_until) WHERE status = 1');

IF OBJECT_ID(N'dbo.crawl_host_rate_slots', N'U') IS NULL
CREATE TABLE dbo.crawl_host_rate_slots
(
    host_key      NVARCHAR(255)     NOT NULL CONSTRAINT PK_crawl_host_rate_slots PRIMARY KEY,
    next_slot_at  DATETIMEOFFSET(3) NOT NULL,
    updated_at    DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_crawl_host_rate_slots_updated DEFAULT SYSDATETIMEOFFSET()
);
