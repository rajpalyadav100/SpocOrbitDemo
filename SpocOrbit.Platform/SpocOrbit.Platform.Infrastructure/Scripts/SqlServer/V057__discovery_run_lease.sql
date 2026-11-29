/*
 V057 - DG-OFF-002 (BE-OFF-002): run lease, idempotency and progress columns for dbo.off_page_discovery_runs.

 Reuse: dbo.off_page_discovery_runs and its sibling tables (V056). V056 has no heartbeat, claim, cancel, retry or idempotency columns, so a worker
 cannot claim a run atomically, recover an interrupted run or de-duplicate submissions. This script only ADDS nullable / defaulted columns and indexes.
 Adds (all on dbo.off_page_discovery_runs):
   idempotency_key  caller key; unique per website when present.
   heartbeat_at     last progress write of the executing worker; a running run whose heartbeat is stale is re-queued.
   claimed_at       when the current worker claimed the run.
   cancel_requested user asked to cancel a running run; the executor polls it.
   attempt          number of times the run was claimed (retry of an interrupted run is automatic).
   parent_run_id    the run this one retries (null for a fresh run).
   requested_by     user who submitted the run.
   correlation_id   request correlation id, for tracing errors.
   pages_failed / pages_skipped  counters next to the existing pages_discovered / domains_discovered.
 Indexes: one active (queued/running) run per website and source; unique (website_id, idempotency_key); claim index on (status, heartbeat_at).
 Single batch, no GO, no explicit transaction (the migrator wraps the script); safe to re-run.
 Rollback (manual, not run by the forward-only migrator): drop the indexes, then the columns listed above.
*/

SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'idempotency_key') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD idempotency_key NVARCHAR(100) NULL;

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'heartbeat_at') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD heartbeat_at DATETIMEOFFSET(7) NULL;

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'claimed_at') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD claimed_at DATETIMEOFFSET(7) NULL;

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'cancel_requested') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD cancel_requested BIT NOT NULL
        CONSTRAINT DF_off_page_discovery_runs_cancel_requested DEFAULT (0);

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'attempt') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD attempt INT NOT NULL
        CONSTRAINT DF_off_page_discovery_runs_attempt DEFAULT (0);

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'parent_run_id') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD parent_run_id UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'requested_by') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD requested_by UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'correlation_id') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD correlation_id NVARCHAR(100) NULL;

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'pages_failed') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD pages_failed INT NOT NULL
        CONSTRAINT DF_off_page_discovery_runs_pages_failed DEFAULT (0);

IF COL_LENGTH(N'dbo.off_page_discovery_runs', N'pages_skipped') IS NULL
    ALTER TABLE dbo.off_page_discovery_runs ADD pages_skipped INT NOT NULL
        CONSTRAINT DF_off_page_discovery_runs_pages_skipped DEFAULT (0);

-- Index DDL runs through dynamic SQL so it compiles after the columns above exist (filtered indexes reference the new columns).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_discovery_runs_active_source' AND object_id = OBJECT_ID(N'dbo.off_page_discovery_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_discovery_runs_active_source
            ON dbo.off_page_discovery_runs (website_id, crawl_source_id)
            WHERE status IN (N''queued'', N''running'')');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_discovery_runs_idempotency' AND object_id = OBJECT_ID(N'dbo.off_page_discovery_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_discovery_runs_idempotency
            ON dbo.off_page_discovery_runs (website_id, idempotency_key)
            WHERE idempotency_key IS NOT NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_discovery_runs_status_heartbeat' AND object_id = OBJECT_ID(N'dbo.off_page_discovery_runs'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_discovery_runs_status_heartbeat
            ON dbo.off_page_discovery_runs (status, heartbeat_at)');
