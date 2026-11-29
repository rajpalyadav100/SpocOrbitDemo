/*
 DG-ON-012 - Page Performance and Core Web Vitals (SQL Server, dbo schema).
 Forward-only, additive and idempotent (the migrator wraps the script in one transaction; GO separates batches where a new column is referenced).

 REUSE: dbo.organizations / dbo.websites / dbo.crawl_jobs / dbo.crawl_pages (pages to measure; no page, website or crawl table is created),
        dbo.plan_features (entitlement seed), dbo.usage_counters / usage_events (existing metering).
 Discovery: dbo.seo_page_performance_metrics already exists (V043__SEO_PagePerformanceMetrics.sql) and is REUSED and extended, not duplicated. Existing recommendation and finding
 tables cannot represent performance data: seo_page_recommendations restricts recommendation_type to SEO copy types by a CHECK constraint, and seo_findings has no metric, evidence or
 detected-vs-estimated columns, so performance issues and recommendations get their own tables.
 This script only adds:
   1. dbo.seo_performance_audits               audit run queue (one active audit per website) with progress
   2. dbo.seo_performance_audit_targets        one row per page and device of an audit: provider status, attempts, compact provider diagnostics
   3. dbo.seo_page_performance_metrics         (existing) extended with audit_id and test_conditions, SCORE allowed, unique per audit/page/device/type/metric. A metric the provider did not return has NO row (never 0)
   4. dbo.seo_performance_issues               issues derived from provider diagnostics (Detected vs Opportunity), unique per audit, page, device and rule
   5. dbo.seo_performance_recommendations      rule-based recommendations (unique fingerprint per audit, page and rule) with the stored AI explanation
   6. plan_features seed for onpage_performance_pages (monthly measurements)
 Nothing is dropped, deleted or updated except the idempotent plan_features MERGE, and no cascading rules are added, so history stays available.
 Raw provider responses are intentionally not stored (retention not confirmed); only the compact diagnostics used as evidence are kept.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_performance_audits', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_audits
    (
        id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_audits PRIMARY KEY,
        organization_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_audits_org REFERENCES dbo.organizations (id),
        website_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_audits_website REFERENCES dbo.websites (id),
        crawl_job_id    UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_audits_job REFERENCES dbo.crawl_jobs (id),
        scope           NVARCHAR(20)      NOT NULL,
        devices         NVARCHAR(40)      NOT NULL,
        provider        NVARCHAR(50)      NOT NULL,
        status          NVARCHAR(30)      NOT NULL,
        attempt_count   INT               NOT NULL CONSTRAINT DF_seo_performance_audits_attempts DEFAULT 0,
        targets_total   INT               NOT NULL CONSTRAINT DF_seo_performance_audits_total DEFAULT 0,
        targets_done    INT               NOT NULL CONSTRAINT DF_seo_performance_audits_done DEFAULT 0,
        targets_failed  INT               NOT NULL CONSTRAINT DF_seo_performance_audits_failed DEFAULT 0,
        error_code      NVARCHAR(100)     NULL,
        requested_by    UNIQUEIDENTIFIER  NULL,
        requested_at    DATETIMEOFFSET(7) NOT NULL,
        claimed_at      DATETIMEOFFSET(7) NULL,
        started_at      DATETIMEOFFSET(7) NULL,
        completed_at    DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_performance_audits_scope CHECK (scope IN (N'Website', N'Pages')),
        CONSTRAINT CK_seo_performance_audits_status CHECK (status IN (N'Pending', N'Running', N'Completed', N'CompletedWithErrors', N'Failed')),
        CONSTRAINT CK_seo_performance_audits_counts CHECK (attempt_count >= 0 AND targets_total >= 0 AND targets_done >= 0 AND targets_failed >= 0)
    );
END;

-- Idempotent submission: only one active (Pending/Running) audit per website.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_performance_audits_active_website' AND object_id = OBJECT_ID(N'dbo.seo_performance_audits'))
    CREATE UNIQUE INDEX UX_seo_performance_audits_active_website ON dbo.seo_performance_audits (website_id)
        WHERE status IN (N'Pending', N'Running');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_audits_queue' AND object_id = OBJECT_ID(N'dbo.seo_performance_audits'))
    CREATE INDEX IX_seo_performance_audits_queue ON dbo.seo_performance_audits (status, requested_at)
        WHERE status IN (N'Pending', N'Running');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_audits_website' AND object_id = OBJECT_ID(N'dbo.seo_performance_audits'))
    CREATE INDEX IX_seo_performance_audits_website ON dbo.seo_performance_audits (organization_id, website_id, requested_at DESC);

IF OBJECT_ID(N'dbo.seo_performance_audit_targets', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_audit_targets
    (
        id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_audit_targets PRIMARY KEY,
        organization_id  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_audit_targets_org REFERENCES dbo.organizations (id),
        audit_id         UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_audit_targets_audit REFERENCES dbo.seo_performance_audits (id),
        website_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_audit_targets_website REFERENCES dbo.websites (id),
        crawl_page_id    UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_audit_targets_page REFERENCES dbo.crawl_pages (id),
        page_url         NVARCHAR(2048)    NOT NULL,
        device           NVARCHAR(20)      NOT NULL,
        status           NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_performance_audit_targets_status DEFAULT N'Pending',
        attempt_count    INT               NOT NULL CONSTRAINT DF_seo_performance_audit_targets_attempts DEFAULT 0,
        error_code       NVARCHAR(100)     NULL,
        provider_version NVARCHAR(100)     NULL,
        measured_at      DATETIMEOFFSET(7) NULL,
        diagnostics_json NVARCHAR(MAX)     NULL,
        created_at       DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_performance_audit_targets_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at       DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_performance_audit_targets_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_performance_audit_targets_device CHECK (device IN (N'Mobile', N'Desktop', N'Tablet', N'Unknown')),
        CONSTRAINT CK_seo_performance_audit_targets_status CHECK (status IN (N'Pending', N'Succeeded', N'Partial', N'Unavailable', N'Failed')),
        CONSTRAINT CK_seo_performance_audit_targets_json CHECK (diagnostics_json IS NULL OR ISJSON(diagnostics_json) = 1)
    );
END;

-- A page is measured once per device per audit: queuing or re-processing never duplicates a provider request.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_performance_audit_targets_page_device' AND object_id = OBJECT_ID(N'dbo.seo_performance_audit_targets'))
    CREATE UNIQUE INDEX UX_seo_performance_audit_targets_page_device ON dbo.seo_performance_audit_targets (audit_id, crawl_page_id, device);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_audit_targets_status' AND object_id = OBJECT_ID(N'dbo.seo_performance_audit_targets'))
    CREATE INDEX IX_seo_performance_audit_targets_status ON dbo.seo_performance_audit_targets (audit_id, status);

-- Metrics: REUSE the existing dbo.seo_page_performance_metrics created by V043__SEO_PagePerformanceMetrics.sql (device_type, source, source_version, metric_rating, nullable
-- metric_value). It is only extended, additively: audit_id (which audit produced the row), test_conditions, 'SCORE' allowed in the metric code CHECK, and the audit/idempotency indexes.
-- If it is somehow absent (it is created by the earlier script), fail loudly instead of creating a second, different table.
IF OBJECT_ID(N'dbo.seo_page_performance_metrics', N'U') IS NULL
    THROW 50043, N'dbo.seo_page_performance_metrics is missing: V043__SEO_PagePerformanceMetrics.sql must be applied first.', 1;

IF COL_LENGTH(N'dbo.seo_page_performance_metrics', N'audit_id') IS NULL
    ALTER TABLE dbo.seo_page_performance_metrics ADD audit_id UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.seo_page_performance_metrics', N'test_conditions') IS NULL
    ALTER TABLE dbo.seo_page_performance_metrics ADD test_conditions NVARCHAR(1000) NULL;
GO

-- New columns are referenced below, so this runs as its own batch.
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_seo_page_performance_metrics_audit' AND parent_object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics'))
    ALTER TABLE dbo.seo_page_performance_metrics ADD CONSTRAINT FK_seo_page_performance_metrics_audit FOREIGN KEY (audit_id) REFERENCES dbo.seo_performance_audits (id);

-- The official provider score is stored as metric_code SCORE (Lab). Widen the CHECK once; idempotent.
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_seo_page_performance_metrics_metric_code' AND parent_object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics')
           AND definition NOT LIKE N'%SCORE%')
BEGIN
    ALTER TABLE dbo.seo_page_performance_metrics DROP CONSTRAINT CK_seo_page_performance_metrics_metric_code;
    ALTER TABLE dbo.seo_page_performance_metrics ADD CONSTRAINT CK_seo_page_performance_metrics_metric_code
        CHECK (metric_code IN (N'SCORE', N'LCP', N'INP', N'CLS', N'FCP', N'TTFB', N'SI'));
END;

-- Duplicate prevention: the same metric of the same audit, page, device and Lab/Field is stored once (rows written by this feature always carry audit_id).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_page_performance_metrics_audit_key' AND object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics'))
    CREATE UNIQUE INDEX UX_seo_page_performance_metrics_audit_key ON dbo.seo_page_performance_metrics (audit_id, crawl_page_id, device_type, measurement_type, metric_code)
        WHERE audit_id IS NOT NULL AND crawl_page_id IS NOT NULL;

-- Tenant + page history reads and the latest-per-page list.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_performance_metrics_org_page' AND object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics'))
    CREATE INDEX IX_seo_page_performance_metrics_org_page ON dbo.seo_page_performance_metrics (organization_id, website_id, crawl_page_id, measured_at DESC)
        INCLUDE (device_type, measurement_type, metric_code, metric_value, metric_rating, audit_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_page_performance_metrics_audit' AND object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics'))
    CREATE INDEX IX_seo_page_performance_metrics_audit ON dbo.seo_page_performance_metrics (audit_id, device_type, measurement_type) WHERE audit_id IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.seo_performance_issues', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_issues
    (
        id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_issues PRIMARY KEY,
        organization_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_issues_org REFERENCES dbo.organizations (id),
        website_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_issues_website REFERENCES dbo.websites (id),
        audit_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_issues_audit REFERENCES dbo.seo_performance_audits (id),
        crawl_page_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_issues_page REFERENCES dbo.crawl_pages (id),
        page_url        NVARCHAR(2048)    NOT NULL,
        device          NVARCHAR(20)      NOT NULL,
        rule_code       NVARCHAR(30)      NOT NULL,
        rule_version    NVARCHAR(20)      NOT NULL,
        title           NVARCHAR(300)     NOT NULL,
        kind            NVARCHAR(20)      NOT NULL,
        metric_code     NVARCHAR(10)      NULL,
        severity        NVARCHAR(10)      NOT NULL,
        evidence_json   NVARCHAR(MAX)     NULL,
        source          NVARCHAR(50)      NOT NULL,
        savings_ms      DECIMAL(18, 2)    NULL,
        savings_bytes   DECIMAL(18, 2)    NULL,
        detected_at     DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_performance_issues_kind CHECK (kind IN (N'Detected', N'Opportunity')),
        CONSTRAINT CK_seo_performance_issues_severity CHECK (severity IN (N'Info', N'Warning', N'Error')),
        CONSTRAINT CK_seo_performance_issues_device CHECK (device IN (N'Mobile', N'Desktop', N'Tablet', N'Unknown')),
        CONSTRAINT CK_seo_performance_issues_json CHECK (evidence_json IS NULL OR ISJSON(evidence_json) = 1)
    );
END;

-- No duplicate issue for the same page, device and rule within an audit.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_performance_issues_key' AND object_id = OBJECT_ID(N'dbo.seo_performance_issues'))
    CREATE UNIQUE INDEX UX_seo_performance_issues_key ON dbo.seo_performance_issues (audit_id, crawl_page_id, device, rule_code);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_issues_page' AND object_id = OBJECT_ID(N'dbo.seo_performance_issues'))
    CREATE INDEX IX_seo_performance_issues_page ON dbo.seo_performance_issues (organization_id, website_id, crawl_page_id, audit_id);

IF OBJECT_ID(N'dbo.seo_performance_recommendations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_recommendations
    (
        id                   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_recommendations PRIMARY KEY,
        organization_id      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_recommendations_org REFERENCES dbo.organizations (id),
        website_id           UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_recommendations_website REFERENCES dbo.websites (id),
        audit_id             UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_recommendations_audit REFERENCES dbo.seo_performance_audits (id),
        crawl_page_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_recommendations_page REFERENCES dbo.crawl_pages (id),
        page_url             NVARCHAR(2048)    NOT NULL,
        issue_id             UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_performance_recommendations_issue REFERENCES dbo.seo_performance_issues (id),
        metric_code          NVARCHAR(10)      NULL,
        category             NVARCHAR(60)      NOT NULL,
        rule_code            NVARCHAR(30)      NOT NULL,
        title                NVARCHAR(300)     NOT NULL,
        description          NVARCHAR(2000)    NOT NULL,
        suggested_action     NVARCHAR(2000)    NOT NULL,
        priority             NVARCHAR(10)      NOT NULL,
        effort               NVARCHAR(10)      NOT NULL,
        est_savings_ms       DECIMAL(18, 2)    NULL,
        est_savings_bytes    DECIMAL(18, 2)    NULL,
        source               NVARCHAR(10)      NOT NULL CONSTRAINT DF_seo_performance_recommendations_source DEFAULT N'Rule',
        status               NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_performance_recommendations_status DEFAULT N'Pending',
        fingerprint          NVARCHAR(64)      NOT NULL,
        ai_explanation_json  NVARCHAR(MAX)     NULL,
        created_at           DATETIMEOFFSET(7) NOT NULL,
        updated_at           DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_performance_recommendations_priority CHECK (priority IN (N'Low', N'Medium', N'High')),
        CONSTRAINT CK_seo_performance_recommendations_effort CHECK (effort IN (N'Low', N'Medium', N'High')),
        CONSTRAINT CK_seo_performance_recommendations_source CHECK (source IN (N'Rule', N'Ai')),
        CONSTRAINT CK_seo_performance_recommendations_status CHECK (status IN (N'Pending', N'InReview', N'Approved', N'Dismissed', N'Completed')),
        CONSTRAINT CK_seo_performance_recommendations_json CHECK (ai_explanation_json IS NULL OR ISJSON(ai_explanation_json) = 1)
    );
END;

-- A recommendation exists once per (audit, page, rule): regeneration never duplicates it.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_performance_recommendations_fingerprint' AND object_id = OBJECT_ID(N'dbo.seo_performance_recommendations'))
    CREATE UNIQUE INDEX UX_seo_performance_recommendations_fingerprint ON dbo.seo_performance_recommendations (website_id, fingerprint);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_recommendations_website' AND object_id = OBJECT_ID(N'dbo.seo_performance_recommendations'))
    CREATE INDEX IX_seo_performance_recommendations_website ON dbo.seo_performance_recommendations (organization_id, website_id, audit_id, priority);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_recommendations_page' AND object_id = OBJECT_ID(N'dbo.seo_performance_recommendations'))
    CREATE INDEX IX_seo_performance_recommendations_page ON dbo.seo_performance_recommendations (crawl_page_id);

-- Plan feature: onpage_performance_pages (monthly measurements, one per page and device). Free has a small trial allowance; limits are product assumptions to confirm
-- (DG-ON-016 owns plan entitlements). NOT MATCHED only: an existing row is never overwritten.
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'onpage_performance_pages' AS feature_code,
           CAST(CASE p.code WHEN 0 THEN 20 WHEN 1 THEN 500 WHEN 2 THEN 2500 ELSE 10000 END AS BIGINT) AS numeric_limit,
           CAST(1 AS BIT) AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
