/*
 V060 - DG-OFF-004 (BE-OFF-004): competitor intelligence.

 Reuse: dbo.websites, dbo.off_page_website_settings (V054), dbo.off_page_discovery_* (V056/V057), dbo.off_page_backlinks (V058).
 Adds (V058/V059 untouched):
   off_page_website_settings   industry, topics_json (nullable; the website profile is not duplicated, only extended).
   off_page_competitors        one tracked competitor per website and normalized domain (archive instead of delete).
   off_page_competitor_analysis one row per analysis execution: lease/idempotency columns (as V059 runs), nullable metrics, AI provenance.
   off_page_competitor_domains  referring domains observed for a competitor in an analysis (evidence for common / competitor-only sets).
   off_page_competitor_link_gaps one row per referring domain within an analysis that has no verified backlink to the target.
 NULL metrics mean "unavailable", never zero. No cascade deletes. Single batch, no GO, no explicit transaction (the migrator wraps the script); safe to re-run.
 Rollback (manual): drop the new indexes and tables, then the two settings columns.
*/

SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.off_page_website_settings', N'industry') IS NULL
    ALTER TABLE dbo.off_page_website_settings ADD industry NVARCHAR(200) NULL;

IF COL_LENGTH(N'dbo.off_page_website_settings', N'topics_json') IS NULL
    ALTER TABLE dbo.off_page_website_settings ADD topics_json NVARCHAR(MAX) NULL;

IF OBJECT_ID(N'dbo.off_page_competitors', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_competitors
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_competitors_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        competitor_name NVARCHAR(200) NOT NULL,
        original_domain NVARCHAR(2048) NOT NULL,
        normalized_domain NVARCHAR(253) NOT NULL,
        domain_hash BINARY(32) NOT NULL,
        website_url NVARCHAR(2048) NULL,
        competitor_type NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_competitors_type DEFAULT (N'direct'),
        discovery_source NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_competitors_source DEFAULT (N'manual'),
        status NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_competitors_status DEFAULT (N'active'),
        review_state NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_competitors_review DEFAULT (N'confirmed'),
        notes NVARCHAR(2000) NULL,
        tags_json NVARCHAR(MAX) NULL,
        first_discovered_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitors_first DEFAULT (SYSDATETIMEOFFSET()),
        last_seen_at DATETIMEOFFSET(7) NULL,
        last_analyzed_at DATETIMEOFFSET(7) NULL,
        created_by UNIQUEIDENTIFIER NULL,
        updated_by UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitors_created DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitors_updated DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_competitors PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_competitors_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT UQ_off_page_competitors_website_domain UNIQUE (website_id, domain_hash),
        CONSTRAINT CK_off_page_competitors_type CHECK (competitor_type IN (N'direct', N'indirect', N'search', N'manual')),
        CONSTRAINT CK_off_page_competitors_source CHECK (discovery_source IN (N'manual', N'ai_suggested', N'internal_research', N'import', N'other')),
        CONSTRAINT CK_off_page_competitors_status CHECK (status IN (N'active', N'inactive', N'archived', N'pending_review')),
        CONSTRAINT CK_off_page_competitors_review CHECK (review_state IN (N'confirmed', N'pending_review')),
        CONSTRAINT CK_off_page_competitors_tags CHECK (tags_json IS NULL OR ISJSON(tags_json) = 1)
    );
END;

