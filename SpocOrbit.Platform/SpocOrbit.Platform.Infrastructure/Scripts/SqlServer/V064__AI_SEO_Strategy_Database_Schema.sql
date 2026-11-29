/*
    DG-OFF-006 — AI SEO Research and Strategy Agent
    SQL Server database schema for the existing SpocOrbit MVC monolith.

    Tables:
      dbo.off_page_strategies
      dbo.off_page_strategy_items
      dbo.off_page_strategy_runs

    Reuse existing:
      dbo.websites
      Existing organization/user/authorization/entitlement/audit tables
      DG-OFF-002 discovery and crawl entities
      DG-OFF-003 backlink and verification entities
      DG-OFF-004 competitor and link-gap entities
      Existing AI gateway, model configuration, worker, scheduler and queue infrastructure

    IMPORTANT:
      - Confirm actual existing table names, column names and key types before deployment.
      - This script assumes dbo.websites.id is UNIQUEIDENTIFIER.
      - Optional source references are stored as IDs/JSON where the referenced module's
        deployed schema is not guaranteed; add foreign keys only after schema inspection.
      - AI-generated recommendations must retain source evidence and must not fabricate facts.
*/

SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    /* ---------------------------------------------------------------
       1. Strategy master
       One strategy represents a website-specific SEO strategy plan,
       e.g. monthly growth plan, campaign strategy or refresh.
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_strategies', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_strategies
        (
            id                      UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_strategies_id DEFAULT NEWSEQUENTIALID(),

            organization_id         UNIQUEIDENTIFIER NOT NULL,
            website_id              UNIQUEIDENTIFIER NOT NULL,

            strategy_name           NVARCHAR(250) NOT NULL,
            strategy_description    NVARCHAR(2000) NULL,
            strategy_type            NVARCHAR(40) NOT NULL
                CONSTRAINT DF_off_page_strategies_type DEFAULT(N'growth'),

            status                  NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_strategies_status DEFAULT(N'draft'),

            priority                NVARCHAR(20) NOT NULL
                CONSTRAINT DF_off_page_strategies_priority DEFAULT(N'medium'),

            target_country          NVARCHAR(100) NULL,
            target_language         NVARCHAR(50) NULL,
            industry                NVARCHAR(200) NULL,

            primary_goal            NVARCHAR(60) NULL,
            goals_json              NVARCHAR(MAX) NULL,
            target_audience_json    NVARCHAR(MAX) NULL,
            topic_clusters_json     NVARCHAR(MAX) NULL,
            target_keywords_json    NVARCHAR(MAX) NULL,
            target_pages_json       NVARCHAR(MAX) NULL,

            strategy_summary        NVARCHAR(MAX) NULL,
            strategy_rationale      NVARCHAR(MAX) NULL,
            assumptions_json        NVARCHAR(MAX) NULL,
            constraints_json        NVARCHAR(MAX) NULL,

            planning_period_start   DATE NULL,
            planning_period_end     DATE NULL,
            generated_by            NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_strategies_generated_by DEFAULT(N'ai'),

            ai_model_reference      NVARCHAR(200) NULL,
            ai_prompt_version       NVARCHAR(100) NULL,

            latest_run_id           UNIQUEIDENTIFIER NULL,
            approved_at             DATETIMEOFFSET(7) NULL,
            approved_by             UNIQUEIDENTIFIER NULL,
            archived_at             DATETIMEOFFSET(7) NULL,

            created_by              UNIQUEIDENTIFIER NULL,
            updated_by              UNIQUEIDENTIFIER NULL,
            created_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_strategies_created DEFAULT(SYSDATETIMEOFFSET()),
            updated_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_strategies_updated DEFAULT(SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_strategies PRIMARY KEY CLUSTERED(id),

            CONSTRAINT FK_off_page_strategies_websites
                FOREIGN KEY(website_id) REFERENCES dbo.websites(id),

            CONSTRAINT CK_off_page_strategies_type
                CHECK(strategy_type IN(N'growth',N'backlink',N'digital_pr',N'local',N'content',N'custom')),

            CONSTRAINT CK_off_page_strategies_status
                CHECK(status IN(N'draft',N'pending_approval',N'approved',N'active',N'paused',N'completed',N'archived')),

            CONSTRAINT CK_off_page_strategies_priority
                CHECK(priority IN(N'low',N'medium',N'high',N'critical')),

            CONSTRAINT CK_off_page_strategies_generated_by
                CHECK(generated_by IN(N'ai',N'manual',N'hybrid')),

            CONSTRAINT CK_off_page_strategies_period
                CHECK(planning_period_end IS NULL OR planning_period_start IS NULL OR planning_period_end >= planning_period_start),

            CONSTRAINT CK_off_page_strategies_goals_json
                CHECK(goals_json IS NULL OR ISJSON(goals_json)=1),

            CONSTRAINT CK_off_page_strategies_audience_json
                CHECK(target_audience_json IS NULL OR ISJSON(target_audience_json)=1),

            CONSTRAINT CK_off_page_strategies_topics_json
                CHECK(topic_clusters_json IS NULL OR ISJSON(topic_clusters_json)=1),

            CONSTRAINT CK_off_page_strategies_keywords_json
                CHECK(target_keywords_json IS NULL OR ISJSON(target_keywords_json)=1),

            CONSTRAINT CK_off_page_strategies_pages_json
                CHECK(target_pages_json IS NULL OR ISJSON(target_pages_json)=1),

            CONSTRAINT CK_off_page_strategies_assumptions_json
                CHECK(assumptions_json IS NULL OR ISJSON(assumptions_json)=1),

            CONSTRAINT CK_off_page_strategies_constraints_json
                CHECK(constraints_json IS NULL OR ISJSON(constraints_json)=1)
        );
    END;

    /* ---------------------------------------------------------------
       2. Strategy items
       Individual recommended actions/deliverables in a strategy.
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_strategy_items', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_strategy_items
        (
            id                      UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_strategy_items_id DEFAULT NEWSEQUENTIALID(),

            organization_id         UNIQUEIDENTIFIER NOT NULL,
            website_id              UNIQUEIDENTIFIER NOT NULL,
            strategy_id             UNIQUEIDENTIFIER NOT NULL,

            parent_item_id          UNIQUEIDENTIFIER NULL,
            item_order              INT NOT NULL
                CONSTRAINT DF_off_page_strategy_items_order DEFAULT(1),

            item_type               NVARCHAR(50) NOT NULL,
            title                   NVARCHAR(250) NOT NULL,
            description             NVARCHAR(3000) NULL,
            rationale               NVARCHAR(2000) NULL,

            priority                NVARCHAR(20) NOT NULL
                CONSTRAINT DF_off_page_strategy_items_priority DEFAULT(N'medium'),

            status                  NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_strategy_items_status DEFAULT(N'proposed'),

            target_url               NVARCHAR(2048) NULL,
            target_domain            NVARCHAR(253) NULL,
            suggested_action         NVARCHAR(1000) NULL,

            expected_outcome         NVARCHAR(1000) NULL,
            success_metric            NVARCHAR(100) NULL,
            target_value              DECIMAL(18,4) NULL,
            target_unit               NVARCHAR(40) NULL,

            estimated_effort          NVARCHAR(30) NULL,
            estimated_cost             DECIMAL(18,2) NULL,
            cost_currency              CHAR(3) NULL,

            planned_start_date        DATE NULL,
            planned_due_date          DATE NULL,
            completed_at              DATETIMEOFFSET(7) NULL,

            owner_user_id             UNIQUEIDENTIFIER NULL,
            approval_required          BIT NOT NULL
                CONSTRAINT DF_off_page_strategy_items_approval DEFAULT(1),
            approved_at                DATETIMEOFFSET(7) NULL,
            approved_by                UNIQUEIDENTIFIER NULL,

            evidence_references_json   NVARCHAR(MAX) NULL,
            source_references_json     NVARCHAR(MAX) NULL,
            ai_recommendation_json     NVARCHAR(MAX) NULL,
            result_json                NVARCHAR(MAX) NULL,

            created_at                 DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_strategy_items_created DEFAULT(SYSDATETIMEOFFSET()),
            updated_at                 DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_strategy_items_updated DEFAULT(SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_strategy_items PRIMARY KEY CLUSTERED(id),

            CONSTRAINT FK_off_page_strategy_items_strategies
                FOREIGN KEY(strategy_id) REFERENCES dbo.off_page_strategies(id),

            CONSTRAINT FK_off_page_strategy_items_parent
                FOREIGN KEY(parent_item_id) REFERENCES dbo.off_page_strategy_items(id),

            CONSTRAINT CK_off_page_strategy_items_order
                CHECK(item_order > 0),

            CONSTRAINT CK_off_page_strategy_items_priority
                CHECK(priority IN(N'low',N'medium',N'high',N'critical')),

            CONSTRAINT CK_off_page_strategy_items_status
                CHECK(status IN(N'proposed',N'pending_approval',N'approved',N'in_progress',N'blocked',N'completed',N'dismissed',N'cancelled')),

            CONSTRAINT CK_off_page_strategy_items_effort
                CHECK(estimated_effort IS NULL OR estimated_effort IN(N'low',N'medium',N'high',N'unknown')),

            CONSTRAINT CK_off_page_strategy_items_cost
                CHECK(estimated_cost IS NULL OR estimated_cost >= 0),

            CONSTRAINT CK_off_page_strategy_items_target_value
                CHECK(target_value IS NULL OR target_value >= 0),

            CONSTRAINT CK_off_page_strategy_items_dates
                CHECK(planned_due_date IS NULL OR planned_start_date IS NULL OR planned_due_date >= planned_start_date),

            CONSTRAINT CK_off_page_strategy_items_evidence_json
                CHECK(evidence_references_json IS NULL OR ISJSON(evidence_references_json)=1),

            CONSTRAINT CK_off_page_strategy_items_sources_json
                CHECK(source_references_json IS NULL OR ISJSON(source_references_json)=1),

            CONSTRAINT CK_off_page_strategy_items_ai_json
                CHECK(ai_recommendation_json IS NULL OR ISJSON(ai_recommendation_json)=1),

            CONSTRAINT CK_off_page_strategy_items_result_json
                CHECK(result_json IS NULL OR ISJSON(result_json)=1)
        );
    END;

    /* ---------------------------------------------------------------
       3. Strategy generation/execution runs
       One row per AI generation, refresh or strategy evaluation run.
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_strategy_runs', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_strategy_runs
        (
            id                      UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_strategy_runs_id DEFAULT NEWSEQUENTIALID(),

            organization_id         UNIQUEIDENTIFIER NOT NULL,
            website_id              UNIQUEIDENTIFIER NOT NULL,
            strategy_id             UNIQUEIDENTIFIER NOT NULL,

            run_type                NVARCHAR(40) NOT NULL
                CONSTRAINT DF_off_page_strategy_runs_type DEFAULT(N'generate'),

            status                  NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_strategy_runs_status DEFAULT(N'queued'),

            execution_reference     NVARCHAR(200) NULL,
            idempotency_key         NVARCHAR(150) NULL,

            requested_by            UNIQUEIDENTIFIER NULL,
            requested_at            DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_strategy_runs_requested DEFAULT(SYSDATETIMEOFFSET()),
            started_at              DATETIMEOFFSET(7) NULL,
            completed_at            DATETIMEOFFSET(7) NULL,

            ai_model_reference      NVARCHAR(200) NULL,
            ai_prompt_version       NVARCHAR(100) NULL,
            input_context_json      NVARCHAR(MAX) NULL,
            source_evidence_json    NVARCHAR(MAX) NULL,

            items_generated         INT NULL,
            items_updated           INT NULL,
            items_skipped           INT NULL,

            output_summary          NVARCHAR(MAX) NULL,
            warnings_json           NVARCHAR(MAX) NULL,
            error_code              NVARCHAR(100) NULL,
            error_message           NVARCHAR(2000) NULL,

            created_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_strategy_runs_created DEFAULT(SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_strategy_runs PRIMARY KEY CLUSTERED(id),

            CONSTRAINT FK_off_page_strategy_runs_strategies
                FOREIGN KEY(strategy_id) REFERENCES dbo.off_page_strategies(id),

            CONSTRAINT CK_off_page_strategy_runs_type
                CHECK(run_type IN(N'generate',N'regenerate',N'refresh',N'evaluate',N'optimize')),

            CONSTRAINT CK_off_page_strategy_runs_status
                CHECK(status IN(N'queued',N'running',N'completed',N'partially_completed',N'failed',N'cancelled')),

            CONSTRAINT CK_off_page_strategy_runs_counts
                CHECK(
                    (items_generated IS NULL OR items_generated >= 0) AND
                    (items_updated IS NULL OR items_updated >= 0) AND
                    (items_skipped IS NULL OR items_skipped >= 0)
                ),

            CONSTRAINT CK_off_page_strategy_runs_dates
                CHECK(
                    (started_at IS NULL OR started_at >= requested_at) AND
                    (completed_at IS NULL OR started_at IS NULL OR completed_at >= started_at)
                ),

            CONSTRAINT CK_off_page_strategy_runs_input_json
                CHECK(input_context_json IS NULL OR ISJSON(input_context_json)=1),

            CONSTRAINT CK_off_page_strategy_runs_evidence_json
                CHECK(source_evidence_json IS NULL OR ISJSON(source_evidence_json)=1),

            CONSTRAINT CK_off_page_strategy_runs_warnings_json
                CHECK(warnings_json IS NULL OR ISJSON(warnings_json)=1)
        );
    END;

    /* ---------------------------------------------------------------
       4. Add latest-run FK after both referenced tables exist.
       --------------------------------------------------------------- */
    IF COL_LENGTH(N'dbo.off_page_strategies', N'latest_run_id') IS NOT NULL
       AND NOT EXISTS
       (
           SELECT 1 FROM sys.foreign_keys
           WHERE name=N'FK_off_page_strategies_latest_run'
             AND parent_object_id=OBJECT_ID(N'dbo.off_page_strategies')
       )
    BEGIN
        ALTER TABLE dbo.off_page_strategies WITH CHECK
        ADD CONSTRAINT FK_off_page_strategies_latest_run
            FOREIGN KEY(latest_run_id) REFERENCES dbo.off_page_strategy_runs(id);
    END;

    /* ---------------------------------------------------------------
       5. Indexes
       --------------------------------------------------------------- */
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_strategies_org_website_status' AND object_id=OBJECT_ID(N'dbo.off_page_strategies'))
        CREATE INDEX IX_off_page_strategies_org_website_status
        ON dbo.off_page_strategies(organization_id,website_id,status,updated_at DESC)
        INCLUDE(strategy_name,strategy_type,priority,planning_period_start,planning_period_end);

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_strategy_items_strategy_status' AND object_id=OBJECT_ID(N'dbo.off_page_strategy_items'))
        CREATE INDEX IX_off_page_strategy_items_strategy_status
        ON dbo.off_page_strategy_items(strategy_id,status,priority,item_order)
        INCLUDE(title,item_type,planned_due_date,approval_required);

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_strategy_items_org_website_due' AND object_id=OBJECT_ID(N'dbo.off_page_strategy_items'))
        CREATE INDEX IX_off_page_strategy_items_org_website_due
        ON dbo.off_page_strategy_items(organization_id,website_id,status,planned_due_date)
        INCLUDE(strategy_id,title,priority,owner_user_id);

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_strategy_runs_strategy_requested' AND object_id=OBJECT_ID(N'dbo.off_page_strategy_runs'))
        CREATE INDEX IX_off_page_strategy_runs_strategy_requested
        ON dbo.off_page_strategy_runs(strategy_id,requested_at DESC)
        INCLUDE(run_type,status,started_at,completed_at,items_generated,items_updated,items_skipped);

    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_strategy_runs_org_website_status' AND object_id=OBJECT_ID(N'dbo.off_page_strategy_runs'))
        CREATE INDEX IX_off_page_strategy_runs_org_website_status
        ON dbo.off_page_strategy_runs(organization_id,website_id,status,requested_at DESC)
        INCLUDE(strategy_id,run_type,execution_reference);

    /* Unique idempotency key per organization when supplied. */
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'UX_off_page_strategy_runs_org_idempotency' AND object_id=OBJECT_ID(N'dbo.off_page_strategy_runs'))
        CREATE UNIQUE INDEX UX_off_page_strategy_runs_org_idempotency
        ON dbo.off_page_strategy_runs(organization_id,idempotency_key)
        WHERE idempotency_key IS NOT NULL;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/*
    APPLICATION / STRATEGY ENGINE REQUIREMENTS

    1. Validate organization_id and website_id against dbo.websites on every
       read/write and ensure strategy, items and runs belong to the same tenant
       and website. The script's direct FK to websites is intentionally limited
       to website_id; organization consistency must be enforced by services.
    2. Reuse DG-OFF-002 discovery, DG-OFF-003 verified backlinks/checks and
       DG-OFF-004 competitor/link-gap evidence. Store source record references
       and observed timestamps; do not copy entire source datasets.
    3. Reuse existing AI gateway, model configuration, prompt management,
       metering, background workers, queue and scheduler. Do not store API keys
       or duplicate AI configuration here.
    4. Create a strategy run before asynchronous AI work. Update its status,
       timestamps, counts and errors as the worker progresses.
    5. Store evidence references and explain the rationale for every generated
       strategy item. AI suggestions must not be presented as verified facts.
    6. Keep strategy items reviewable. Approval-required actions must not be
       executed until an authorized user approves them.
    7. Do not promise backlink acquisition, publisher acceptance, traffic or
       ranking outcomes. Targets are goals, not guaranteed results.
    8. Use NULL for unknown cost, effort, expected results or metrics. Do not
       fabricate values to fill the strategy.
    9. Preserve prior runs and generated strategy snapshots for audit/history.
   10. Use idempotency and existing worker retry/recovery patterns.
   11. Avoid cascade deletion of runs/items needed for audit; use archive/status
       transitions according to application retention rules.
   12. Validate that latest_run_id belongs to the same strategy, website and
       organization in the application layer.
*/
