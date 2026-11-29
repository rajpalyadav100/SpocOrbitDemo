/*
 DG-OFF-007 - AI Backlink Opportunity Discovery (additive follow-up to V065; V065 is never edited).
 Adds: dbo.off_page_opportunity_runs (the discovery run / execution record, modelled on the other off-page run tables),
 and nullable/defaulted columns on dbo.off_page_opportunities for the canonical dedupe key, the outreach handoff flag, the suggested approach and the
 target-page match. The unique dedupe index covers ACTIVE rows only (dismissed/expired/converted rows keep history and free the slot).
 V065 created no rows, so the unique index cannot conflict with existing data. Idempotent: every statement is guarded.
 An opportunity is a prospect, never an acquired backlink.
*/
SET XACT_ABORT ON;
GO
IF OBJECT_ID(N'dbo.off_page_opportunity_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_opportunity_runs
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_opportunity_runs_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        status NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_opportunity_runs_status DEFAULT (N'queued'),
        config_json NVARCHAR(MAX) NOT NULL,
        idempotency_key NVARCHAR(100) NULL,
        requested_by UNIQUEIDENTIFIER NULL,
        correlation_id NVARCHAR(100) NULL,
        attempt INT NOT NULL CONSTRAINT DF_off_page_opportunity_runs_attempt DEFAULT (0),
        total_candidates INT NOT NULL CONSTRAINT DF_off_page_opportunity_runs_total DEFAULT (0),
        new_count INT NOT NULL CONSTRAINT DF_off_page_opportunity_runs_new DEFAULT (0),
        updated_count INT NOT NULL CONSTRAINT DF_off_page_opportunity_runs_updated_cnt DEFAULT (0),
        duplicate_count INT NOT NULL CONSTRAINT DF_off_page_opportunity_runs_dup DEFAULT (0),
        skipped_count INT NOT NULL CONSTRAINT DF_off_page_opportunity_runs_skipped DEFAULT (0),
        error_count INT NOT NULL CONSTRAINT DF_off_page_opportunity_runs_errors DEFAULT (0),
        warnings_json NVARCHAR(MAX) NULL,
        error_message NVARCHAR(2000) NULL,
        claimed_at DATETIMEOFFSET(7) NULL,
        heartbeat_at DATETIMEOFFSET(7) NULL,
        started_at DATETIMEOFFSET(7) NULL,
        completed_at DATETIMEOFFSET(7) NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunity_runs_created DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunity_runs_updated DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT PK_off_page_opportunity_runs PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_opportunity_runs_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT CK_off_page_opportunity_runs_status CHECK (status IN (N'queued', N'running', N'completed', N'partial', N'failed', N'cancelled')),
        CONSTRAINT CK_off_page_opportunity_runs_config CHECK (ISJSON(config_json) = 1),
        CONSTRAINT CK_off_page_opportunity_runs_warnings CHECK (warnings_json IS NULL OR ISJSON(warnings_json) = 1)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_opportunity_runs_active' AND object_id = OBJECT_ID(N'dbo.off_page_opportunity_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_opportunity_runs_active ON dbo.off_page_opportunity_runs (website_id) WHERE status IN (N''queued'', N''running'')');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_opportunity_runs_idempotency' AND object_id = OBJECT_ID(N'dbo.off_page_opportunity_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_opportunity_runs_idempotency ON dbo.off_page_opportunity_runs (website_id, idempotency_key) WHERE idempotency_key IS NOT NULL');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_opportunity_runs_claim' AND object_id = OBJECT_ID(N'dbo.off_page_opportunity_runs'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_opportunity_runs_claim ON dbo.off_page_opportunity_runs (status, created_at) INCLUDE (organization_id, website_id)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_opportunity_runs_website' AND object_id = OBJECT_ID(N'dbo.off_page_opportunity_runs'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_opportunity_runs_website ON dbo.off_page_opportunity_runs (organization_id, website_id, created_at DESC)');
GO
IF OBJECT_ID(N'dbo.off_page_opportunities', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.off_page_opportunities', N'dedupe_key') IS NULL
        ALTER TABLE dbo.off_page_opportunities ADD dedupe_key BINARY(32) NULL;
    IF COL_LENGTH(N'dbo.off_page_opportunities', N'suggested_approach') IS NULL
        ALTER TABLE dbo.off_page_opportunities ADD suggested_approach NVARCHAR(2000) NULL;
    IF COL_LENGTH(N'dbo.off_page_opportunities', N'target_match_rationale') IS NULL
        ALTER TABLE dbo.off_page_opportunities ADD target_match_rationale NVARCHAR(1000) NULL;
    IF COL_LENGTH(N'dbo.off_page_opportunities', N'target_match_confidence') IS NULL
        ALTER TABLE dbo.off_page_opportunities ADD target_match_confidence DECIMAL(6,2) NULL;
    IF COL_LENGTH(N'dbo.off_page_opportunities', N'outreach_status') IS NULL
        ALTER TABLE dbo.off_page_opportunities ADD outreach_status NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_opportunities_outreach DEFAULT (N'none');
    IF COL_LENGTH(N'dbo.off_page_opportunities', N'outreach_marked_at') IS NULL
        ALTER TABLE dbo.off_page_opportunities ADD outreach_marked_at DATETIMEOFFSET(7) NULL;
    IF COL_LENGTH(N'dbo.off_page_opportunities', N'outreach_marked_by') IS NULL
        ALTER TABLE dbo.off_page_opportunities ADD outreach_marked_by UNIQUEIDENTIFIER NULL;
END;
GO
IF OBJECT_ID(N'dbo.off_page_opportunities', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_opportunities_outreach')
        EXEC (N'ALTER TABLE dbo.off_page_opportunities ADD CONSTRAINT CK_off_page_opportunities_outreach CHECK (outreach_status IN (N''none'', N''marked''))');
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_opportunities_dedupe_len')
        EXEC (N'ALTER TABLE dbo.off_page_opportunities ADD CONSTRAINT CK_off_page_opportunities_dedupe_len CHECK (dedupe_key IS NULL OR DATALENGTH(dedupe_key) = 32)');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_opportunities_active_dedupe' AND object_id = OBJECT_ID(N'dbo.off_page_opportunities'))
        EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_opportunities_active_dedupe ON dbo.off_page_opportunities (website_id, dedupe_key)
                WHERE dedupe_key IS NOT NULL AND status IN (N''discovered'', N''under_review'', N''qualified'', N''in_progress'')');
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_opportunities_dedupe_any' AND object_id = OBJECT_ID(N'dbo.off_page_opportunities'))
        EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_opportunities_dedupe_any ON dbo.off_page_opportunities (website_id, dedupe_key) INCLUDE (status)');
END;
GO
