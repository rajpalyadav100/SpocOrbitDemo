/*
DG-ON-002 — Crawl Orchestration and Safe URL Discovery
SQL Server implementation; review before deployment.

Logical mapping:
SEO_AuditRuns           -> dbo.crawl_jobs (REUSE/EXTEND)
SEO_AuditConfigurations -> dbo.seo_audit_configurations (BUILD if no equivalent exists)
SEO_AuditPages          -> dbo.crawl_pages (REUSE/EXTEND)

Does not create duplicate audit-run or audit-page tables.
*/
SET XACT_ABORT ON;
BEGIN TRY
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.websites', N'U') IS NULL THROW 51001, 'Required dbo.websites table not found.', 1;
IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NULL THROW 51002, 'Required dbo.crawl_jobs table not found.', 1;
IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL THROW 51003, 'Required dbo.crawl_pages table not found.', 1;

/* 1. Configuration table */
IF OBJECT_ID(N'dbo.seo_audit_configurations', N'U') IS NULL
BEGIN
 CREATE TABLE dbo.seo_audit_configurations
 (
  id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_seo_audit_configurations_id DEFAULT NEWSEQUENTIALID(),
  organization_id UNIQUEIDENTIFIER NOT NULL,
  website_id UNIQUEIDENTIFIER NOT NULL,
  name NVARCHAR(150) NOT NULL,
  max_pages INT NOT NULL CONSTRAINT DF_seo_audit_configurations_max_pages DEFAULT (5000),
  max_depth INT NOT NULL CONSTRAINT DF_seo_audit_configurations_max_depth DEFAULT (5),
  time_limit_seconds INT NOT NULL CONSTRAINT DF_seo_audit_configurations_time DEFAULT (3600),
  max_page_size_bytes BIGINT NOT NULL CONSTRAINT DF_seo_audit_configurations_size DEFAULT (10485760),
  max_concurrency INT NOT NULL CONSTRAINT DF_seo_audit_configurations_concurrency DEFAULT (10),
  requests_per_host_second DECIMAL(8,3) NOT NULL CONSTRAINT DF_seo_audit_configurations_rate DEFAULT (2.000),
  discover_homepage BIT NOT NULL CONSTRAINT DF_seo_audit_configurations_home DEFAULT (1),
  discover_sitemap BIT NOT NULL CONSTRAINT DF_seo_audit_configurations_sitemap DEFAULT (1),
  discover_seed_urls BIT NOT NULL CONSTRAINT DF_seo_audit_configurations_seed DEFAULT (1),
  seed_urls_json NVARCHAR(MAX) NULL,
  allowed_domains_json NVARCHAR(MAX) NULL,
  respect_robots_txt BIT NOT NULL CONSTRAINT DF_seo_audit_configurations_robots DEFAULT (1),
  follow_redirects BIT NOT NULL CONSTRAINT DF_seo_audit_configurations_redirects DEFAULT (1),
  rule_set_version NVARCHAR(40) NULL,
  is_default BIT NOT NULL CONSTRAINT DF_seo_audit_configurations_default DEFAULT (0),
  is_active BIT NOT NULL CONSTRAINT DF_seo_audit_configurations_active DEFAULT (1),
  created_by UNIQUEIDENTIFIER NULL,
  created_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_configurations_created DEFAULT SYSDATETIMEOFFSET(),
  updated_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_configurations_updated DEFAULT SYSDATETIMEOFFSET(),
  CONSTRAINT PK_seo_audit_configurations PRIMARY KEY (id),
  CONSTRAINT FK_seo_audit_configurations_websites FOREIGN KEY (website_id) REFERENCES dbo.websites(id),
  CONSTRAINT CK_seo_audit_configurations_limits CHECK
   (max_pages BETWEEN 1 AND 100000 AND max_depth BETWEEN 0 AND 100
    AND time_limit_seconds BETWEEN 1 AND 86400
    AND max_page_size_bytes BETWEEN 1024 AND 1073741824
    AND max_concurrency BETWEEN 1 AND 100
    AND requests_per_host_second > 0 AND requests_per_host_second <= 100),
  CONSTRAINT CK_seo_audit_configurations_seed_json CHECK (seed_urls_json IS NULL OR ISJSON(seed_urls_json)=1),
  CONSTRAINT CK_seo_audit_configurations_domains_json CHECK (allowed_domains_json IS NULL OR ISJSON(allowed_domains_json)=1)
 );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.seo_audit_configurations') AND name=N'IX_seo_audit_configurations_org_website_active')
 CREATE INDEX IX_seo_audit_configurations_org_website_active
 ON dbo.seo_audit_configurations(organization_id, website_id, is_active);

