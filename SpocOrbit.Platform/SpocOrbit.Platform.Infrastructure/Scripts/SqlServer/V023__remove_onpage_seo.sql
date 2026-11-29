-- BE-ON-REMOVE-001: removes the On-Page SEO schema (the module is being rebuilt from scratch). Forward-only and idempotent; V021-V038 stay as history.
-- Drops every dbo.onpage_* table (their triggers go with them), deletes the onpage_* plan feature rows and the On-Page columns that V026/V030 added to
-- dbo.crawl_pages. The legacy crawler, accessibility and comparison code only use the base crawl_pages columns. Take a database backup before applying: the drops
-- cannot be undone. usage_events history is left untouched.
DECLARE @sql NVARCHAR(MAX) = N'';

-- 1. Foreign keys owned by On-Page tables or pointing at them (so the tables can be dropped in any order).
SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(pt.schema_id)) + N'.' + QUOTENAME(pt.name) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(10)
FROM sys.foreign_keys fk
JOIN sys.tables pt ON pt.object_id = fk.parent_object_id
JOIN sys.tables rt ON rt.object_id = fk.referenced_object_id
WHERE (pt.schema_id = SCHEMA_ID(N'dbo') AND pt.name LIKE N'onpage[_]%')
   OR (rt.schema_id = SCHEMA_ID(N'dbo') AND rt.name LIKE N'onpage[_]%');

-- 2. On-Page tables.
SELECT @sql += N'DROP TABLE dbo.' + QUOTENAME(t.name) + N';' + CHAR(10)
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'dbo') AND t.name LIKE N'onpage[_]%';

IF LEN(@sql) > 0 EXEC sp_executesql @sql;

-- 3. On-Page plan feature rows (onpage_access, onpage_audit, ... onpage_performance_measurements).
IF OBJECT_ID(N'dbo.plan_features', N'U') IS NOT NULL
    DELETE FROM dbo.plan_features WHERE feature_code LIKE N'onpage[_]%';

-- 4. On-Page columns on dbo.crawl_pages (V026 frontier columns, V030 in_sitemap): indexes and the check constraint first, then defaults, then columns.
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_crawl_pages_job_urlhash' AND object_id = OBJECT_ID(N'dbo.crawl_pages'))
    DROP INDEX ux_crawl_pages_job_urlhash ON dbo.crawl_pages;

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_crawl_pages_frontier' AND object_id = OBJECT_ID(N'dbo.crawl_pages'))
    DROP INDEX ix_crawl_pages_frontier ON dbo.crawl_pages;

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_crawl_pages_frontier_status' AND parent_object_id = OBJECT_ID(N'dbo.crawl_pages'))
    ALTER TABLE dbo.crawl_pages DROP CONSTRAINT ck_crawl_pages_frontier_status;

SET @sql = N'';
SELECT @sql += N'ALTER TABLE dbo.crawl_pages DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';' + CHAR(10)
FROM sys.default_constraints dc
JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
WHERE dc.parent_object_id = OBJECT_ID(N'dbo.crawl_pages')
  AND c.name IN (N'attempt_count', N'in_sitemap');

SELECT @sql += N'ALTER TABLE dbo.crawl_pages DROP COLUMN ' + QUOTENAME(c.name) + N';' + CHAR(10)
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'dbo.crawl_pages')
  AND c.name IN (N'url_hash', N'host', N'source', N'parent_page_id', N'discovered_url', N'frontier_status', N'skip_reason', N'failure_reason',
                 N'attempt_count', N'next_attempt_at', N'lease_expires_at', N'content_type', N'final_url', N'bytes_read', N'response_time_ms',
                 N'robots_rule', N'in_sitemap');

IF LEN(@sql) > 0 EXEC sp_executesql @sql;
