/*
 DG-ON-012 Flow 2 - Page-wise performance fix plans, implementation tracking and before/after comparison (SQL Server, dbo schema).
 Forward-only, additive and idempotent (the migrator wraps the script in one transaction).

 REUSE: dbo.organizations / dbo.websites / dbo.crawl_pages (the page), dbo.users (assignee), dbo.seo_performance_audits (baseline and re-audit runs, created by V045),
        dbo.seo_performance_recommendations (the recommendation a checklist item implements), dbo.seo_page_performance_metrics (the measurements that are compared).
 The Fix Center tables (fix_recommendations, fix_verifications, fix_audit_events, fix_audit_log, problem_resolutions) are keyed by problem findings and fingerprints and are NOT
 extended: fix_audit_events has an action CHECK list and an append-only trigger, so performance plan history gets its own append-only table instead (audit_event_id is a nullable
 reference reserved for a Fix Center audit event).
 This script only adds:
   1. dbo.seo_performance_fix_plans        one page-specific plan (page, website, baseline audit, optional target score)
   2. dbo.seo_performance_fix_plan_items   checklist items (optionally linked to a recommendation); unique per plan and recommendation
   3. dbo.seo_performance_fix_history      append-only plan / item / re-audit / comparison history (idempotent through dedupe_key)
   4. dbo.seo_performance_comparisons      persisted baseline vs re-audit comparison rows with their source context (never updated or deleted)
 Nothing is dropped, deleted or updated, and no cascading rules are added, so history stays available. The baseline audit and its metrics are never touched.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_performance_fix_plans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_fix_plans
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_fix_plans PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_plans_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_plans_website REFERENCES dbo.websites (id),
        crawl_page_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_plans_page REFERENCES dbo.crawl_pages (id),
        page_url          NVARCHAR(2048)    NOT NULL,
        baseline_audit_id UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_plans_audit REFERENCES dbo.seo_performance_audits (id),
        target_score      DECIMAL(5, 2)     NULL,
        title             NVARCHAR(200)     NOT NULL,
        description       NVARCHAR(2000)    NULL,
        status            NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_performance_fix_plans_status DEFAULT N'Active',
        created_by        UNIQUEIDENTIFIER  NULL,
        created_at        DATETIMEOFFSET(7) NOT NULL,
        updated_at        DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_performance_fix_plans_status CHECK (status IN (N'Active', N'OnHold', N'Completed', N'Archived')),
        CONSTRAINT CK_seo_performance_fix_plans_target CHECK (target_score IS NULL OR (target_score >= 0 AND target_score <= 100))
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_fix_plans_website' AND object_id = OBJECT_ID(N'dbo.seo_performance_fix_plans'))
    CREATE INDEX IX_seo_performance_fix_plans_website ON dbo.seo_performance_fix_plans (organization_id, website_id, created_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_fix_plans_page' AND object_id = OBJECT_ID(N'dbo.seo_performance_fix_plans'))
    CREATE INDEX IX_seo_performance_fix_plans_page ON dbo.seo_performance_fix_plans (organization_id, crawl_page_id, created_at DESC);

IF OBJECT_ID(N'dbo.seo_performance_fix_plan_items', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_fix_plan_items
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_fix_plan_items PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_plan_items_org REFERENCES dbo.organizations (id),
        plan_id           UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_plan_items_plan REFERENCES dbo.seo_performance_fix_plans (id),
        recommendation_id UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_performance_fix_plan_items_rec REFERENCES dbo.seo_performance_recommendations (id),
        title             NVARCHAR(300)     NOT NULL,
        description       NVARCHAR(2000)    NULL,
        metric_code       NVARCHAR(10)      NULL,
        priority          NVARCHAR(10)      NOT NULL,
        effort            NVARCHAR(10)      NULL,
        instructions      NVARCHAR(2000)    NULL,
        assigned_user_id  UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_performance_fix_plan_items_user REFERENCES dbo.users (id),
        status            NVARCHAR(20)      NOT NULL CONSTRAINT DF_seo_performance_fix_plan_items_status DEFAULT N'Pending',
        started_at        DATETIMEOFFSET(7) NULL,
        completed_at      DATETIMEOFFSET(7) NULL,
        notes             NVARCHAR(2000)    NULL,
        created_at        DATETIMEOFFSET(7) NOT NULL,
        updated_at        DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_performance_fix_plan_items_status CHECK (status IN (N'Pending', N'InProgress', N'Completed', N'Blocked', N'Deferred')),
        CONSTRAINT CK_seo_performance_fix_plan_items_priority CHECK (priority IN (N'Low', N'Medium', N'High')),
        CONSTRAINT CK_seo_performance_fix_plan_items_effort CHECK (effort IS NULL OR effort IN (N'Low', N'Medium', N'High'))
    );
END;

-- A recommendation is on a plan once: adding it again never creates a second checklist item.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_performance_fix_plan_items_rec' AND object_id = OBJECT_ID(N'dbo.seo_performance_fix_plan_items'))
    CREATE UNIQUE INDEX UX_seo_performance_fix_plan_items_rec ON dbo.seo_performance_fix_plan_items (plan_id, recommendation_id) WHERE recommendation_id IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_fix_plan_items_plan' AND object_id = OBJECT_ID(N'dbo.seo_performance_fix_plan_items'))
    CREATE INDEX IX_seo_performance_fix_plan_items_plan ON dbo.seo_performance_fix_plan_items (organization_id, plan_id, created_at);

IF OBJECT_ID(N'dbo.seo_performance_fix_history', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_fix_history
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_fix_history PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_history_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_history_website REFERENCES dbo.websites (id),
        crawl_page_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_fix_history_page REFERENCES dbo.crawl_pages (id),
        plan_id           UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_performance_fix_history_plan REFERENCES dbo.seo_performance_fix_plans (id),
        item_id           UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_performance_fix_history_item REFERENCES dbo.seo_performance_fix_plan_items (id),
        event_type        NVARCHAR(30)      NOT NULL,
        previous_status   NVARCHAR(20)      NULL,
        new_status        NVARCHAR(20)      NULL,
        recommendation_id UNIQUEIDENTIFIER  NULL,
        audit_id          UNIQUEIDENTIFIER  NULL,
        baseline_audit_id UNIQUEIDENTIFIER  NULL,
        audit_event_id    UNIQUEIDENTIFIER  NULL,
        notes             NVARCHAR(2000)    NULL,
        changed_by        UNIQUEIDENTIFIER  NULL,
        changed_at        DATETIMEOFFSET(7) NOT NULL,
        dedupe_key        NVARCHAR(100)     NULL,
        CONSTRAINT CK_seo_performance_fix_history_event CHECK (event_type IN (N'PlanCreated', N'PlanUpdated', N'PlanStatusChanged', N'ItemAdded', N'ItemUpdated',
                                                                              N'ItemStatusChanged', N'ReauditRequested', N'ComparisonCreated'))
    );
END;

-- Repeating a re-audit or comparison request records its history event once.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_performance_fix_history_dedupe' AND object_id = OBJECT_ID(N'dbo.seo_performance_fix_history'))
    CREATE UNIQUE INDEX UX_seo_performance_fix_history_dedupe ON dbo.seo_performance_fix_history (dedupe_key) WHERE dedupe_key IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_fix_history_plan' AND object_id = OBJECT_ID(N'dbo.seo_performance_fix_history'))
    CREATE INDEX IX_seo_performance_fix_history_plan ON dbo.seo_performance_fix_history (organization_id, plan_id, changed_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_fix_history_page' AND object_id = OBJECT_ID(N'dbo.seo_performance_fix_history'))
    CREATE INDEX IX_seo_performance_fix_history_page ON dbo.seo_performance_fix_history (organization_id, website_id, crawl_page_id, changed_at DESC);

IF OBJECT_ID(N'dbo.seo_performance_comparisons', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_performance_comparisons
    (
        id                         UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_performance_comparisons PRIMARY KEY,
        organization_id            UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_comparisons_org REFERENCES dbo.organizations (id),
        website_id                 UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_comparisons_website REFERENCES dbo.websites (id),
        crawl_page_id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_comparisons_page REFERENCES dbo.crawl_pages (id),
        plan_id                    UNIQUEIDENTIFIER  NULL CONSTRAINT FK_seo_performance_comparisons_plan REFERENCES dbo.seo_performance_fix_plans (id),
        baseline_audit_id          UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_comparisons_baseline REFERENCES dbo.seo_performance_audits (id),
        reaudit_id                 UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_performance_comparisons_reaudit REFERENCES dbo.seo_performance_audits (id),
        metric_code                NVARCHAR(10)      NOT NULL,
        device                     NVARCHAR(20)      NOT NULL,
        measurement_type           NVARCHAR(10)      NOT NULL,
        baseline_value             DECIMAL(18, 4)    NULL,
        updated_value              DECIMAL(18, 4)    NULL,
        difference                 DECIMAL(18, 4)    NULL,
        improvement_percent        DECIMAL(18, 2)    NULL,
        outcome                    NVARCHAR(20)      NOT NULL,
        unavailable_reason         NVARCHAR(300)     NULL,
        baseline_measurement_type  NVARCHAR(10)      NULL,
        updated_measurement_type   NVARCHAR(10)      NULL,
        baseline_provider          NVARCHAR(50)      NULL,
        updated_provider           NVARCHAR(50)      NULL,
        baseline_measured_at       DATETIMEOFFSET(7) NULL,
        updated_measured_at        DATETIMEOFFSET(7) NULL,
        created_by                 UNIQUEIDENTIFIER  NULL,
        compared_at                DATETIMEOFFSET(7) NOT NULL,
        CONSTRAINT CK_seo_performance_comparisons_outcome CHECK (outcome IN (N'Improved', N'Regressed', N'Unchanged', N'Unavailable')),
        CONSTRAINT CK_seo_performance_comparisons_type CHECK (measurement_type IN (N'Lab', N'Field'))
    );
END;

-- One row per metric of a baseline/re-audit pair: repeating the comparison never duplicates it, and stored comparisons are kept as history (rows are only ever inserted).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_performance_comparisons_key' AND object_id = OBJECT_ID(N'dbo.seo_performance_comparisons'))
    CREATE UNIQUE INDEX UX_seo_performance_comparisons_key ON dbo.seo_performance_comparisons (baseline_audit_id, reaudit_id, crawl_page_id, device, measurement_type, metric_code);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_performance_comparisons_page' AND object_id = OBJECT_ID(N'dbo.seo_performance_comparisons'))
    CREATE INDEX IX_seo_performance_comparisons_page ON dbo.seo_performance_comparisons (organization_id, website_id, crawl_page_id, compared_at DESC);