IF OBJECT_ID(N'dbo.off_page_competitor_analysis', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_competitor_analysis
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_competitor_analysis_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        competitor_id UNIQUEIDENTIFIER NOT NULL,
        analysis_type NVARCHAR(20) NOT NULL,
        status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_competitor_analysis_status DEFAULT (N'queued'),
        idempotency_key NVARCHAR(100) NULL,
        correlation_id NVARCHAR(100) NULL,
        requested_by UNIQUEIDENTIFIER NULL,
        parent_analysis_id UNIQUEIDENTIFIER NULL,
        attempt INT NOT NULL CONSTRAINT DF_off_page_competitor_analysis_attempt DEFAULT (0),
        claimed_at DATETIMEOFFSET(7) NULL,
        heartbeat_at DATETIMEOFFSET(7) NULL,
        started_at DATETIMEOFFSET(7) NULL,
        completed_at DATETIMEOFFSET(7) NULL,
        competitor_title NVARCHAR(500) NULL,
        competitor_description NVARCHAR(2000) NULL,
        topics_json NVARCHAR(MAX) NULL,
        keywords_json NVARCHAR(MAX) NULL,
        pages_count INT NULL,
        domains_count INT NULL,
        backlinks_count INT NULL,
        referring_domains_count INT NULL,
        common_domains_count INT NULL,
        competitor_only_count INT NULL,
        target_only_count INT NULL,
        link_gaps_count INT NULL,
        target_referring_domains_count INT NULL,
        organic_keywords INT NULL,
        organic_traffic BIGINT NULL,
        authority_score DECIMAL(5,2) NULL,
        metric_sources_json NVARCHAR(MAX) NULL,
        coverage_json NVARCHAR(MAX) NULL,
        ai_summary NVARCHAR(4000) NULL,
        findings_json NVARCHAR(MAX) NULL,
        ai_model NVARCHAR(100) NULL,
        error_code NVARCHAR(100) NULL,
        error_message NVARCHAR(2000) NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_analysis_created DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_analysis_updated DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_competitor_analysis PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_competitor_analysis_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT FK_off_page_competitor_analysis_competitors FOREIGN KEY (competitor_id) REFERENCES dbo.off_page_competitors (id),
        CONSTRAINT CK_off_page_competitor_analysis_type CHECK (analysis_type IN (N'full', N'domain', N'content', N'backlink', N'keyword', N'link_gap')),
        CONSTRAINT CK_off_page_competitor_analysis_status CHECK (status IN (N'queued', N'running', N'completed', N'partially_completed', N'failed', N'cancelled')),
        CONSTRAINT CK_off_page_competitor_analysis_authority CHECK (authority_score IS NULL OR authority_score BETWEEN 0 AND 100),
        CONSTRAINT CK_off_page_competitor_analysis_topics CHECK (topics_json IS NULL OR ISJSON(topics_json) = 1),
        CONSTRAINT CK_off_page_competitor_analysis_keywords CHECK (keywords_json IS NULL OR ISJSON(keywords_json) = 1),
        CONSTRAINT CK_off_page_competitor_analysis_metrics CHECK (metric_sources_json IS NULL OR ISJSON(metric_sources_json) = 1),
        CONSTRAINT CK_off_page_competitor_analysis_coverage CHECK (coverage_json IS NULL OR ISJSON(coverage_json) = 1),
        CONSTRAINT CK_off_page_competitor_analysis_findings CHECK (findings_json IS NULL OR ISJSON(findings_json) = 1)
    );
END;

IF OBJECT_ID(N'dbo.off_page_competitor_domains', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_competitor_domains
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_competitor_domains_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        competitor_id UNIQUEIDENTIFIER NOT NULL,
        analysis_id UNIQUEIDENTIFIER NOT NULL,
        referring_domain NVARCHAR(253) NOT NULL,
        domain_hash BINARY(32) NOT NULL,
        source_url NVARCHAR(2048) NULL,
        is_common BIT NOT NULL,
        observed_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_domains_observed DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_competitor_domains PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_competitor_domains_competitors FOREIGN KEY (competitor_id) REFERENCES dbo.off_page_competitors (id),
        CONSTRAINT FK_off_page_competitor_domains_analysis FOREIGN KEY (analysis_id) REFERENCES dbo.off_page_competitor_analysis (id),
        CONSTRAINT UQ_off_page_competitor_domains_analysis_domain UNIQUE (analysis_id, domain_hash)
    );
END;

