-- Task: DG-ON-002 — On-Page SEO Audit and Crawl Integration
-- Database: Existing unified SpocOrbit / DevGrowth SQL Server database.
-- Reuse existing tables: dbo.websites, dbo.crawl_schedules, dbo.crawl_jobs, dbo.crawl_pages.
-- No duplicate SEO_AuditRuns, SEO_AuditPages or crawl tables are created.
-- This script validates the schema, adds missing indexes, and adds safe FKs only
-- when referenced records exist. Review application enum mappings before deployment.

SET NOCOUNT ON;
GO

PRINT 'DG-ON-002: Audit and crawl integration started.';
GO

-- 1. Validate required tables and columns.
IF OBJECT_ID(N'dbo.websites', N'U') IS NULL
    THROW 51001, 'Required table dbo.websites was not found.', 1;
IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NULL
    THROW 51002, 'Required table dbo.crawl_schedules was not found.', 1;
IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NULL
    THROW 51003, 'Required table dbo.crawl_jobs was not found.', 1;
IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL
    THROW 51004, 'Required table dbo.crawl_pages was not found.', 1;

IF COL_LENGTH(N'dbo.websites', N'id') IS NULL
   OR COL_LENGTH(N'dbo.websites', N'organization_id') IS NULL
   OR COL_LENGTH(N'dbo.websites', N'url') IS NULL
    THROW 51005, 'dbo.websites is missing required columns.', 1;

IF COL_LENGTH(N'dbo.crawl_schedules', N'id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_schedules', N'website_id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_schedules', N'organization_id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_schedules', N'frequency') IS NULL
   OR COL_LENGTH(N'dbo.crawl_schedules', N'enabled') IS NULL
   OR COL_LENGTH(N'dbo.crawl_schedules', N'next_run_at') IS NULL
   OR COL_LENGTH(N'dbo.crawl_schedules', N'last_run_at') IS NULL
    THROW 51006, 'dbo.crawl_schedules is missing required columns.', 1;

IF COL_LENGTH(N'dbo.crawl_jobs', N'id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'website_id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'organization_id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'schedule_id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'status') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'idempotency_key') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'requested_at') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'started_at') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'completed_at') IS NULL
   OR COL_LENGTH(N'dbo.crawl_jobs', N'pages_crawled') IS NULL
    THROW 51007, 'dbo.crawl_jobs is missing required columns.', 1;

IF COL_LENGTH(N'dbo.crawl_pages', N'id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_pages', N'crawl_job_id') IS NULL
   OR COL_LENGTH(N'dbo.crawl_pages', N'url') IS NULL
   OR COL_LENGTH(N'dbo.crawl_pages', N'status') IS NULL
   OR COL_LENGTH(N'dbo.crawl_pages', N'status_code') IS NULL
   OR COL_LENGTH(N'dbo.crawl_pages', N'fetched_at') IS NULL
    THROW 51008, 'dbo.crawl_pages is missing required columns.', 1;
GO

-- 2. Crawl job history by website.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.crawl_jobs') AND name = N'IX_crawl_jobs_website_requested_at')
BEGIN
    CREATE NONCLUSTERED INDEX IX_crawl_jobs_website_requested_at
        ON dbo.crawl_jobs (website_id, requested_at DESC)
        INCLUDE (organization_id, schedule_id, status, started_at, completed_at, pages_crawled);
END;
GO

-- 3. Crawl job queue/status lookup by organization.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.crawl_jobs') AND name = N'IX_crawl_jobs_organization_status_requested_at')
BEGIN
    CREATE NONCLUSTERED INDEX IX_crawl_jobs_organization_status_requested_at
        ON dbo.crawl_jobs (organization_id, status, requested_at DESC)
        INCLUDE (website_id, schedule_id, completed_at, pages_crawled);
END;
GO

-- 4. Ensure idempotency keys are unique when supplied.
IF EXISTS (
    SELECT idempotency_key FROM dbo.crawl_jobs
    WHERE idempotency_key IS NOT NULL
    GROUP BY idempotency_key HAVING COUNT_BIG(*) > 1
)
    PRINT 'WARNING: Duplicate idempotency keys exist. Unique index was not created.';
ELSE IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.crawl_jobs') AND name = N'UX_crawl_jobs_idempotency_key')
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UX_crawl_jobs_idempotency_key
        ON dbo.crawl_jobs (idempotency_key)
        WHERE idempotency_key IS NOT NULL;
END;
GO

