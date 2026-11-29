/*
 BE-ON-008 / DG-ON-008 - Sitemap audit processing: run queue and the columns V036 lacks (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 REUSE: dbo.seo_sitemap_audits and dbo.seo_sitemap_urls (V036__Sitemap_Analysis_SQL_Server_Schema, NOT edited), dbo.crawl_jobs / dbo.crawl_pages,
 dbo.SEO_PageFacts (canonical, robots meta), dbo.seo_findings (issues, deduplicated by (website_id, fingerprint)).
 No new issue, crawl, website or scheduler table is created, nothing is deleted and no cascading rules are added, so historical audits stay available.

 This script only adds:
   1. dbo.seo_sitemap_runs      run queue (Pending/Running) and immutable per-run snapshot (results_json), one active run per audit
   2. seo_sitemap_audits        parent_sitemap_audit_id, discovery_source, discovered_at, validation_status, warning_url_count
   3. seo_sitemap_urls          normalized_url, canonical_match_status, is_found_in_crawl, last_crawled_at, issue_count
   4. seo_sitemap_urls          validation_status check widened with 'Warning' (relaxing change; replaces the V036 check by a named v2 check)

 Mapping of the story columns onto V036 (reused, not duplicated):
   total_urls -> discovered_url_count, valid_urls -> valid_url_count, error_count -> invalid_url_count, file_size_bytes -> response_bytes,
   last_modified -> sitemap_last_modified, url -> loc_url, crawl_status_code -> http_status_code, indexability_status -> is_indexable (1 Indexable,
   0 Noindex, NULL Unknown), validation_message -> validation_error, processed_at -> completed_at.

 ROLLBACK (manual, only if no data must be kept; applied scripts are never edited):
   DROP TABLE dbo.seo_sitemap_runs;
   ALTER TABLE dbo.seo_sitemap_urls DROP CONSTRAINT CK_seo_sitemap_urls_validation_status_v2;
   then drop the added columns (and their DF_/FK_ constraints) listed above. Existing V036 columns are untouched, so the application keeps working.
*/

SET NOCOUNT ON;

