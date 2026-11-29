/*
 DG-ON-005 - Metadata and Heading analysis engine (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 REUSE: dbo.SEO_PageFacts (title, description, language, viewport, headings_json, open_graph_json, social_metadata_json, word_count,
 extraction_status), dbo.crawl_jobs / dbo.crawl_pages, dbo.seo_findings (findings, deduplicated by (website_id, fingerprint)),
 dbo.fix_recommendations. The DG-ON-005 draft tables dbo.seo_page_metadata / dbo.seo_page_headings (V032) are NOT used: they would
 duplicate SEO_PageFacts, which already holds the same facts per crawl page. V032 is left untouched.

 This script only adds:
   1. dbo.seo_metadata_evaluations   one immutable snapshot per analysis run. It is also the run queue (Pending/Running) and keeps
                                     audit-scoped totals and per-issue affected pages stable (seo_findings.crawl_job_id is
                                     overwritten on re-detection, so it cannot answer "which pages in audit X").
   2. a filtered unique index        at most one Pending/Running run per audit (idempotent run submission).
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_metadata_evaluations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_metadata_evaluations
    (
        id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_metadata_evaluations PRIMARY KEY,
        organization_id  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_metadata_evaluations_org REFERENCES dbo.organizations (id),
        website_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_metadata_evaluations_website REFERENCES dbo.websites (id) ON DELETE CASCADE,
        crawl_job_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_metadata_evaluations_job REFERENCES dbo.crawl_jobs (id),
        rule_set_version NVARCHAR(40)      NOT NULL,
        status           NVARCHAR(30)      NOT NULL,
        pages_analyzed   INT               NOT NULL CONSTRAINT DF_seo_metadata_evaluations_pages DEFAULT 0,
        metadata_issues  INT               NOT NULL CONSTRAINT DF_seo_metadata_evaluations_meta DEFAULT 0,
        heading_issues   INT               NOT NULL CONSTRAINT DF_seo_metadata_evaluations_head DEFAULT 0,
        results_json     NVARCHAR(MAX)     NULL,
        error_code       NVARCHAR(100)     NULL,
        requested_at     DATETIMEOFFSET(7) NOT NULL,
        claimed_at       DATETIMEOFFSET(7) NULL,
        started_at       DATETIMEOFFSET(7) NULL,
        completed_at     DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_metadata_evaluations_status CHECK (status IN (N'Pending', N'Running', N'Completed', N'CompletedWithErrors', N'Failed')),
        CONSTRAINT CK_seo_metadata_evaluations_counts CHECK (pages_analyzed >= 0 AND metadata_issues >= 0 AND heading_issues >= 0),
        CONSTRAINT CK_seo_metadata_evaluations_results_json CHECK (results_json IS NULL OR ISJSON(results_json) = 1)
    );
END;

-- Idempotent submission: only one active (Pending/Running) run per audit.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_metadata_evaluations_active_job' AND object_id = OBJECT_ID(N'dbo.seo_metadata_evaluations'))
    CREATE UNIQUE INDEX UX_seo_metadata_evaluations_active_job ON dbo.seo_metadata_evaluations (crawl_job_id)
        WHERE status IN (N'Pending', N'Running');

-- Reads: latest completed run per audit and website history.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_metadata_evaluations_job_completed' AND object_id = OBJECT_ID(N'dbo.seo_metadata_evaluations'))
    CREATE INDEX IX_seo_metadata_evaluations_job_completed ON dbo.seo_metadata_evaluations (organization_id, website_id, crawl_job_id, completed_at DESC)
        INCLUDE (status, pages_analyzed, metadata_issues, heading_issues);

-- Worker claim: oldest queued runs first.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_metadata_evaluations_queue' AND object_id = OBJECT_ID(N'dbo.seo_metadata_evaluations'))
    CREATE INDEX IX_seo_metadata_evaluations_queue ON dbo.seo_metadata_evaluations (status, requested_at)
        WHERE status IN (N'Pending', N'Running');