-- 5. Find due schedules efficiently.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.crawl_schedules') AND name = N'IX_crawl_schedules_enabled_next_run')
BEGIN
    CREATE NONCLUSTERED INDEX IX_crawl_schedules_enabled_next_run
        ON dbo.crawl_schedules (enabled, next_run_at)
        INCLUDE (website_id, organization_id, frequency, last_run_at);
END;
GO

-- 6. Crawl pages by job and URL.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.crawl_pages') AND name = N'IX_crawl_pages_job_url')
BEGIN
    CREATE NONCLUSTERED INDEX IX_crawl_pages_job_url
        ON dbo.crawl_pages (crawl_job_id, url)
        INCLUDE (status, status_code, title, depth, fetched_at);
END;
GO

-- 7. Crawl page processing by job and status.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.crawl_pages') AND name = N'IX_crawl_pages_job_status')
BEGIN
    CREATE NONCLUSTERED INDEX IX_crawl_pages_job_status
        ON dbo.crawl_pages (crawl_job_id, status)
        INCLUDE (url, status_code, fetched_at, a11y_status);
END;
GO

-- 8. Add relationships only if no orphan records exist. No cascading deletes.
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_crawl_schedules_websites' AND parent_object_id = OBJECT_ID(N'dbo.crawl_schedules'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.crawl_schedules cs LEFT JOIN dbo.websites w ON w.id = cs.website_id WHERE w.id IS NULL)
        PRINT 'WARNING: Orphan crawl_schedules.website_id values exist. FK skipped.';
    ELSE
    BEGIN
        ALTER TABLE dbo.crawl_schedules WITH CHECK ADD CONSTRAINT FK_crawl_schedules_websites
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
        ALTER TABLE dbo.crawl_schedules CHECK CONSTRAINT FK_crawl_schedules_websites;
    END
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_crawl_jobs_websites' AND parent_object_id = OBJECT_ID(N'dbo.crawl_jobs'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.crawl_jobs cj LEFT JOIN dbo.websites w ON w.id = cj.website_id WHERE w.id IS NULL)
        PRINT 'WARNING: Orphan crawl_jobs.website_id values exist. FK skipped.';
    ELSE
    BEGIN
        ALTER TABLE dbo.crawl_jobs WITH CHECK ADD CONSTRAINT FK_crawl_jobs_websites
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
        ALTER TABLE dbo.crawl_jobs CHECK CONSTRAINT FK_crawl_jobs_websites;
    END
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_crawl_jobs_crawl_schedules' AND parent_object_id = OBJECT_ID(N'dbo.crawl_jobs'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.crawl_jobs cj LEFT JOIN dbo.crawl_schedules cs ON cs.id = cj.schedule_id WHERE cj.schedule_id IS NOT NULL AND cs.id IS NULL)
        PRINT 'WARNING: Orphan crawl_jobs.schedule_id values exist. FK skipped.';
    ELSE
    BEGIN
        ALTER TABLE dbo.crawl_jobs WITH CHECK ADD CONSTRAINT FK_crawl_jobs_crawl_schedules
            FOREIGN KEY (schedule_id) REFERENCES dbo.crawl_schedules(id);
        ALTER TABLE dbo.crawl_jobs CHECK CONSTRAINT FK_crawl_jobs_crawl_schedules;
    END
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_crawl_pages_crawl_jobs' AND parent_object_id = OBJECT_ID(N'dbo.crawl_pages'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.crawl_pages cp LEFT JOIN dbo.crawl_jobs cj ON cj.id = cp.crawl_job_id WHERE cj.id IS NULL)
        PRINT 'WARNING: Orphan crawl_pages.crawl_job_id values exist. FK skipped.';
    ELSE
    BEGIN
        ALTER TABLE dbo.crawl_pages WITH CHECK ADD CONSTRAINT FK_crawl_pages_crawl_jobs
            FOREIGN KEY (crawl_job_id) REFERENCES dbo.crawl_jobs(id);
        ALTER TABLE dbo.crawl_pages CHECK CONSTRAINT FK_crawl_pages_crawl_jobs;
    END
END;
GO

-- 9. Final schema verification output.
SELECT
    s.name AS SchemaName,
    t.name AS TableName,
    c.column_id AS ColumnOrdinal,
    c.name AS ColumnName,
    TYPE_NAME(c.user_type_id) AS DataType,
    c.max_length AS MaxLength,
    c.is_nullable AS IsNullable
FROM sys.tables t
INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
INNER JOIN sys.columns c ON c.object_id = t.object_id
WHERE t.name IN (N'websites', N'crawl_schedules', N'crawl_jobs', N'crawl_pages')
ORDER BY t.name, c.column_id;
GO

PRINT 'DG-ON-002: Audit and crawl integration completed.';
GO
