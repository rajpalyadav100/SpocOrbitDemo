/*
 DG-ON-006 - Content Quality and Page Relevance analysis (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 REUSE: dbo.seo_page_content_analysis (V034, per-page metrics), dbo.SEO_PageFacts (extracted main text, headings, structured data),
 dbo.crawl_jobs / dbo.crawl_pages, dbo.seo_findings (issues, deduplicated by (website_id, fingerprint)), dbo.fix_recommendations.
 V034 is NOT edited. No new issue or recommendation table is created.

 This script only adds:
   1. columns on dbo.seo_page_content_analysis   content_type, similarity_group_id, quality_score
   2. an organization-scoped read index           (organization_id, website_id, crawl_job_id)
   3. dbo.seo_content_analysis_runs               one immutable snapshot per run; also the run queue (Pending/Running);
                                                  keeps audit-scoped totals, affected pages and similarity pairs stable
   4. a filtered unique index                     at most one Pending/Running run per audit (idempotent submission)
*/

SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.seo_page_content_analysis', N'content_type') IS NULL
    ALTER TABLE dbo.seo_page_content_analysis ADD content_type NVARCHAR(50) NULL;

IF COL_LENGTH(N'dbo.seo_page_content_analysis', N'similarity_group_id') IS NULL
    ALTER TABLE dbo.seo_page_content_analysis ADD similarity_group_id UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.seo_page_content_analysis', N'quality_score') IS NULL
    ALTER TABLE dbo.seo_page_content_analysis ADD quality_score DECIMAL(5,2) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_content_analysis_org_website_job' AND object_id = OBJECT_ID(N'dbo.seo_page_content_analysis'))
    CREATE INDEX IX_seo_page_content_analysis_org_website_job ON dbo.seo_page_content_analysis (organization_id, website_id, crawl_job_id);

IF OBJECT_ID(N'dbo.seo_content_analysis_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_content_analysis_runs
    (
        id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_content_analysis_runs PRIMARY KEY,
        organization_id  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_content_analysis_runs_org REFERENCES dbo.organizations (id),
        website_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_content_analysis_runs_website REFERENCES dbo.websites (id) ON DELETE CASCADE,
        crawl_job_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_content_analysis_runs_job REFERENCES dbo.crawl_jobs (id),
        rule_set_version NVARCHAR(40)      NOT NULL,
        status           NVARCHAR(30)      NOT NULL,
        pages_analyzed   INT               NOT NULL CONSTRAINT DF_seo_content_analysis_runs_pages DEFAULT 0,
        issue_count      INT               NOT NULL CONSTRAINT DF_seo_content_analysis_runs_issues DEFAULT 0,
        results_json     NVARCHAR(MAX)     NULL,
        error_code       NVARCHAR(100)     NULL,
        requested_at     DATETIMEOFFSET(7) NOT NULL,
        claimed_at       DATETIMEOFFSET(7) NULL,
        started_at       DATETIMEOFFSET(7) NULL,
        completed_at     DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_content_analysis_runs_status CHECK (status IN (N'Pending', N'Running', N'Completed', N'CompletedWithErrors', N'Failed')),
        CONSTRAINT CK_seo_content_analysis_runs_counts CHECK (pages_analyzed >= 0 AND issue_count >= 0),
        CONSTRAINT CK_seo_content_analysis_runs_results_json CHECK (results_json IS NULL OR ISJSON(results_json) = 1)
    );
END;

-- Idempotent submission: only one active (Pending/Running) run per audit.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_content_analysis_runs_active_job' AND object_id = OBJECT_ID(N'dbo.seo_content_analysis_runs'))
    CREATE UNIQUE INDEX UX_seo_content_analysis_runs_active_job ON dbo.seo_content_analysis_runs (crawl_job_id)
        WHERE status IN (N'Pending', N'Running');

-- Reads: latest completed run per audit and website history.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_content_analysis_runs_job_completed' AND object_id = OBJECT_ID(N'dbo.seo_content_analysis_runs'))
    CREATE INDEX IX_seo_content_analysis_runs_job_completed ON dbo.seo_content_analysis_runs (organization_id, website_id, crawl_job_id, completed_at DESC)
        INCLUDE (status, pages_analyzed, issue_count);

-- Worker claim: oldest queued runs first.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_content_analysis_runs_queue' AND object_id = OBJECT_ID(N'dbo.seo_content_analysis_runs'))
    CREATE INDEX IX_seo_content_analysis_runs_queue ON dbo.seo_content_analysis_runs (status, requested_at)
        WHERE status IN (N'Pending', N'Running');
