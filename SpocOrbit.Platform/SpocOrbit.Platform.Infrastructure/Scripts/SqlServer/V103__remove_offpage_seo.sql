-- OFF-REMOVE-001: removes the Off-Page SEO schema (the module is being rebuilt step by step after On-Page SEO). Forward-only and idempotent;
-- V052-V080 stay as history (they are recorded in schema_migrations by full name). Same approach as V023 (BE-ON-REMOVE-001).
-- Drops every dbo.off_page_* table (their triggers go with them), the DG-OFF-002 provider framework tables (SEO_DataProviders,
-- SEO_ProviderConnections; no remaining code reads them) and the offpage_seo plan feature rows.
-- Left untouched on purpose: On-Page tables (seo_*, crawl_*, cms_*, fix_*, ...), seo_ai_usage_logs (On-Page recommendations),
-- usage_events history and report_deliveries history (old BacklinkAlert rows still read back via the kept enum value).
-- Take a database backup before applying: the drops cannot be undone.
DECLARE @sql NVARCHAR(MAX) = N'';

-- 1. Foreign keys owned by Off-Page tables or pointing at them (so the tables can be dropped in any order).
SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(pt.schema_id)) + N'.' + QUOTENAME(pt.name) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(10)
FROM sys.foreign_keys fk
JOIN sys.tables pt ON pt.object_id = fk.parent_object_id
JOIN sys.tables rt ON rt.object_id = fk.referenced_object_id
WHERE (pt.schema_id = SCHEMA_ID(N'dbo') AND (pt.name LIKE N'off[_]page[_]%' OR pt.name IN (N'SEO_DataProviders', N'SEO_ProviderConnections')))
   OR (rt.schema_id = SCHEMA_ID(N'dbo') AND (rt.name LIKE N'off[_]page[_]%' OR rt.name IN (N'SEO_DataProviders', N'SEO_ProviderConnections')));

-- 2. Off-Page tables.
SELECT @sql += N'DROP TABLE dbo.' + QUOTENAME(t.name) + N';' + CHAR(10)
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'dbo')
  AND (t.name LIKE N'off[_]page[_]%' OR t.name IN (N'SEO_DataProviders', N'SEO_ProviderConnections'));

IF LEN(@sql) > 0 EXEC sp_executesql @sql;

-- 3. Off-Page plan feature rows (V052).
IF OBJECT_ID(N'dbo.plan_features', N'U') IS NOT NULL
    DELETE FROM dbo.plan_features WHERE feature_code = N'offpage_seo';