/* 2. Audit runs: extend existing crawl_jobs only */
IF COL_LENGTH(N'dbo.crawl_jobs', N'audit_configuration_id') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD audit_configuration_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.crawl_jobs', N'pages_discovered') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD pages_discovered INT NOT NULL CONSTRAINT DF_crawl_jobs_pages_discovered DEFAULT (0);
IF COL_LENGTH(N'dbo.crawl_jobs', N'pages_queued') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD pages_queued INT NOT NULL CONSTRAINT DF_crawl_jobs_pages_queued DEFAULT (0);
IF COL_LENGTH(N'dbo.crawl_jobs', N'pages_skipped') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD pages_skipped INT NOT NULL CONSTRAINT DF_crawl_jobs_pages_skipped DEFAULT (0);
IF COL_LENGTH(N'dbo.crawl_jobs', N'pages_failed') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD pages_failed INT NOT NULL CONSTRAINT DF_crawl_jobs_pages_failed DEFAULT (0);
IF COL_LENGTH(N'dbo.crawl_jobs', N'cancelled_at') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD cancelled_at DATETIMEOFFSET NULL;
IF COL_LENGTH(N'dbo.crawl_jobs', N'crawl_source_summary') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD crawl_source_summary NVARCHAR(500) NULL;
IF COL_LENGTH(N'dbo.crawl_jobs', N'rule_set_version') IS NULL
 ALTER TABLE dbo.crawl_jobs ADD rule_set_version NVARCHAR(40) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'dbo.crawl_jobs') AND name=N'FK_crawl_jobs_seo_audit_configurations')
BEGIN
 /* Dynamic SQL: columns added earlier in this batch are not visible to the batch compiler (error 207). */
 EXEC sp_executesql N'
 IF NOT EXISTS
 (
  SELECT 1 FROM dbo.crawl_jobs j
  LEFT JOIN dbo.seo_audit_configurations c ON c.id=j.audit_configuration_id
  WHERE j.audit_configuration_id IS NOT NULL AND c.id IS NULL
 )
 ALTER TABLE dbo.crawl_jobs WITH CHECK ADD CONSTRAINT FK_crawl_jobs_seo_audit_configurations
 FOREIGN KEY (audit_configuration_id) REFERENCES dbo.seo_audit_configurations(id);';
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.crawl_jobs') AND name=N'IX_crawl_jobs_website_status_requested')
 CREATE INDEX IX_crawl_jobs_website_status_requested ON dbo.crawl_jobs(website_id, status, requested_at DESC);

/* 3. Audit pages: extend existing crawl_pages only */
IF COL_LENGTH(N'dbo.crawl_pages', N'discovery_source') IS NULL
 ALTER TABLE dbo.crawl_pages ADD discovery_source NVARCHAR(30) NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'final_url') IS NULL
 ALTER TABLE dbo.crawl_pages ADD final_url NVARCHAR(MAX) NULL; /* NVARCHAR(4096) is invalid: max fixed size is 4000 */
IF COL_LENGTH(N'dbo.crawl_pages', N'redirect_chain_json') IS NULL
 ALTER TABLE dbo.crawl_pages ADD redirect_chain_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'content_type') IS NULL
 ALTER TABLE dbo.crawl_pages ADD content_type NVARCHAR(200) NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'response_bytes') IS NULL
 ALTER TABLE dbo.crawl_pages ADD response_bytes BIGINT NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'discovered_at') IS NULL
 ALTER TABLE dbo.crawl_pages ADD discovered_at DATETIMEOFFSET NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'queued_at') IS NULL
 ALTER TABLE dbo.crawl_pages ADD queued_at DATETIMEOFFSET NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'completed_at') IS NULL
 ALTER TABLE dbo.crawl_pages ADD completed_at DATETIMEOFFSET NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'skipped_reason') IS NULL
 ALTER TABLE dbo.crawl_pages ADD skipped_reason NVARCHAR(300) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.crawl_pages') AND name=N'IX_crawl_pages_status_discovered')
 EXEC sp_executesql N'CREATE INDEX IX_crawl_pages_status_discovered
 ON dbo.crawl_pages(status, discovered_at DESC) INCLUDE (crawl_job_id, url);';

COMMIT TRANSACTION;

SELECT t.name AS table_name, c.column_id, c.name AS column_name,
 TYPE_NAME(c.user_type_id) AS data_type, c.max_length, c.is_nullable
FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id
WHERE t.schema_id=SCHEMA_ID(N'dbo')
 AND t.name IN (N'seo_audit_configurations', N'crawl_jobs', N'crawl_pages')
ORDER BY t.name, c.column_id;

END TRY
BEGIN CATCH
 IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
GO
