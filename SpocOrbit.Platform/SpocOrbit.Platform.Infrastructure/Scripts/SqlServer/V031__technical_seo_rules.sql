/*
 DG-ON-004 - Technical SEO and Indexability rule engine (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 REUSE: dbo.seo_findings (rule_version already added by V030), dbo.fix_recommendations, dbo.crawl_jobs, dbo.crawl_pages,
 dbo.SEO_PageFacts. Nothing is duplicated; this script only adds:
   1. dbo.seo_technical_rules             global, versioned rule definitions (seeded). No SEO rule table existed
                                          (the only comparable model is dbo.accessibility_rules).
   2. dbo.seo_technical_rule_overrides    per-organization enable/severity/config; tenants never edit the global rows.
   3. dbo.seo_technical_evaluations       one immutable snapshot per evaluation run, so audit-scoped counts and the
                                          six-audit trend stay stable (seo_findings.crawl_job_id is overwritten on re-detection).
 TECH-011..TECH-015 are intentionally NOT seeded: the approved specification has not been supplied and must not be invented.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_technical_rules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_technical_rules
    (
        id                      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_seo_technical_rules PRIMARY KEY DEFAULT NEWID(),
        rule_code               NVARCHAR(50)     NOT NULL,
        rule_name               NVARCHAR(200)    NOT NULL,
        category                NVARCHAR(100)    NOT NULL,
        description             NVARCHAR(MAX)    NOT NULL,
        default_severity        INT              NOT NULL,
        rule_version            NVARCHAR(40)     NOT NULL,
        is_enabled              BIT              NOT NULL CONSTRAINT DF_seo_technical_rules_enabled DEFAULT 1,
        configuration_json      NVARCHAR(MAX)    NULL,
        recommendation_template NVARCHAR(MAX)    NOT NULL,
        created_at              DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_technical_rules_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at              DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_technical_rules_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_technical_rules_severity CHECK (default_severity IN (0, 1, 2)),
        CONSTRAINT CK_seo_technical_rules_code CHECK (rule_code LIKE N'TECH-[0-9][0-9][0-9]'),
        CONSTRAINT CK_seo_technical_rules_config_json CHECK (configuration_json IS NULL OR ISJSON(configuration_json) = 1)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_technical_rules_code_version' AND object_id = OBJECT_ID(N'dbo.seo_technical_rules'))
    CREATE UNIQUE INDEX UX_seo_technical_rules_code_version ON dbo.seo_technical_rules (rule_code, rule_version);

IF OBJECT_ID(N'dbo.seo_technical_rule_overrides', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_technical_rule_overrides
    (
        id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_seo_technical_rule_overrides PRIMARY KEY DEFAULT NEWID(),
        organization_id    UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_technical_rule_overrides_org REFERENCES dbo.organizations (id),
        rule_code          NVARCHAR(50)     NOT NULL,
        is_enabled         BIT              NOT NULL,
        severity           INT              NULL,
        configuration_json NVARCHAR(MAX)    NULL,
        updated_at         DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_technical_rule_overrides_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_technical_rule_overrides_severity CHECK (severity IS NULL OR severity IN (0, 1, 2)),
        CONSTRAINT CK_seo_technical_rule_overrides_config_json CHECK (configuration_json IS NULL OR ISJSON(configuration_json) = 1)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_technical_rule_overrides_org_code' AND object_id = OBJECT_ID(N'dbo.seo_technical_rule_overrides'))
    CREATE UNIQUE INDEX UX_seo_technical_rule_overrides_org_code ON dbo.seo_technical_rule_overrides (organization_id, rule_code);

IF OBJECT_ID(N'dbo.seo_technical_evaluations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_technical_evaluations
    (
        id                 UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_seo_technical_evaluations PRIMARY KEY,
        organization_id    UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_technical_evaluations_org REFERENCES dbo.organizations (id),
        website_id         UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_technical_evaluations_website REFERENCES dbo.websites (id) ON DELETE CASCADE,
        crawl_job_id       UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_technical_evaluations_job REFERENCES dbo.crawl_jobs (id),
        rule_set_version   NVARCHAR(40)     NOT NULL,
        status             NVARCHAR(20)     NOT NULL,
        rules_evaluated    INT              NOT NULL,
        pages_analyzed     INT              NOT NULL,
        errors             INT              NOT NULL,
        warnings           INT              NOT NULL,
        info               INT              NOT NULL,
        indexability_score INT              NOT NULL,
        results_json       NVARCHAR(MAX)    NOT NULL,
        started_at         DATETIMEOFFSET(7) NOT NULL,
        completed_at       DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_technical_evaluations_results_json CHECK (ISJSON(results_json) = 1),
        CONSTRAINT CK_seo_technical_evaluations_score CHECK (indexability_score BETWEEN 0 AND 100)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_technical_evaluations_website_completed' AND object_id = OBJECT_ID(N'dbo.seo_technical_evaluations'))
    CREATE INDEX IX_seo_technical_evaluations_website_completed
        ON dbo.seo_technical_evaluations (organization_id, website_id, completed_at DESC) INCLUDE (crawl_job_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_technical_evaluations_job' AND object_id = OBJECT_ID(N'dbo.seo_technical_evaluations'))
    CREATE INDEX IX_seo_technical_evaluations_job ON dbo.seo_technical_evaluations (crawl_job_id, completed_at DESC);

-- Seed TECH-001..TECH-010 at version 1.0 (default severities from the approved UI). Re-running never overwrites an existing row.
MERGE dbo.seo_technical_rules WITH (HOLDLOCK) AS t
USING (VALUES
    (N'TECH-001', N'Missing Page Title',        N'Page Structure',       2, N'Page has no <title> tag.',                                                       N'Add a unique, descriptive title (<= 60 characters)'),
    (N'TECH-002', N'Duplicate Page Titles',     N'Page Structure',       1, N'Several pages share the same <title>.',                                          N'Use unique titles for each page'),
    (N'TECH-003', N'Missing Meta Description',  N'Page Structure',       2, N'Page has no meta description.',                                                  N'Add a meta description (120-160 characters)'),
    (N'TECH-004', N'Noindex Directive Found',   N'Indexability',         1, N'Page carries a noindex directive in the robots meta tag or the X-Robots-Tag header.', N'Review and remove noindex if the page should be indexed'),
    (N'TECH-005', N'Canonical Issues',          N'Canonical & Redirects',1, N'Canonical URL is missing, invalid, points to a different page or to a target that fails or redirects.', N'Add a valid, self-referencing canonical URL'),
    (N'TECH-006', N'Redirect Chain',            N'Canonical & Redirects',1, N'URL reaches its destination through a redirect chain or a redirect loop.',    N'Reduce redirects to a single hop (301/302)'),
    (N'TECH-007', N'Broken Internal Links',     N'Links',                2, N'Page links to crawled internal URLs that return 4xx/5xx or failed.',              N'Update or remove broken internal links'),
    (N'TECH-008', N'Missing H1 Tag',            N'Page Structure',       1, N'Page has no <h1> heading.',                                                      N'Add one clear H1 per page'),
    (N'TECH-009', N'Multiple H1 Tags',          N'Page Structure',       0, N'Page has more than one <h1> heading.',                                           N'Use a single H1 per page'),
    (N'TECH-010', N'Images Missing Alt Text',   N'Media',                1, N'Page has images without an alt attribute.',                                      N'Add descriptive alt text for all images')
) AS s (rule_code, rule_name, category, default_severity, description, recommendation_template)
    ON t.rule_code = s.rule_code AND t.rule_version = N'1.0'
WHEN NOT MATCHED THEN
    INSERT (rule_code, rule_name, category, description, default_severity, rule_version, is_enabled, configuration_json, recommendation_template)
    VALUES (s.rule_code, s.rule_name, s.category, s.description, s.default_severity, N'1.0', 1,
            CASE s.rule_code
                WHEN N'TECH-006' THEN N'{"maxHops":1}'
                ELSE NULL
            END,
            s.recommendation_template);