IF OBJECT_ID(N'dbo.off_page_competitor_link_gaps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_competitor_link_gaps
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_competitor_link_gaps_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        competitor_id UNIQUEIDENTIFIER NOT NULL,
        analysis_id UNIQUEIDENTIFIER NOT NULL,
        referring_domain NVARCHAR(253) NOT NULL,
        normalized_domain NVARCHAR(253) NOT NULL,
        domain_hash BINARY(32) NOT NULL,
        competitor_source_url NVARCHAR(2048) NULL,
        competitor_target_url NVARCHAR(2048) NULL,
        anchor_text NVARCHAR(500) NULL,
        link_type NVARCHAR(30) NULL,
        suggested_target_url NVARCHAR(2048) NULL,
        suggestion_reason NVARCHAR(1000) NULL,
        evidence_source NVARCHAR(40) NOT NULL,
        evidence_reference NVARCHAR(2048) NULL,
        observed_at DATETIMEOFFSET(7) NOT NULL,
        relevance_score INT NULL,
        relevance_explanation NVARCHAR(1000) NULL,
        quality_score INT NULL,
        quality_explanation NVARCHAR(1000) NULL,
        status NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_competitor_link_gaps_status DEFAULT (N'discovered'),
        needs_validation BIT NOT NULL CONSTRAINT DF_off_page_competitor_link_gaps_validation DEFAULT (0),
        validation_reason NVARCHAR(500) NULL,
        first_discovered_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_link_gaps_first DEFAULT (SYSDATETIMEOFFSET()),
        last_seen_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_link_gaps_seen DEFAULT (SYSDATETIMEOFFSET()),
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_link_gaps_created DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_competitor_link_gaps_updated DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_competitor_link_gaps PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_competitor_link_gaps_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT FK_off_page_competitor_link_gaps_competitors FOREIGN KEY (competitor_id) REFERENCES dbo.off_page_competitors (id),
        CONSTRAINT FK_off_page_competitor_link_gaps_analysis FOREIGN KEY (analysis_id) REFERENCES dbo.off_page_competitor_analysis (id),
        CONSTRAINT UQ_off_page_competitor_link_gaps_analysis_domain UNIQUE (analysis_id, domain_hash),
        CONSTRAINT CK_off_page_competitor_link_gaps_status CHECK (status IN (N'discovered', N'qualified', N'dismissed', N'in_progress', N'acquired', N'unavailable')),
        CONSTRAINT CK_off_page_competitor_link_gaps_relevance CHECK (relevance_score IS NULL OR relevance_score BETWEEN 0 AND 100),
        CONSTRAINT CK_off_page_competitor_link_gaps_quality CHECK (quality_score IS NULL OR quality_score BETWEEN 0 AND 100)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_competitors_org_website_status' AND object_id = OBJECT_ID(N'dbo.off_page_competitors'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_competitors_org_website_status
            ON dbo.off_page_competitors (organization_id, website_id, status) INCLUDE (competitor_type, discovery_source, last_analyzed_at)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_competitor_analysis_active' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_analysis'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_competitor_analysis_active
            ON dbo.off_page_competitor_analysis (competitor_id, analysis_type)
            WHERE status IN (N''queued'', N''running'')');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_competitor_analysis_idempotency' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_analysis'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_competitor_analysis_idempotency
            ON dbo.off_page_competitor_analysis (website_id, idempotency_key)
            WHERE idempotency_key IS NOT NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_competitor_analysis_claim' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_analysis'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_competitor_analysis_claim
            ON dbo.off_page_competitor_analysis (status, heartbeat_at)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_competitor_analysis_history' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_analysis'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_competitor_analysis_history
            ON dbo.off_page_competitor_analysis (organization_id, website_id, created_at DESC)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_competitor_link_gaps_filter' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_link_gaps'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_competitor_link_gaps_filter
            ON dbo.off_page_competitor_link_gaps (organization_id, website_id, status, competitor_id) INCLUDE (normalized_domain, relevance_score, quality_score)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_competitor_link_gaps_domain' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_link_gaps'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_competitor_link_gaps_domain
            ON dbo.off_page_competitor_link_gaps (website_id, domain_hash)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_competitor_domains_analysis' AND object_id = OBJECT_ID(N'dbo.off_page_competitor_domains'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_competitor_domains_analysis
            ON dbo.off_page_competitor_domains (organization_id, website_id, analysis_id, is_common)');
