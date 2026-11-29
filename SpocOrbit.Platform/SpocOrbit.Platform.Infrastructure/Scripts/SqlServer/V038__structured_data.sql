/*
 BE-ON-009 - Structured Data Detection and Validation (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 REUSE: dbo.organizations / dbo.websites / dbo.crawl_jobs / dbo.crawl_pages, dbo.SEO_PageFacts (structured_data_json is the source; no re-download),
        dbo.seo_findings (issues, deduplicated by (website_id, fingerprint)). No page, website, crawl, audit, issue or recommendation table is created.
 This script only adds:
   1. dbo.SEO_StructuredData          one row per detected entity (or unreadable block) of a crawled page; parsing, validation and rich-result status are separate
   2. unique (crawl_page_id, entity_key)  re-processing the same crawl never duplicates an entity
   3. dbo.seo_structured_data_runs    run queue + immutable per-run snapshot (history, retries, processing status)
 Nothing is dropped, deleted or updated, and no cascading rules are added, so historical audits stay available.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.SEO_StructuredData', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SEO_StructuredData
    (
        id                  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_SEO_StructuredData PRIMARY KEY,
        organization_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_SEO_StructuredData_org REFERENCES dbo.organizations (id),
        website_id          UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_SEO_StructuredData_website REFERENCES dbo.websites (id),
        crawl_job_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_SEO_StructuredData_job REFERENCES dbo.crawl_jobs (id),
        crawl_page_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_SEO_StructuredData_page REFERENCES dbo.crawl_pages (id),
        page_url            NVARCHAR(2048)    NOT NULL,
        source_format       NVARCHAR(20)      NOT NULL,
        entity_key          NVARCHAR(64)      NOT NULL,
        schema_type         NVARCHAR(200)     NULL,
        original_type       NVARCHAR(500)     NULL,
        type_support        TINYINT           NOT NULL CONSTRAINT DF_SEO_StructuredData_type_support DEFAULT 0,
        entity_name         NVARCHAR(500)     NULL,
        entity_identifier   NVARCHAR(1000)    NULL,
        raw_data            NVARCHAR(MAX)     NULL,
        normalized_data     NVARCHAR(MAX)     NULL,
        parsing_status      TINYINT           NOT NULL,
        validation_status   TINYINT           NOT NULL,
        rich_result_status  TINYINT           NOT NULL CONSTRAINT DF_SEO_StructuredData_rich DEFAULT 0,
        validation_source   NVARCHAR(100)     NOT NULL,
        validator_version   NVARCHAR(40)      NOT NULL,
        parse_issues        NVARCHAR(MAX)     NULL,
        validation_errors   NVARCHAR(MAX)     NULL,
        validation_warnings NVARCHAR(MAX)     NULL,
        property_results    NVARCHAR(MAX)     NULL,
        findings_json       NVARCHAR(MAX)     NULL,
        issue_count         INT               NOT NULL CONSTRAINT DF_SEO_StructuredData_issues DEFAULT 0,
        content_hash        NVARCHAR(64)      NULL,
        detected_at         DATETIMEOFFSET(7) NOT NULL,
        created_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_SEO_StructuredData_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_SEO_StructuredData_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_SEO_StructuredData_format CHECK (source_format IN (N'JsonLd', N'Microdata')),
        CONSTRAINT CK_SEO_StructuredData_parsing CHECK (parsing_status BETWEEN 0 AND 3),
        CONSTRAINT CK_SEO_StructuredData_validation CHECK (validation_status BETWEEN 0 AND 3),
        CONSTRAINT CK_SEO_StructuredData_rich CHECK (rich_result_status BETWEEN 0 AND 3),
        CONSTRAINT CK_SEO_StructuredData_support CHECK (type_support BETWEEN 0 AND 2),
        CONSTRAINT CK_SEO_StructuredData_issue_count CHECK (issue_count >= 0),
        CONSTRAINT CK_SEO_StructuredData_raw_json CHECK (raw_data IS NULL OR ISJSON(raw_data) = 1 OR source_format = N'JsonLd'),
        CONSTRAINT CK_SEO_StructuredData_normalized_json CHECK (normalized_data IS NULL OR ISJSON(normalized_data) = 1),
        CONSTRAINT CK_SEO_StructuredData_issues_json CHECK (parse_issues IS NULL OR ISJSON(parse_issues) = 1),
        CONSTRAINT CK_SEO_StructuredData_errors_json CHECK (validation_errors IS NULL OR ISJSON(validation_errors) = 1),
        CONSTRAINT CK_SEO_StructuredData_warnings_json CHECK (validation_warnings IS NULL OR ISJSON(validation_warnings) = 1),
        CONSTRAINT CK_SEO_StructuredData_props_json CHECK (property_results IS NULL OR ISJSON(property_results) = 1),
        CONSTRAINT CK_SEO_StructuredData_findings_json CHECK (findings_json IS NULL OR ISJSON(findings_json) = 1)
    );
END;

-- Duplicate prevention: reprocessing the same crawl updates the entity instead of inserting it again.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_SEO_StructuredData_page_entity' AND object_id = OBJECT_ID(N'dbo.SEO_StructuredData'))
    CREATE UNIQUE INDEX UX_SEO_StructuredData_page_entity ON dbo.SEO_StructuredData (crawl_page_id, entity_key);

-- Tenant + audit reads (summary, entities list, validation status filter).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SEO_StructuredData_job_validation' AND object_id = OBJECT_ID(N'dbo.SEO_StructuredData'))
    CREATE INDEX IX_SEO_StructuredData_job_validation ON dbo.SEO_StructuredData (organization_id, website_id, crawl_job_id, validation_status)
        INCLUDE (schema_type, source_format, parsing_status, crawl_page_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SEO_StructuredData_job_type' AND object_id = OBJECT_ID(N'dbo.SEO_StructuredData'))
    CREATE INDEX IX_SEO_StructuredData_job_type ON dbo.SEO_StructuredData (crawl_job_id, schema_type) INCLUDE (organization_id, website_id, validation_status);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SEO_StructuredData_page' AND object_id = OBJECT_ID(N'dbo.SEO_StructuredData'))
    CREATE INDEX IX_SEO_StructuredData_page ON dbo.SEO_StructuredData (crawl_page_id) INCLUDE (parsing_status, validation_status, issue_count, schema_type);

IF OBJECT_ID(N'dbo.seo_structured_data_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_structured_data_runs
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_structured_data_runs PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_structured_data_runs_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_structured_data_runs_website REFERENCES dbo.websites (id),
        crawl_job_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_structured_data_runs_job REFERENCES dbo.crawl_jobs (id),
        validator_version NVARCHAR(40)      NOT NULL,
        rule_set_version  NVARCHAR(40)      NOT NULL,
        status            NVARCHAR(30)      NOT NULL,
        phase             NVARCHAR(30)      NULL,
        attempt_count     INT               NOT NULL CONSTRAINT DF_seo_structured_data_runs_attempts DEFAULT 0,
        pages_total       INT               NOT NULL CONSTRAINT DF_seo_structured_data_runs_pages DEFAULT 0,
        pages_processed   INT               NOT NULL CONSTRAINT DF_seo_structured_data_runs_processed DEFAULT 0,
        pages_failed      INT               NOT NULL CONSTRAINT DF_seo_structured_data_runs_failed DEFAULT 0,
        entity_count      INT               NOT NULL CONSTRAINT DF_seo_structured_data_runs_entities DEFAULT 0,
        issue_count       INT               NOT NULL CONSTRAINT DF_seo_structured_data_runs_issues DEFAULT 0,
        results_json      NVARCHAR(MAX)     NULL,
        error_code        NVARCHAR(100)     NULL,
        requested_at      DATETIMEOFFSET(7) NOT NULL,
        claimed_at        DATETIMEOFFSET(7) NULL,
        started_at        DATETIMEOFFSET(7) NULL,
        completed_at      DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_structured_data_runs_status CHECK (status IN (N'Pending', N'Running', N'Completed', N'CompletedWithErrors', N'Failed')),
        CONSTRAINT CK_seo_structured_data_runs_counts CHECK (attempt_count >= 0 AND pages_total >= 0 AND pages_processed >= 0 AND pages_failed >= 0 AND entity_count >= 0 AND issue_count >= 0),
        CONSTRAINT CK_seo_structured_data_runs_results_json CHECK (results_json IS NULL OR ISJSON(results_json) = 1)
    );
END;

-- Idempotent submission: only one active (Pending/Running) run per audit.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_structured_data_runs_active_job' AND object_id = OBJECT_ID(N'dbo.seo_structured_data_runs'))
    CREATE UNIQUE INDEX UX_seo_structured_data_runs_active_job ON dbo.seo_structured_data_runs (crawl_job_id)
        WHERE status IN (N'Pending', N'Running');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_structured_data_runs_job_completed' AND object_id = OBJECT_ID(N'dbo.seo_structured_data_runs'))
    CREATE INDEX IX_seo_structured_data_runs_job_completed ON dbo.seo_structured_data_runs (organization_id, website_id, crawl_job_id, completed_at DESC)
        INCLUDE (status, issue_count);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_structured_data_runs_queue' AND object_id = OBJECT_ID(N'dbo.seo_structured_data_runs'))
    CREATE INDEX IX_seo_structured_data_runs_queue ON dbo.seo_structured_data_runs (status, requested_at)
        WHERE status IN (N'Pending', N'Running');
