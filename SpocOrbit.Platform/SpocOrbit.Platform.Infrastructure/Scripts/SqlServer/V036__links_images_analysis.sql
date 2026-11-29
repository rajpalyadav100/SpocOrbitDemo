/*
 DG-ON-007 - Internal Link and Image Analysis run queue and duplicate prevention (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 REUSE: dbo.seo_page_links and dbo.seo_page_images (V035__Links_Images_Schema, NOT edited), dbo.crawl_jobs / dbo.crawl_pages,
 dbo.SEO_PageFacts (links_json / images_json), dbo.seo_findings (issues, deduplicated by (website_id, fingerprint)).
 No new issue, audit, crawl-job, website or recommendation table is created, nothing is removed and no cascading rules are added, so historical audits stay available.

 This script only adds:
   1. dbo.seo_link_image_runs                    one immutable snapshot per run; also the run queue (Pending/Running) with progress counters
   2. a filtered unique index                    at most one Pending/Running run per audit (idempotent submission)
   3. unique (crawl_job_id, occurrence_hash)     on seo_page_links and seo_page_images, so re-processing an audit never duplicates an occurrence
   4. run read / queue indexes
 Existing equivalent indexes of V035 (audit_page, audit_type_status, audit_status, target_url, target_page, url) are reused, not repeated.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_link_image_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_link_image_runs
    (
        id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_link_image_runs PRIMARY KEY,
        organization_id  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_link_image_runs_org REFERENCES dbo.organizations (id),
        website_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_link_image_runs_website REFERENCES dbo.websites (id),
        crawl_job_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_link_image_runs_job REFERENCES dbo.crawl_jobs (id),
        rule_set_version NVARCHAR(40)      NOT NULL,
        status           NVARCHAR(30)      NOT NULL,
        phase            NVARCHAR(30)      NULL,
        links_total      INT               NOT NULL CONSTRAINT DF_seo_link_image_runs_links_total DEFAULT 0,
        links_checked    INT               NOT NULL CONSTRAINT DF_seo_link_image_runs_links_checked DEFAULT 0,
        images_total     INT               NOT NULL CONSTRAINT DF_seo_link_image_runs_images_total DEFAULT 0,
        images_checked   INT               NOT NULL CONSTRAINT DF_seo_link_image_runs_images_checked DEFAULT 0,
        issue_count      INT               NOT NULL CONSTRAINT DF_seo_link_image_runs_issues DEFAULT 0,
        results_json     NVARCHAR(MAX)     NULL,
        error_code       NVARCHAR(100)     NULL,
        requested_at     DATETIMEOFFSET(7) NOT NULL,
        claimed_at       DATETIMEOFFSET(7) NULL,
        started_at       DATETIMEOFFSET(7) NULL,
        completed_at     DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_link_image_runs_status CHECK (status IN (N'Pending', N'Running', N'Completed', N'CompletedWithErrors', N'Failed')),
        CONSTRAINT CK_seo_link_image_runs_counts CHECK (links_total >= 0 AND links_checked >= 0 AND images_total >= 0 AND images_checked >= 0 AND issue_count >= 0),
        CONSTRAINT CK_seo_link_image_runs_results_json CHECK (results_json IS NULL OR ISJSON(results_json) = 1)
    );
END;

-- Idempotent submission: only one active (Pending/Running) run per audit.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_link_image_runs_active_job' AND object_id = OBJECT_ID(N'dbo.seo_link_image_runs'))
    CREATE UNIQUE INDEX UX_seo_link_image_runs_active_job ON dbo.seo_link_image_runs (crawl_job_id)
        WHERE status IN (N'Pending', N'Running');

-- Reads: latest completed run per audit and website history.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_link_image_runs_job_completed' AND object_id = OBJECT_ID(N'dbo.seo_link_image_runs'))
    CREATE INDEX IX_seo_link_image_runs_job_completed ON dbo.seo_link_image_runs (organization_id, website_id, crawl_job_id, completed_at DESC)
        INCLUDE (status, issue_count);

-- Worker claim: oldest queued runs first.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_link_image_runs_queue' AND object_id = OBJECT_ID(N'dbo.seo_link_image_runs'))
    CREATE INDEX IX_seo_link_image_runs_queue ON dbo.seo_link_image_runs (status, requested_at)
        WHERE status IN (N'Pending', N'Running');

-- Duplicate occurrence handling: one row per extracted occurrence within an audit.
IF OBJECT_ID(N'dbo.seo_page_links', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_page_links_job_occurrence' AND object_id = OBJECT_ID(N'dbo.seo_page_links'))
    CREATE UNIQUE INDEX UX_seo_page_links_job_occurrence ON dbo.seo_page_links (crawl_job_id, occurrence_hash)
        WHERE occurrence_hash IS NOT NULL;

IF OBJECT_ID(N'dbo.seo_page_images', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_page_images_job_occurrence' AND object_id = OBJECT_ID(N'dbo.seo_page_images'))
    CREATE UNIQUE INDEX UX_seo_page_images_job_occurrence ON dbo.seo_page_images (crawl_job_id, occurrence_hash)
        WHERE occurrence_hash IS NOT NULL;
