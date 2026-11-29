/*
 BE-ON-010 - Keyword Mapping and Cannibalization Signals (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 DISCOVERY: no keyword library, keyword-to-URL mapping, rank-tracking or cannibalization table exists (DG-ON-001-BE-NOTES: DEFER).
 REUSE: dbo.organizations / dbo.websites / dbo.crawl_jobs (audit run), dbo.seo_findings (Create Fix Task), existing run-queue pattern.
 BUILD (only what is missing):
   1. dbo.seo_keywords                     organization-scoped keyword library (one row per normalized keyword; never duplicated)
   2. dbo.seo_page_keyword_mappings        primary/secondary keyword assignment to a website page
   3. dbo.seo_keyword_mapping_history      append-only mapping history (who / when / what changed)
   4. dbo.seo_keyword_cannibalization      potential cannibalization candidates (always candidates, never a diagnosis)
   5. dbo.seo_keyword_cannibalization_history  append-only candidate review history
   6. dbo.seo_cannibalization_runs         analysis run queue (idempotent, leased, retried) per audit run
 No rank-tracking table is created: metrics come only from an authorized provider at read time.
 Nothing is dropped, deleted or updated.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_keywords', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_keywords
    (
        id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_keywords PRIMARY KEY,
        organization_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keywords_org REFERENCES dbo.organizations (id),
        keyword_text    NVARCHAR(200)     NOT NULL,
        keyword_key     AS CAST(HASHBYTES('SHA2_256', LOWER(keyword_text)) AS BINARY(32)) PERSISTED,
        created_at      DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_keywords_created DEFAULT SYSDATETIMEOFFSET()
    );
END;

-- A keyword exists once per organization (case-insensitive): mappings reuse the id.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_keywords_org_key' AND object_id = OBJECT_ID(N'dbo.seo_keywords'))
    CREATE UNIQUE INDEX UX_seo_keywords_org_key ON dbo.seo_keywords (organization_id, keyword_key);

IF OBJECT_ID(N'dbo.seo_page_keyword_mappings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_page_keyword_mappings
    (
        id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_page_keyword_mappings PRIMARY KEY,
        organization_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_keyword_mappings_org REFERENCES dbo.organizations (id),
        website_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_keyword_mappings_website REFERENCES dbo.websites (id),
        keyword_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_keyword_mappings_keyword REFERENCES dbo.seo_keywords (id),
        page_url        NVARCHAR(2048)    NOT NULL,
        page_url_key    AS CAST(HASHBYTES('SHA2_256', LOWER(page_url)) AS BINARY(32)) PERSISTED,
        mapping_type    NVARCHAR(20)      NOT NULL,
        status          NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_page_keyword_mappings_status DEFAULT N'Active',
        source          NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_page_keyword_mappings_source DEFAULT N'Manual',
        search_intent   NVARCHAR(20)      NULL,
        created_by      UNIQUEIDENTIFIER  NULL,
        updated_by      UNIQUEIDENTIFIER  NULL,
        created_at      DATETIMEOFFSET(7) NOT NULL,
        updated_at      DATETIMEOFFSET(7) NOT NULL,
        archived_at     DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_page_keyword_mappings_type CHECK (mapping_type IN (N'Primary', N'Secondary')),
        CONSTRAINT CK_seo_page_keyword_mappings_status CHECK (status IN (N'Active', N'Archived')),
        CONSTRAINT CK_seo_page_keyword_mappings_source CHECK (source IN (N'Manual', N'Import', N'Suggested')),
        CONSTRAINT CK_seo_page_keyword_mappings_intent CHECK (search_intent IS NULL OR search_intent IN (N'Informational', N'Commercial', N'Transactional', N'Navigational'))
    );
END;

-- One active primary keyword per page within a website.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_page_keyword_mappings_active_primary' AND object_id = OBJECT_ID(N'dbo.seo_page_keyword_mappings'))
    CREATE UNIQUE INDEX UX_seo_page_keyword_mappings_active_primary ON dbo.seo_page_keyword_mappings (website_id, page_url_key)
        WHERE mapping_type = N'Primary' AND status = N'Active';

-- No duplicate active page/keyword mapping (secondaries may be many, but never the same keyword twice).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_page_keyword_mappings_active_page_keyword' AND object_id = OBJECT_ID(N'dbo.seo_page_keyword_mappings'))
    CREATE UNIQUE INDEX UX_seo_page_keyword_mappings_active_page_keyword ON dbo.seo_page_keyword_mappings (website_id, page_url_key, keyword_id)
        WHERE status = N'Active';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_keyword_mappings_website_status' AND object_id = OBJECT_ID(N'dbo.seo_page_keyword_mappings'))
    CREATE INDEX IX_seo_page_keyword_mappings_website_status ON dbo.seo_page_keyword_mappings (organization_id, website_id, status)
        INCLUDE (page_url_key, mapping_type, keyword_id, search_intent);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_keyword_mappings_keyword' AND object_id = OBJECT_ID(N'dbo.seo_page_keyword_mappings'))
    CREATE INDEX IX_seo_page_keyword_mappings_keyword ON dbo.seo_page_keyword_mappings (keyword_id, website_id) INCLUDE (status, mapping_type);

IF OBJECT_ID(N'dbo.seo_keyword_mapping_history', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_keyword_mapping_history
    (
        id                    UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_keyword_mapping_history PRIMARY KEY,
        organization_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_mapping_history_org REFERENCES dbo.organizations (id),
        website_id            UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_mapping_history_website REFERENCES dbo.websites (id),
        mapping_id            UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_mapping_history_mapping REFERENCES dbo.seo_page_keyword_mappings (id),
        page_url              NVARCHAR(2048)    NOT NULL,
        action                NVARCHAR(20)      NOT NULL,
        previous_keyword      NVARCHAR(200)     NULL,
        new_keyword           NVARCHAR(200)     NULL,
        previous_mapping_type NVARCHAR(20)      NULL,
        new_mapping_type      NVARCHAR(20)      NULL,
        changed_by            UNIQUEIDENTIFIER  NULL,
        changed_at            DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_keyword_mapping_history_action CHECK (action IN (N'Created', N'Updated', N'Archived'))
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_keyword_mapping_history_website' AND object_id = OBJECT_ID(N'dbo.seo_keyword_mapping_history'))
    CREATE INDEX IX_seo_keyword_mapping_history_website ON dbo.seo_keyword_mapping_history (organization_id, website_id, changed_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_keyword_mapping_history_mapping' AND object_id = OBJECT_ID(N'dbo.seo_keyword_mapping_history'))
    CREATE INDEX IX_seo_keyword_mapping_history_mapping ON dbo.seo_keyword_mapping_history (mapping_id, changed_at DESC);

IF OBJECT_ID(N'dbo.seo_keyword_cannibalization', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_keyword_cannibalization
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_keyword_cannibalization PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_cannibalization_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_cannibalization_website REFERENCES dbo.websites (id),
        keyword_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_cannibalization_keyword REFERENCES dbo.seo_keywords (id),
        crawl_job_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_cannibalization_job REFERENCES dbo.crawl_jobs (id),
        fingerprint       NVARCHAR(64)      NOT NULL,
        status            NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_keyword_cannibalization_status DEFAULT N'Open',
        impact_level      NVARCHAR(10)      NOT NULL,
        search_intent     NVARCHAR(20)      NULL,
        similarity_score  DECIMAL(5,4)      NULL,
        competing_pages   INT               NOT NULL,
        detection_reason  NVARCHAR(1000)    NOT NULL,
        recommended_action NVARCHAR(1000)   NOT NULL,
        evidence_json     NVARCHAR(MAX)     NOT NULL,
        review_notes      NVARCHAR(1000)    NULL,
        reviewed_by       UNIQUEIDENTIFIER  NULL,
        reviewed_at       DATETIMEOFFSET(7) NULL,
        finding_id        UNIQUEIDENTIFIER  NULL,
        first_detected_at DATETIMEOFFSET(7) NOT NULL,
        last_detected_at  DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_keyword_cannibalization_status CHECK (status IN (N'Open', N'InReview', N'Accepted', N'Dismissed', N'Resolved')),
        CONSTRAINT CK_seo_keyword_cannibalization_impact CHECK (impact_level IN (N'Low', N'Medium', N'High')),
        CONSTRAINT CK_seo_keyword_cannibalization_intent CHECK (search_intent IS NULL OR search_intent IN (N'Informational', N'Commercial', N'Transactional', N'Navigational')),
        CONSTRAINT CK_seo_keyword_cannibalization_similarity CHECK (similarity_score IS NULL OR (similarity_score >= 0 AND similarity_score <= 1)),
        CONSTRAINT CK_seo_keyword_cannibalization_evidence_json CHECK (ISJSON(evidence_json) = 1)
    );
END;

-- Re-detecting the same page set for a keyword updates the candidate instead of duplicating it.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_keyword_cannibalization_fingerprint' AND object_id = OBJECT_ID(N'dbo.seo_keyword_cannibalization'))
    CREATE UNIQUE INDEX UX_seo_keyword_cannibalization_fingerprint ON dbo.seo_keyword_cannibalization (website_id, fingerprint);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_keyword_cannibalization_website_status' AND object_id = OBJECT_ID(N'dbo.seo_keyword_cannibalization'))
    CREATE INDEX IX_seo_keyword_cannibalization_website_status ON dbo.seo_keyword_cannibalization (organization_id, website_id, status)
        INCLUDE (impact_level, search_intent, similarity_score, keyword_id, crawl_job_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_keyword_cannibalization_job' AND object_id = OBJECT_ID(N'dbo.seo_keyword_cannibalization'))
    CREATE INDEX IX_seo_keyword_cannibalization_job ON dbo.seo_keyword_cannibalization (crawl_job_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_keyword_cannibalization_keyword' AND object_id = OBJECT_ID(N'dbo.seo_keyword_cannibalization'))
    CREATE INDEX IX_seo_keyword_cannibalization_keyword ON dbo.seo_keyword_cannibalization (keyword_id);

IF OBJECT_ID(N'dbo.seo_keyword_cannibalization_history', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_keyword_cannibalization_history
    (
        id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_keyword_cannibalization_history PRIMARY KEY,
        organization_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_cannibalization_history_org REFERENCES dbo.organizations (id),
        website_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_cannibalization_history_website REFERENCES dbo.websites (id),
        candidate_id    UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_keyword_cannibalization_history_candidate REFERENCES dbo.seo_keyword_cannibalization (id),
        action          NVARCHAR(30)      NOT NULL,
        previous_status NVARCHAR(20)      NULL,
        new_status      NVARCHAR(20)      NULL,
        note            NVARCHAR(1000)    NULL,
        changed_by      UNIQUEIDENTIFIER  NULL,
        changed_at      DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_keyword_cannibalization_history_action CHECK (action IN (N'Detected', N'StatusChanged', N'NotesUpdated', N'FixTaskCreated', N'AutoResolved'))
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_keyword_cannibalization_history_candidate' AND object_id = OBJECT_ID(N'dbo.seo_keyword_cannibalization_history'))
    CREATE INDEX IX_seo_keyword_cannibalization_history_candidate ON dbo.seo_keyword_cannibalization_history (candidate_id, changed_at DESC);

IF OBJECT_ID(N'dbo.seo_cannibalization_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_cannibalization_runs
    (
        id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_cannibalization_runs PRIMARY KEY,
        organization_id  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_cannibalization_runs_org REFERENCES dbo.organizations (id),
        website_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_cannibalization_runs_website REFERENCES dbo.websites (id),
        crawl_job_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_cannibalization_runs_job REFERENCES dbo.crawl_jobs (id),
        status           NVARCHAR(20)      NOT NULL,
        attempt_count    INT               NOT NULL CONSTRAINT DF_seo_cannibalization_runs_attempts DEFAULT 0,
        candidates_found INT               NULL,
        error_code       NVARCHAR(60)      NULL,
        requested_by     UNIQUEIDENTIFIER  NULL,
        requested_at     DATETIMEOFFSET(7) NOT NULL,
        claimed_at       DATETIMEOFFSET(7) NULL,
        started_at       DATETIMEOFFSET(7) NULL,
        completed_at     DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_cannibalization_runs_status CHECK (status IN (N'Pending', N'Running', N'Completed', N'Failed'))
    );
END;

-- Duplicate-job prevention: one queued/running analysis per audit run.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_cannibalization_runs_active_job' AND object_id = OBJECT_ID(N'dbo.seo_cannibalization_runs'))
    CREATE UNIQUE INDEX UX_seo_cannibalization_runs_active_job ON dbo.seo_cannibalization_runs (crawl_job_id)
        WHERE status IN (N'Pending', N'Running');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_cannibalization_runs_queue' AND object_id = OBJECT_ID(N'dbo.seo_cannibalization_runs'))
    CREATE INDEX IX_seo_cannibalization_runs_queue ON dbo.seo_cannibalization_runs (status, requested_at)
        WHERE status IN (N'Pending', N'Running');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_cannibalization_runs_website' AND object_id = OBJECT_ID(N'dbo.seo_cannibalization_runs'))
    CREATE INDEX IX_seo_cannibalization_runs_website ON dbo.seo_cannibalization_runs (organization_id, website_id, crawl_job_id, completed_at DESC);
