/*
    BE-OFF-006 — forward-only, additive, idempotent extension of the V064 strategy schema (V064 is not edited).
    Adds: run queue/lease columns (claim, heartbeat, attempt, scope, correlation), item decision/revision/priority/focus-area columns,
    strategy plan period type, an "at most one queued/running run per strategy" index, and a composite FK that makes
    latest_run_id reference a run of the SAME strategy. No GO, no explicit transaction (the migrator wraps the script).
    Statements that reference a column added in this script run through EXEC so they compile after the column exists.
*/

/* ---- runs: worker lease, attempts, generation scope ---- */
IF COL_LENGTH(N'dbo.off_page_strategy_runs', N'claimed_at') IS NULL
    ALTER TABLE dbo.off_page_strategy_runs ADD claimed_at DATETIMEOFFSET(7) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_runs', N'heartbeat_at') IS NULL
    ALTER TABLE dbo.off_page_strategy_runs ADD heartbeat_at DATETIMEOFFSET(7) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_runs', N'attempt') IS NULL
    ALTER TABLE dbo.off_page_strategy_runs ADD attempt INT NOT NULL CONSTRAINT DF_off_page_strategy_runs_attempt DEFAULT(0);
IF COL_LENGTH(N'dbo.off_page_strategy_runs', N'scope_json') IS NULL
    ALTER TABLE dbo.off_page_strategy_runs ADD scope_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_runs', N'correlation_id') IS NULL
    ALTER TABLE dbo.off_page_strategy_runs ADD correlation_id NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_runs', N'updated_at') IS NULL
    ALTER TABLE dbo.off_page_strategy_runs ADD updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_strategy_runs_updated DEFAULT(SYSDATETIMEOFFSET());

/* ---- strategies: monthly / quarterly plan type ---- */
IF COL_LENGTH(N'dbo.off_page_strategies', N'plan_period_type') IS NULL
    ALTER TABLE dbo.off_page_strategies ADD plan_period_type NVARCHAR(20) NULL;

/* ---- items: focus area, decision, revision, deterministic priority, originating run ---- */
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'focus_area') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD focus_area NVARCHAR(40) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'decision') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD decision NVARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'decision_reason') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD decision_reason NVARCHAR(1000) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'decided_at') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD decided_at DATETIMEOFFSET(7) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'decided_by') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD decided_by UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'revision') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD revision INT NOT NULL CONSTRAINT DF_off_page_strategy_items_revision DEFAULT(0);
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'revised_at') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD revised_at DATETIMEOFFSET(7) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'revised_by') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD revised_by UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'priority_score') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD priority_score DECIMAL(9,2) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'priority_rule_version') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD priority_rule_version NVARCHAR(30) NULL;
IF COL_LENGTH(N'dbo.off_page_strategy_items', N'source_run_id') IS NULL
    ALTER TABLE dbo.off_page_strategy_items ADD source_run_id UNIQUEIDENTIFIER NULL;

/* ---- constraints (EXEC: they reference columns added above) ---- */
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_strategies_plan_period_type' AND parent_object_id = OBJECT_ID(N'dbo.off_page_strategies'))
    EXEC(N'ALTER TABLE dbo.off_page_strategies ADD CONSTRAINT CK_off_page_strategies_plan_period_type CHECK (plan_period_type IS NULL OR plan_period_type IN (N''monthly'', N''quarterly''))');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_strategy_items_decision' AND parent_object_id = OBJECT_ID(N'dbo.off_page_strategy_items'))
    EXEC(N'ALTER TABLE dbo.off_page_strategy_items ADD CONSTRAINT CK_off_page_strategy_items_decision CHECK (decision IS NULL OR decision IN (N''accepted'', N''rejected''))');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_strategy_runs_scope_json' AND parent_object_id = OBJECT_ID(N'dbo.off_page_strategy_runs'))
    EXEC(N'ALTER TABLE dbo.off_page_strategy_runs ADD CONSTRAINT CK_off_page_strategy_runs_scope_json CHECK (scope_json IS NULL OR ISJSON(scope_json) = 1)');

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_strategy_items_source_run' AND parent_object_id = OBJECT_ID(N'dbo.off_page_strategy_items'))
    EXEC(N'ALTER TABLE dbo.off_page_strategy_items WITH CHECK ADD CONSTRAINT FK_off_page_strategy_items_source_run FOREIGN KEY (source_run_id) REFERENCES dbo.off_page_strategy_runs(id)');

/* ---- indexes ---- */
/* At most one queued/running run per strategy (409 for the second request). */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_strategy_runs_active_strategy' AND object_id = OBJECT_ID(N'dbo.off_page_strategy_runs'))
    EXEC(N'CREATE UNIQUE INDEX UX_off_page_strategy_runs_active_strategy ON dbo.off_page_strategy_runs(strategy_id) WHERE status IN (N''queued'', N''running'')');

/* Queue claim: oldest queued run first. */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_strategy_runs_queue' AND object_id = OBJECT_ID(N'dbo.off_page_strategy_runs'))
    EXEC(N'CREATE INDEX IX_off_page_strategy_runs_queue ON dbo.off_page_strategy_runs(status, created_at) INCLUDE (organization_id, website_id, strategy_id, heartbeat_at)');

/* Items of one generation run (idempotent insert guard and run output reads). */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_strategy_items_source_run' AND object_id = OBJECT_ID(N'dbo.off_page_strategy_items'))
    EXEC(N'CREATE INDEX IX_off_page_strategy_items_source_run ON dbo.off_page_strategy_items(strategy_id, source_run_id)');

/* Target for the composite latest-run foreign key below. */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_strategy_runs_strategy_id' AND object_id = OBJECT_ID(N'dbo.off_page_strategy_runs'))
    EXEC(N'CREATE UNIQUE INDEX UX_off_page_strategy_runs_strategy_id ON dbo.off_page_strategy_runs(strategy_id, id)');

/* latest_run_id must belong to the same strategy (MATCH SIMPLE: not enforced while latest_run_id is NULL). */
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_strategies_latest_run_same_strategy' AND parent_object_id = OBJECT_ID(N'dbo.off_page_strategies'))
    EXEC(N'ALTER TABLE dbo.off_page_strategies WITH CHECK ADD CONSTRAINT FK_off_page_strategies_latest_run_same_strategy FOREIGN KEY (id, latest_run_id) REFERENCES dbo.off_page_strategy_runs(strategy_id, id)');