-- 1. Run queue and snapshot.
IF OBJECT_ID(N'dbo.seo_sitemap_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_sitemap_runs
    (
        id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_sitemap_runs PRIMARY KEY,
        organization_id  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_sitemap_runs_org REFERENCES dbo.organizations (id),
        website_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_sitemap_runs_website REFERENCES dbo.websites (id),
        crawl_job_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_sitemap_runs_job REFERENCES dbo.crawl_jobs (id),
        rule_set_version NVARCHAR(40)      NOT NULL,
        status           NVARCHAR(30)      NOT NULL,
        phase            NVARCHAR(30)      NULL,
        sitemap_count    INT               NOT NULL CONSTRAINT DF_seo_sitemap_runs_sitemaps DEFAULT 0,
        issue_count      INT               NOT NULL CONSTRAINT DF_seo_sitemap_runs_issues DEFAULT 0,
        results_json     NVARCHAR(MAX)     NULL,
        error_code       NVARCHAR(100)     NULL,
        requested_at     DATETIMEOFFSET(7) NOT NULL,
        claimed_at       DATETIMEOFFSET(7) NULL,
        started_at       DATETIMEOFFSET(7) NULL,
        completed_at     DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_sitemap_runs_status CHECK (status IN (N'Pending', N'Running', N'Completed', N'CompletedWithErrors', N'Failed')),
        CONSTRAINT CK_seo_sitemap_runs_counts CHECK (sitemap_count >= 0 AND issue_count >= 0),
        CONSTRAINT CK_seo_sitemap_runs_results_json CHECK (results_json IS NULL OR ISJSON(results_json) = 1)
    );
END;

-- Idempotent submission: only one active (Pending/Running) run per audit.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_sitemap_runs_active_job' AND object_id = OBJECT_ID(N'dbo.seo_sitemap_runs'))
    CREATE UNIQUE INDEX UX_seo_sitemap_runs_active_job ON dbo.seo_sitemap_runs (crawl_job_id)
        WHERE status IN (N'Pending', N'Running');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_sitemap_runs_job_completed' AND object_id = OBJECT_ID(N'dbo.seo_sitemap_runs'))
    CREATE INDEX IX_seo_sitemap_runs_job_completed ON dbo.seo_sitemap_runs (organization_id, website_id, crawl_job_id, completed_at DESC)
        INCLUDE (status, issue_count);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_sitemap_runs_queue' AND object_id = OBJECT_ID(N'dbo.seo_sitemap_runs'))
    CREATE INDEX IX_seo_sitemap_runs_queue ON dbo.seo_sitemap_runs (status, requested_at)
        WHERE status IN (N'Pending', N'Running');

-- 2. Sitemap file columns (nested indexes, discovery evidence, file-level validation outcome).
IF COL_LENGTH(N'dbo.seo_sitemap_audits', N'parent_sitemap_audit_id') IS NULL
    ALTER TABLE dbo.seo_sitemap_audits ADD parent_sitemap_audit_id UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_audits', N'discovery_source') IS NULL
    ALTER TABLE dbo.seo_sitemap_audits ADD discovery_source NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_audits', N'discovered_at') IS NULL
    ALTER TABLE dbo.seo_sitemap_audits ADD discovered_at DATETIMEOFFSET(7) NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_audits', N'validation_status') IS NULL
    ALTER TABLE dbo.seo_sitemap_audits ADD validation_status NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_audits', N'warning_url_count') IS NULL
    ALTER TABLE dbo.seo_sitemap_audits ADD warning_url_count INT NOT NULL CONSTRAINT DF_seo_sitemap_audits_warning DEFAULT (0);

-- New columns cannot be referenced in the batch that adds them, so the constraint that uses one is created with dynamic SQL.
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_seo_sitemap_audits_parent' AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_audits'))
    EXEC (N'ALTER TABLE dbo.seo_sitemap_audits WITH CHECK ADD CONSTRAINT FK_seo_sitemap_audits_parent
            FOREIGN KEY (parent_sitemap_audit_id) REFERENCES dbo.seo_sitemap_audits (id)');

-- 3. Sitemap URL columns (comparison with the crawl).
IF COL_LENGTH(N'dbo.seo_sitemap_urls', N'normalized_url') IS NULL
    ALTER TABLE dbo.seo_sitemap_urls ADD normalized_url NVARCHAR(MAX) NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_urls', N'canonical_match_status') IS NULL
    ALTER TABLE dbo.seo_sitemap_urls ADD canonical_match_status NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_urls', N'is_found_in_crawl') IS NULL
    ALTER TABLE dbo.seo_sitemap_urls ADD is_found_in_crawl BIT NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_urls', N'last_crawled_at') IS NULL
    ALTER TABLE dbo.seo_sitemap_urls ADD last_crawled_at DATETIMEOFFSET(7) NULL;

IF COL_LENGTH(N'dbo.seo_sitemap_urls', N'issue_count') IS NULL
    ALTER TABLE dbo.seo_sitemap_urls ADD issue_count INT NOT NULL CONSTRAINT DF_seo_sitemap_urls_issue_count DEFAULT (0);

-- 4. URL validation status now also allows 'Warning' (the V036 check only allowed Pending/Valid/Invalid/Error/Skipped).
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_seo_sitemap_urls_validation_status_v2' AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_urls'))
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_seo_sitemap_urls_validation_status' AND parent_object_id = OBJECT_ID(N'dbo.seo_sitemap_urls'))
        ALTER TABLE dbo.seo_sitemap_urls DROP CONSTRAINT CK_seo_sitemap_urls_validation_status;

    ALTER TABLE dbo.seo_sitemap_urls WITH CHECK ADD CONSTRAINT CK_seo_sitemap_urls_validation_status_v2
        CHECK (validation_status IN (N'Pending', N'Valid', N'Warning', N'Invalid', N'Error', N'Skipped'));
END;
