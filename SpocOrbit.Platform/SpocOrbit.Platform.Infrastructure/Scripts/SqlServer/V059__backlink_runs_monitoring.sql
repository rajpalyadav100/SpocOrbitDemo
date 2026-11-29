/*
 V059 - DG-OFF-003 (BE-OFF-003): backlink extraction runs, check queue lease columns, monitoring settings and daily snapshots.

 Reuse: dbo.websites, dbo.off_page_discovery_runs and the V058 tables dbo.off_page_backlinks, dbo.off_page_backlink_checks, dbo.off_page_backlink_history.
 V058 has no run/extraction concept (the API needs an extraction id, progress and counters, and the dashboard's "Recent Backlink Checks" are batches, not single
 attempts), no claim/lease/attempt columns on checks (a worker cannot claim a queued check atomically or recover an interrupted one), no monitoring storage and no
 data for the trend chart. This script only ADDS tables, nullable/defaulted columns and indexes; V058 is not edited.
 Adds:
   dbo.off_page_backlink_runs        extraction runs and monitoring batches (status, counters, lease, idempotency key, source provenance as JSON).
   dbo.off_page_backlink_checks      run_id, claimed_at, heartbeat_at, attempt, requested_by, correlation_id (+ one open check per backlink, claim index).
   dbo.off_page_backlink_monitoring  one row per website: enabled, frequency_days, next_check_at, last_run_at.
   dbo.off_page_backlink_snapshots   one row per website and UTC day: total/active/lost/broken counts for the trend chart.
 Single batch, no GO, no explicit transaction (the migrator wraps the script); safe to re-run. Index DDL goes through dynamic SQL so it compiles after the
 tables/columns above exist.
 Rollback (manual, not run by the forward-only migrator): drop the new indexes and tables, then the added check columns.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.off_page_backlink_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_backlink_runs
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlink_runs_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        run_kind NVARCHAR(20) NOT NULL,
        source_type NVARCHAR(30) NOT NULL,
        discovery_run_id UNIQUEIDENTIFIER NULL,
        verify_mode NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_backlink_runs_verify_mode DEFAULT (N'during'),
        status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_backlink_runs_status DEFAULT (N'queued'),
        source_json NVARCHAR(MAX) NULL,
        settings_json NVARCHAR(MAX) NULL,
        idempotency_key NVARCHAR(100) NULL,
        requested_by UNIQUEIDENTIFIER NULL,
        correlation_id NVARCHAR(100) NULL,
        attempt INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_attempt DEFAULT (0),
        claimed_at DATETIMEOFFSET(7) NULL,
        heartbeat_at DATETIMEOFFSET(7) NULL,
        started_at DATETIMEOFFSET(7) NULL,
        completed_at DATETIMEOFFSET(7) NULL,
        pages_total INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_pages_total DEFAULT (0),
        pages_processed INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_pages_processed DEFAULT (0),
        pages_failed INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_pages_failed DEFAULT (0),
        backlinks_found INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_found DEFAULT (0),
        checks_passed INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_passed DEFAULT (0),
        checks_failed INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_failed DEFAULT (0),
        total_backlinks INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_total DEFAULT (0),
        active_backlinks INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_active DEFAULT (0),
        lost_backlinks INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_lost DEFAULT (0),
        broken_backlinks INT NOT NULL CONSTRAINT DF_off_page_backlink_runs_broken DEFAULT (0),
        error_message NVARCHAR(2000) NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_runs_created_at DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_runs_updated_at DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_backlink_runs PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_backlink_runs_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT FK_off_page_backlink_runs_discovery FOREIGN KEY (discovery_run_id) REFERENCES dbo.off_page_discovery_runs (id),
        CONSTRAINT CK_off_page_backlink_runs_kind CHECK (run_kind IN (N'extraction', N'monitoring')),
        CONSTRAINT CK_off_page_backlink_runs_source_type CHECK (source_type IN (N'discovery_run', N'discovered_pages', N'manual_urls', N'monitoring')),
        CONSTRAINT CK_off_page_backlink_runs_verify_mode CHECK (verify_mode IN (N'during', N'later')),
        CONSTRAINT CK_off_page_backlink_runs_status CHECK (status IN (N'queued', N'running', N'completed', N'partially_completed', N'failed', N'cancelled')),
        CONSTRAINT CK_off_page_backlink_runs_source_json CHECK (source_json IS NULL OR ISJSON(source_json) = 1),
        CONSTRAINT CK_off_page_backlink_runs_settings_json CHECK (settings_json IS NULL OR ISJSON(settings_json) = 1)
    );
END;

IF COL_LENGTH(N'dbo.off_page_backlink_checks', N'run_id') IS NULL
    ALTER TABLE dbo.off_page_backlink_checks ADD run_id UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.off_page_backlink_checks', N'claimed_at') IS NULL
    ALTER TABLE dbo.off_page_backlink_checks ADD claimed_at DATETIMEOFFSET(7) NULL;

IF COL_LENGTH(N'dbo.off_page_backlink_checks', N'heartbeat_at') IS NULL
    ALTER TABLE dbo.off_page_backlink_checks ADD heartbeat_at DATETIMEOFFSET(7) NULL;

IF COL_LENGTH(N'dbo.off_page_backlink_checks', N'attempt') IS NULL
    ALTER TABLE dbo.off_page_backlink_checks ADD attempt INT NOT NULL CONSTRAINT DF_off_page_backlink_checks_attempt DEFAULT (0);

IF COL_LENGTH(N'dbo.off_page_backlink_checks', N'requested_by') IS NULL
    ALTER TABLE dbo.off_page_backlink_checks ADD requested_by UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.off_page_backlink_checks', N'correlation_id') IS NULL
    ALTER TABLE dbo.off_page_backlink_checks ADD correlation_id NVARCHAR(100) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_backlink_checks_runs')
    EXEC (N'ALTER TABLE dbo.off_page_backlink_checks ADD CONSTRAINT FK_off_page_backlink_checks_runs
            FOREIGN KEY (run_id) REFERENCES dbo.off_page_backlink_runs (id)');

IF OBJECT_ID(N'dbo.off_page_backlink_monitoring', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_backlink_monitoring
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlink_monitoring_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        enabled BIT NOT NULL CONSTRAINT DF_off_page_backlink_monitoring_enabled DEFAULT (0),
        frequency_days INT NOT NULL CONSTRAINT DF_off_page_backlink_monitoring_frequency DEFAULT (7),
        next_check_at DATETIMEOFFSET(7) NULL,
        last_run_at DATETIMEOFFSET(7) NULL,
        updated_by UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_monitoring_created_at DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_monitoring_updated_at DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_backlink_monitoring PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_backlink_monitoring_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT UQ_off_page_backlink_monitoring_website UNIQUE (website_id),
        CONSTRAINT CK_off_page_backlink_monitoring_frequency CHECK (frequency_days BETWEEN 1 AND 365)
    );
END;

IF OBJECT_ID(N'dbo.off_page_backlink_snapshots', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_backlink_snapshots
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlink_snapshots_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        snapshot_date DATE NOT NULL,
        total_backlinks INT NOT NULL,
        active_backlinks INT NOT NULL,
        lost_backlinks INT NOT NULL,
        broken_backlinks INT NOT NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_snapshots_created_at DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_snapshots_updated_at DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_backlink_snapshots PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_backlink_snapshots_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT UQ_off_page_backlink_snapshots_website_date UNIQUE (website_id, snapshot_date)
    );
END;

-- One active extraction per website; unique idempotency key per website.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_backlink_runs_active_extraction' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_backlink_runs_active_extraction
            ON dbo.off_page_backlink_runs (website_id)
            WHERE run_kind = N''extraction'' AND status IN (N''queued'', N''running'')');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_backlink_runs_idempotency' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_backlink_runs_idempotency
            ON dbo.off_page_backlink_runs (website_id, idempotency_key)
            WHERE idempotency_key IS NOT NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_backlink_runs_status_heartbeat' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_runs'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_backlink_runs_status_heartbeat
            ON dbo.off_page_backlink_runs (status, heartbeat_at)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_backlink_runs_org_website_created' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_runs'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_backlink_runs_org_website_created
            ON dbo.off_page_backlink_runs (organization_id, website_id, created_at DESC)');

-- At most one open (queued/running) check per backlink: duplicate scheduled or manual checks are rejected by the index.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_backlink_checks_open' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_checks'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_backlink_checks_open
            ON dbo.off_page_backlink_checks (backlink_id)
            WHERE status IN (N''queued'', N''running'')');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_backlink_checks_claim' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_checks'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_backlink_checks_claim
            ON dbo.off_page_backlink_checks (status, next_check_at, heartbeat_at)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_backlink_checks_run' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_checks'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_backlink_checks_run
            ON dbo.off_page_backlink_checks (run_id) WHERE run_id IS NOT NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_backlink_monitoring_due' AND object_id = OBJECT_ID(N'dbo.off_page_backlink_monitoring'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_backlink_monitoring_due
            ON dbo.off_page_backlink_monitoring (next_check_at) WHERE enabled = 1');
