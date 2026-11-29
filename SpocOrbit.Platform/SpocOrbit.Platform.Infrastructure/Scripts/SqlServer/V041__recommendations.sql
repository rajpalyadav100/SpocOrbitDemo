/*
 BE-ON-011 - Page Optimization Recommendations and AI Assistance (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 DISCOVERY: dbo.fix_recommendations is the Fix Center per-finding code-fix cache (source + finding_id, fix_kind, int review status, check constraints,
            unique cache key). It has no page, type, priority, title, tags, assignee or version columns, so it is NOT extended (V040 only added an index).
 REUSE:     dbo.organizations / dbo.websites / dbo.crawl_jobs / dbo.crawl_pages (page context) / dbo.seo_findings (linked by id, no FK: findings are
            superseded across crawls) / dbo.plans + dbo.plan_features (AI credits) / dbo.usage_counters + dbo.usage_events (metering).
 BUILD (only what is missing):
   1. dbo.seo_page_recommendations           one row per page recommendation (deterministic fingerprint for rule records)
   2. dbo.seo_page_recommendation_versions   append-only version history (never overwritten, never cascaded)
   3. dbo.seo_page_recommendation_audit      append-only action audit (who / when / what)
   4. dbo.seo_ai_usage_logs                  tenant-scoped AI generation usage (per feature, page, credits; idempotent per key)
   5. dbo.seo_recommendation_settings        organization-level recommendation preferences (no secrets)
   6. plan_features seed for onpage_ai_credits (monthly credits; Free plan disabled)
 No foreign key cascades. Nothing is dropped, deleted or updated except the idempotent plan_features MERGE.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_page_recommendations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_page_recommendations
    (
        id                  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_page_recommendations PRIMARY KEY,
        organization_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendations_org REFERENCES dbo.organizations (id),
        website_id          UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendations_website REFERENCES dbo.websites (id),
        crawl_job_id        UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_page_recommendations_job REFERENCES dbo.crawl_jobs (id),
        crawl_page_id       UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_page_recommendations_page REFERENCES dbo.crawl_pages (id),
        page_url            NVARCHAR(2048)    NOT NULL,
        recommendation_type NVARCHAR(30)      NOT NULL,
        rule_code           NVARCHAR(100)     NULL,
        priority            NVARCHAR(10)      NOT NULL,
        status              NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_page_recommendations_status DEFAULT N'Pending',
        source              NVARCHAR(10)      NOT NULL,
        title               NVARCHAR(300)     NOT NULL,
        description         NVARCHAR(2000)    NULL,
        suggested_action    NVARCHAR(4000)    NULL,
        details             NVARCHAR(4000)    NULL,
        tags_json           NVARCHAR(MAX)     NULL,
        finding_ids_json    NVARCHAR(MAX)     NULL,
        evidence_json       NVARCHAR(MAX)     NULL,
        assigned_user_id    UNIQUEIDENTIFIER  NULL,
        fingerprint         BINARY(32)        NULL,
        current_version     INT               NOT NULL CONSTRAINT DF_seo_page_recommendations_version DEFAULT 1,
        created_by          UNIQUEIDENTIFIER  NULL,
        updated_by          UNIQUEIDENTIFIER  NULL,
        created_at          DATETIMEOFFSET(7) NOT NULL,
        updated_at          DATETIMEOFFSET(7) NOT NULL,
        deleted_at          DATETIMEOFFSET(7) NULL, -- soft delete: versions and audit rows are history and are never cascaded or removed
        CONSTRAINT CK_seo_page_recommendations_type CHECK (recommendation_type IN (N'TitleOptimization', N'MetaDescription', N'HeadingOutline', N'ContentBrief', N'FaqIdeas', N'InternalLinks')),
        CONSTRAINT CK_seo_page_recommendations_priority CHECK (priority IN (N'Low', N'Medium', N'High')),
        CONSTRAINT CK_seo_page_recommendations_status CHECK (status IN (N'Pending', N'InReview', N'Approved', N'Dismissed', N'Completed')),
        CONSTRAINT CK_seo_page_recommendations_source CHECK (source IN (N'Rule', N'Ai', N'RuleAi')),
        CONSTRAINT CK_seo_page_recommendations_json CHECK ((tags_json IS NULL OR ISJSON(tags_json) = 1) AND (finding_ids_json IS NULL OR ISJSON(finding_ids_json) = 1) AND (evidence_json IS NULL OR ISJSON(evidence_json) = 1))
    );
END;

-- A rule-based recommendation exists once per (website, crawl context, page, type, rule): regeneration never duplicates it.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_page_recommendations_fingerprint' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendations'))
    CREATE UNIQUE INDEX UX_seo_page_recommendations_fingerprint ON dbo.seo_page_recommendations (website_id, fingerprint) WHERE fingerprint IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_recommendations_website_status' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendations'))
    CREATE INDEX IX_seo_page_recommendations_website_status ON dbo.seo_page_recommendations (organization_id, website_id, status);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_recommendations_website_priority' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendations'))
    CREATE INDEX IX_seo_page_recommendations_website_priority ON dbo.seo_page_recommendations (organization_id, website_id, priority);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_recommendations_crawl_job' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendations'))
    CREATE INDEX IX_seo_page_recommendations_crawl_job ON dbo.seo_page_recommendations (crawl_job_id) WHERE crawl_job_id IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_recommendations_crawl_page' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendations'))
    CREATE INDEX IX_seo_page_recommendations_crawl_page ON dbo.seo_page_recommendations (crawl_page_id) WHERE crawl_page_id IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_recommendations_type' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendations'))
    CREATE INDEX IX_seo_page_recommendations_type ON dbo.seo_page_recommendations (organization_id, website_id, recommendation_type);

IF OBJECT_ID(N'dbo.seo_page_recommendation_versions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_page_recommendation_versions
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_page_recommendation_versions PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendation_versions_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendation_versions_website REFERENCES dbo.websites (id),
        recommendation_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendation_versions_rec REFERENCES dbo.seo_page_recommendations (id),
        version_number    INT               NOT NULL,
        previous_json     NVARCHAR(MAX)     NULL,
        content_json      NVARCHAR(MAX)     NOT NULL,
        status            NVARCHAR(20)      NOT NULL,
        change_summary    NVARCHAR(500)     NOT NULL,
        change_source     NVARCHAR(10)      NOT NULL,
        changed_by        UNIQUEIDENTIFIER  NULL,
        changed_at        DATETIMEOFFSET(7) NOT NULL,
        ai_generation_id  UNIQUEIDENTIFIER  NULL,
        CONSTRAINT CK_seo_page_recommendation_versions_source CHECK (change_source IN (N'Rule', N'Ai', N'Manual')),
        CONSTRAINT CK_seo_page_recommendation_versions_json CHECK (ISJSON(content_json) = 1 AND (previous_json IS NULL OR ISJSON(previous_json) = 1))
    );
END;

-- Version numbers are unique per recommendation: a concurrent writer loses instead of overwriting history.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_page_recommendation_versions_number' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendation_versions'))
    CREATE UNIQUE INDEX UX_seo_page_recommendation_versions_number ON dbo.seo_page_recommendation_versions (recommendation_id, version_number);

IF OBJECT_ID(N'dbo.seo_page_recommendation_audit', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_page_recommendation_audit
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_page_recommendation_audit PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendation_audit_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendation_audit_website REFERENCES dbo.websites (id),
        recommendation_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_page_recommendation_audit_rec REFERENCES dbo.seo_page_recommendations (id),
        action            NVARCHAR(40)      NOT NULL,
        actor_user_id     UNIQUEIDENTIFIER  NULL,
        details           NVARCHAR(1000)    NULL,
        occurred_at       DATETIMEOFFSET(7) NOT NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_recommendation_audit_rec' AND object_id = OBJECT_ID(N'dbo.seo_page_recommendation_audit'))
    CREATE INDEX IX_seo_page_recommendation_audit_rec ON dbo.seo_page_recommendation_audit (organization_id, recommendation_id, occurred_at DESC);

IF OBJECT_ID(N'dbo.seo_ai_usage_logs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_ai_usage_logs
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_ai_usage_logs PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_ai_usage_logs_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_ai_usage_logs_website REFERENCES dbo.websites (id),
        recommendation_id UNIQUEIDENTIFIER  NULL,
        crawl_page_id     UNIQUEIDENTIFIER  NULL,
        page_url          NVARCHAR(2048)    NULL,
        generation_type   NVARCHAR(20)      NOT NULL,
        credits           INT               NOT NULL,
        idempotency_key   NVARCHAR(100)     NOT NULL,
        model             NVARCHAR(100)     NULL,
        response_json     NVARCHAR(MAX)     NULL,
        created_by        UNIQUEIDENTIFIER  NULL,
        created_at        DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_ai_usage_logs_credits CHECK (credits >= 0),
        CONSTRAINT CK_seo_ai_usage_logs_type CHECK (generation_type IN (N'TitleMeta', N'HeadingOutline', N'ContentBrief', N'FaqIdeas', N'InternalLinks', N'CustomPrompt', N'Explain'))
    );
END;

-- A retry with the same key finds the stored success and is never charged twice.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_ai_usage_logs_key' AND object_id = OBJECT_ID(N'dbo.seo_ai_usage_logs'))
    CREATE UNIQUE INDEX UX_seo_ai_usage_logs_key ON dbo.seo_ai_usage_logs (organization_id, idempotency_key);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_ai_usage_logs_org_created' AND object_id = OBJECT_ID(N'dbo.seo_ai_usage_logs'))
    CREATE INDEX IX_seo_ai_usage_logs_org_created ON dbo.seo_ai_usage_logs (organization_id, created_at DESC);

IF OBJECT_ID(N'dbo.seo_recommendation_settings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_recommendation_settings
    (
        organization_id         UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_recommendation_settings PRIMARY KEY CONSTRAINT FK_seo_recommendation_settings_org REFERENCES dbo.organizations (id),
        rule_based_enabled      BIT               NOT NULL CONSTRAINT DF_seo_recommendation_settings_rule DEFAULT 1,
        ai_enabled              BIT               NOT NULL CONSTRAINT DF_seo_recommendation_settings_ai DEFAULT 1,
        default_status          NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_recommendation_settings_status DEFAULT N'Pending',
        default_priority        NVARCHAR(10)      NOT NULL CONSTRAINT DF_seo_recommendation_settings_priority DEFAULT N'Medium',
        default_assignee_id     UNIQUEIDENTIFIER  NULL,
        create_fix_task_default BIT               NOT NULL CONSTRAINT DF_seo_recommendation_settings_fixtask DEFAULT 0,
        show_ai_usage           BIT               NOT NULL CONSTRAINT DF_seo_recommendation_settings_showusage DEFAULT 1,
        max_ai_credits_per_day  INT               NULL,
        allowed_model           NVARCHAR(100)     NULL,
        temperature             DECIMAL(3, 2)     NOT NULL CONSTRAINT DF_seo_recommendation_settings_temp DEFAULT 0.4,
        include_page_facts      BIT               NOT NULL CONSTRAINT DF_seo_recommendation_settings_facts DEFAULT 1,
        updated_by              UNIQUEIDENTIFIER  NULL,
        updated_at              DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_recommendation_settings_status CHECK (default_status IN (N'Pending', N'InReview')),
        CONSTRAINT CK_seo_recommendation_settings_priority CHECK (default_priority IN (N'Low', N'Medium', N'High')),
        CONSTRAINT CK_seo_recommendation_settings_temp CHECK (temperature >= 0 AND temperature <= 1),
        CONSTRAINT CK_seo_recommendation_settings_cap CHECK (max_ai_credits_per_day IS NULL OR max_ai_credits_per_day >= 0)
    );
END;

-- Plan feature: onpage_ai_credits (monthly credits). Free is disabled; limits are product assumptions to confirm (DG-ON-016 owns plan entitlements).
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'onpage_ai_credits' AS feature_code,
           CAST(CASE p.code WHEN 0 THEN 0 WHEN 1 THEN 200 WHEN 2 THEN 1000 ELSE 5000 END AS BIGINT) AS numeric_limit,
           CASE WHEN p.code = 0 THEN 0 ELSE 1 END AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
