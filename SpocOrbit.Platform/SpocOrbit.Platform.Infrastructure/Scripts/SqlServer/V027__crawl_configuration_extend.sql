/*
    DG-ON-002 (BE-ON-002) - Crawl orchestration: forward-only, additive, idempotent.

    Why this script exists:
      V025 created dbo.seo_audit_configurations with a narrow shape. V026's CREATE is guarded by
      "IF OBJECT_ID IS NULL", so on any database that applied V025 first the wider columns were never added.
      This script adds every missing column/constraint with COL_LENGTH / sys.* guards, so it is safe whether
      V026 ran in full or not. It also re-asserts the crawl_jobs / crawl_pages extension columns (no-ops when present)
      and adds the run snapshot (options_json) and worker lease (heartbeat_at) columns.

    Reused tables: dbo.websites, dbo.crawl_jobs, dbo.crawl_pages, dbo.crawl_schedules, dbo.seo_findings.
    No GO separators and no result sets (the embedded migrator splits on GO and runs one transaction per script).
    Rollback plan (manual, not automated): drop the added constraints/columns listed below; no data is rewritten.
*/
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.crawl_jobs', N'U') IS NULL THROW 51002, 'Required dbo.crawl_jobs table not found.', 1;
IF OBJECT_ID(N'dbo.crawl_pages', N'U') IS NULL THROW 51003, 'Required dbo.crawl_pages table not found.', 1;
IF OBJECT_ID(N'dbo.seo_audit_configurations', N'U') IS NULL THROW 51004, 'Required dbo.seo_audit_configurations table not found (V025).', 1;

/* ---------- 1. seo_audit_configurations: widen to the DG-ON-002 shape ---------- */
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'name') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD name NVARCHAR(150) NOT NULL
        CONSTRAINT DF_seo_audit_configurations_name DEFAULT (N'Default website crawl');
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'time_limit_seconds') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD time_limit_seconds INT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_time DEFAULT (900);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'max_page_size_bytes') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD max_page_size_bytes BIGINT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_size DEFAULT (1048576);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'max_concurrency') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD max_concurrency INT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_concurrency DEFAULT (4);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'requests_per_host_second') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD requests_per_host_second DECIMAL(8,3) NOT NULL
        CONSTRAINT DF_seo_audit_configurations_rate DEFAULT (2.000);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'discover_homepage') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD discover_homepage BIT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_home DEFAULT (1);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'discover_sitemap') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD discover_sitemap BIT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_sitemap DEFAULT (1);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'discover_seed_urls') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD discover_seed_urls BIT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_seed DEFAULT (1);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'seed_urls_json') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD seed_urls_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'allowed_domains_json') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD allowed_domains_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'follow_redirects') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD follow_redirects BIT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_redirects DEFAULT (1);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'rule_set_version') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD rule_set_version NVARCHAR(40) NULL;
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'is_default') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD is_default BIT NOT NULL
        CONSTRAINT DF_seo_audit_configurations_default DEFAULT (1);
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'created_by') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD created_by UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.seo_audit_configurations', N'updated_at') IS NULL
    ALTER TABLE dbo.seo_audit_configurations ADD updated_at DATETIMEOFFSET NOT NULL
        CONSTRAINT DF_seo_audit_configurations_updated DEFAULT SYSDATETIMEOFFSET();

/* Constraints reference columns added above, so they run as dynamic SQL (batch compile would raise error 207). */
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.seo_audit_configurations') AND name = N'CK_seo_audit_configurations_limits')
    EXEC sp_executesql N'ALTER TABLE dbo.seo_audit_configurations ADD CONSTRAINT CK_seo_audit_configurations_limits CHECK
        (max_pages BETWEEN 1 AND 100000 AND max_depth BETWEEN 0 AND 100
         AND time_limit_seconds BETWEEN 1 AND 86400
         AND max_page_size_bytes BETWEEN 1024 AND 1073741824
         AND max_concurrency BETWEEN 1 AND 100
         AND requests_per_host_second > 0 AND requests_per_host_second <= 100);';
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.seo_audit_configurations') AND name = N'CK_seo_audit_configurations_seed_json')
    EXEC sp_executesql N'ALTER TABLE dbo.seo_audit_configurations ADD CONSTRAINT CK_seo_audit_configurations_seed_json
        CHECK (seed_urls_json IS NULL OR ISJSON(seed_urls_json) = 1);';
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.seo_audit_configurations') AND name = N'CK_seo_audit_configurations_domains_json')
    EXEC sp_executesql N'ALTER TABLE dbo.seo_audit_configurations ADD CONSTRAINT CK_seo_audit_configurations_domains_json
        CHECK (allowed_domains_json IS NULL OR ISJSON(allowed_domains_json) = 1);';

/* Foreign key to websites only when no equivalent FK exists on website_id. */
IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_key_columns fkc
    WHERE fkc.parent_object_id = OBJECT_ID(N'dbo.seo_audit_configurations')
      AND fkc.parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'dbo.seo_audit_configurations'), N'website_id', 'ColumnId'))
    EXEC sp_executesql N'ALTER TABLE dbo.seo_audit_configurations ADD CONSTRAINT FK_seo_audit_configurations_websites
        FOREIGN KEY (website_id) REFERENCES dbo.websites(id);';

/* ---------- 2. crawl_jobs: run metadata (no-ops when V026 already ran) ---------- */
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
/* New in V027: immutable snapshot of the limits/sources/seeds the run was created with, and the worker lease. */
IF COL_LENGTH(N'dbo.crawl_jobs', N'options_json') IS NULL
    ALTER TABLE dbo.crawl_jobs ADD options_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.crawl_jobs', N'heartbeat_at') IS NULL
    ALTER TABLE dbo.crawl_jobs ADD heartbeat_at DATETIMEOFFSET NULL;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.crawl_jobs') AND name = N'CK_crawl_jobs_options_json')
    EXEC sp_executesql N'ALTER TABLE dbo.crawl_jobs ADD CONSTRAINT CK_crawl_jobs_options_json
        CHECK (options_json IS NULL OR ISJSON(options_json) = 1);';

/* ---------- 3. crawl_pages: discovery provenance and fetch metadata ---------- */
IF COL_LENGTH(N'dbo.crawl_pages', N'discovery_source') IS NULL
    ALTER TABLE dbo.crawl_pages ADD discovery_source NVARCHAR(30) NULL;
IF COL_LENGTH(N'dbo.crawl_pages', N'final_url') IS NULL
    ALTER TABLE dbo.crawl_pages ADD final_url NVARCHAR(MAX) NULL;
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

/* ---------- 4. Indexes (only when no index of that name exists) ---------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.crawl_jobs') AND name = N'IX_crawl_jobs_running_heartbeat')
    EXEC sp_executesql N'CREATE INDEX IX_crawl_jobs_running_heartbeat ON dbo.crawl_jobs(status, heartbeat_at) WHERE status = 1;';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.seo_findings') AND name = N'IX_seo_findings_crawl_job')
    EXEC sp_executesql N'CREATE INDEX IX_seo_findings_crawl_job ON dbo.seo_findings(crawl_job_id) WHERE crawl_job_id IS NOT NULL;';
