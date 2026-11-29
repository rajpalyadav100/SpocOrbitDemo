-- DG-CRAWL-XXX: crawl count accuracy and plan page-limit metrics. Additive, idempotent, sent as one batch.
-- New crawl_jobs counters are NULL for historical jobs ("not measured"); history is never rewritten.
-- crawl_pages.url_key (SHA-256 of the crawl identity key) is written for new rows only; the filtered unique index lets
-- the database reject a second row for the same page in one job without touching historical rows (url_key IS NULL).
-- Statements that reference columns added in this batch run through EXEC so the batch compiles before they exist.

IF COL_LENGTH(N'dbo.crawl_jobs', N'urls_found') IS NULL
ALTER TABLE dbo.crawl_jobs ADD urls_found INT NULL;

IF COL_LENGTH(N'dbo.crawl_jobs', N'urls_duplicate') IS NULL
ALTER TABLE dbo.crawl_jobs ADD urls_duplicate INT NULL;

IF COL_LENGTH(N'dbo.crawl_jobs', N'pages_skipped_limit') IS NULL
ALTER TABLE dbo.crawl_jobs ADD pages_skipped_limit INT NULL;

IF COL_LENGTH(N'dbo.crawl_jobs', N'page_limit') IS NULL
ALTER TABLE dbo.crawl_jobs ADD page_limit INT NULL;

IF COL_LENGTH(N'dbo.crawl_jobs', N'limit_reached') IS NULL
ALTER TABLE dbo.crawl_jobs ADD limit_reached BIT NULL;

IF COL_LENGTH(N'dbo.crawl_jobs', N'stop_reason') IS NULL
ALTER TABLE dbo.crawl_jobs ADD stop_reason NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.crawl_pages', N'url_key') IS NULL
ALTER TABLE dbo.crawl_pages ADD url_key BINARY(32) NULL;

-- Traceable backfill: the effective page limit each historical job ran with is its options_json snapshot (DG-ON-002).
EXEC (N'UPDATE dbo.crawl_jobs
      SET page_limit = TRY_CAST(JSON_VALUE(options_json, ''$.maxPages'') AS INT)
      WHERE page_limit IS NULL AND options_json IS NOT NULL AND ISJSON(options_json) = 1
        AND TRY_CAST(JSON_VALUE(options_json, ''$.maxPages'') AS INT) IS NOT NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_crawl_pages_job_urlkey' AND object_id = OBJECT_ID(N'dbo.crawl_pages'))
EXEC (N'CREATE UNIQUE INDEX ux_crawl_pages_job_urlkey ON dbo.crawl_pages (crawl_job_id, url_key) WHERE url_key IS NOT NULL');
