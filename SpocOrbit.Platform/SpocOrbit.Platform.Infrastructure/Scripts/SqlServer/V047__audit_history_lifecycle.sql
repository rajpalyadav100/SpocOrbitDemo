/* ============================================================
   DG-ON-013 Flow 1 - Audit history, comparison and issue lifecycle (SQL Server)

   Forward-only, additive and idempotent. V044 (seo_audit_snapshots) is NOT edited; this script only
   - adds rule_set_version to it,
   - makes snapshots and their issue copy immutable (append-only triggers, same pattern as fix_audit_events),
   - adds the per-snapshot issue copy, the issue lifecycle state/event tables and the snapshot-pair comparison table.
   Existing crawl_comparisons / crawl_comparison_items are reused as-is for the sequential per-audit comparison.
   ============================================================ */

SET NOCOUNT ON;
GO

/* 1. Rule-set version of the audit (copied from crawl_jobs.rule_set_version at snapshot time). */

IF OBJECT_ID(N'dbo.seo_audit_snapshots', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.seo_audit_snapshots', N'rule_set_version') IS NULL
BEGIN
    ALTER TABLE dbo.seo_audit_snapshots ADD rule_set_version NVARCHAR(40) NULL;
END;
GO

/* 2. The issues of each snapshot (seo_findings is overwritten per fingerprint, so history must be copied). */

IF OBJECT_ID(N'dbo.seo_audit_snapshot_issues', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_snapshot_issues
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_audit_snapshot_issues PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        snapshot_id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT FK_seo_audit_snapshot_issues_snapshot REFERENCES dbo.seo_audit_snapshots(id),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        finding_id UNIQUEIDENTIFIER NOT NULL,
        fingerprint NVARCHAR(128) NOT NULL,
        rule_code NVARCHAR(200) NOT NULL,
        rule_version NVARCHAR(40) NULL,
        category NVARCHAR(100) NULL,
        severity INT NOT NULL,
        page_url NVARCHAR(2048) NULL,
        description NVARCHAR(1000) NULL,
        created_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_snapshot_issues_created DEFAULT SYSDATETIMEOFFSET()
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_audit_snapshot_issues', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_audit_snapshot_issues_snapshot_fp' AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshot_issues'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_audit_snapshot_issues_snapshot_fp ON dbo.seo_audit_snapshot_issues(snapshot_id, fingerprint);
GO

IF OBJECT_ID(N'dbo.seo_audit_snapshot_issues', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_audit_snapshot_issues_website_fp' AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshot_issues'))
    CREATE NONCLUSTERED INDEX IX_seo_audit_snapshot_issues_website_fp ON dbo.seo_audit_snapshot_issues(organization_id, website_id, fingerprint);
GO

/* 3. Current lifecycle state per (website, fingerprint): automatic classification + the user's review status. */

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_issue_lifecycle_state
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_issue_lifecycle_state PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_issue_lifecycle_state_website REFERENCES dbo.websites(id),
        fingerprint NVARCHAR(128) NOT NULL,
        finding_id UNIQUEIDENTIFIER NOT NULL,
        rule_code NVARCHAR(200) NOT NULL,
        page_url NVARCHAR(2048) NULL,
        classification NVARCHAR(20) NOT NULL,
        review_status NVARCHAR(20) NOT NULL CONSTRAINT DF_seo_issue_lifecycle_state_review DEFAULT N'None',
        first_detected_at DATETIMEOFFSET NOT NULL,
        last_detected_at DATETIMEOFFSET NOT NULL,
        resolved_at DATETIMEOFFSET NULL,
        reappeared_at DATETIMEOFFSET NULL,
        last_crawl_job_id UNIQUEIDENTIFIER NULL,
        updated_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_issue_lifecycle_state_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_issue_lifecycle_state_class CHECK (classification IN (N'New', N'Persistent', N'Resolved', N'Regressed')),
        CONSTRAINT CK_seo_issue_lifecycle_state_review CHECK (review_status IN (N'None', N'InReview', N'Accepted', N'Ignored'))
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_issue_lifecycle_state_fp' AND object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_state'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_issue_lifecycle_state_fp ON dbo.seo_issue_lifecycle_state(website_id, fingerprint);
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_issue_lifecycle_state_finding' AND object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_state'))
    CREATE NONCLUSTERED INDEX IX_seo_issue_lifecycle_state_finding ON dbo.seo_issue_lifecycle_state(organization_id, finding_id);
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_issue_lifecycle_state_list' AND object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_state'))
    CREATE NONCLUSTERED INDEX IX_seo_issue_lifecycle_state_list ON dbo.seo_issue_lifecycle_state(organization_id, website_id, classification, last_detected_at DESC);
GO

/* 4. Append-only history of lifecycle and review-status transitions. */

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_events', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_issue_lifecycle_events
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_issue_lifecycle_events PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_issue_lifecycle_events_website REFERENCES dbo.websites(id),
        fingerprint NVARCHAR(128) NOT NULL,
        finding_id UNIQUEIDENTIFIER NOT NULL,
        rule_code NVARCHAR(200) NOT NULL,
        page_url NVARCHAR(2048) NULL,
        previous_classification NVARCHAR(20) NULL,
        new_classification NVARCHAR(20) NOT NULL,
        previous_review_status NVARCHAR(20) NULL,
        new_review_status NVARCHAR(20) NOT NULL,
        first_detected_at DATETIMEOFFSET NOT NULL,
        last_detected_at DATETIMEOFFSET NOT NULL,
        resolved_at DATETIMEOFFSET NULL,
        reappeared_at DATETIMEOFFSET NULL,
        crawl_job_id UNIQUEIDENTIFIER NULL,
        changed_by UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_issue_lifecycle_events_created DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_issue_lifecycle_events_class CHECK (new_classification IN (N'New', N'Persistent', N'Resolved', N'Regressed')),
        CONSTRAINT CK_seo_issue_lifecycle_events_review CHECK (new_review_status IN (N'None', N'InReview', N'Accepted', N'Ignored'))
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_events', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_issue_lifecycle_events_issue' AND object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_events'))
    CREATE NONCLUSTERED INDEX IX_seo_issue_lifecycle_events_issue ON dbo.seo_issue_lifecycle_events(organization_id, website_id, fingerprint, created_at DESC);
GO

/* A re-run of the same audit never records the same transition twice. */
IF OBJECT_ID(N'dbo.seo_issue_lifecycle_events', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_issue_lifecycle_events_job' AND object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_events'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_issue_lifecycle_events_job
        ON dbo.seo_issue_lifecycle_events(website_id, fingerprint, crawl_job_id, new_classification)
        WHERE crawl_job_id IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_events', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_issue_lifecycle_events_job' AND object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_events'))
    CREATE NONCLUSTERED INDEX IX_seo_issue_lifecycle_events_job ON dbo.seo_issue_lifecycle_events(organization_id, crawl_job_id, new_classification);
GO

/* 5. Stored snapshot-pair comparisons (one row per organization + from + to). */

IF OBJECT_ID(N'dbo.seo_audit_snapshot_comparisons', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_snapshot_comparisons
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_audit_snapshot_comparisons PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_audit_snapshot_comparisons_website REFERENCES dbo.websites(id),
        from_snapshot_id UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_audit_snapshot_comparisons_from REFERENCES dbo.seo_audit_snapshots(id),
        to_snapshot_id UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_audit_snapshot_comparisons_to REFERENCES dbo.seo_audit_snapshots(id),
        rule_set_versions_differ BIT NOT NULL CONSTRAINT DF_seo_audit_snapshot_comparisons_differ DEFAULT 0,
        new_count INT NOT NULL,
        resolved_count INT NOT NULL,
        persistent_count INT NOT NULL,
        regressed_count INT NOT NULL,
        score_delta DECIMAL(6,2) NULL,
        result_json NVARCHAR(MAX) NOT NULL,
        created_by UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET NOT NULL CONSTRAINT DF_seo_audit_snapshot_comparisons_created DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_audit_snapshot_comparisons_json CHECK (ISJSON(result_json) = 1)
    );
END;
GO

IF OBJECT_ID(N'dbo.seo_audit_snapshot_comparisons', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_audit_snapshot_comparisons_pair' AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshot_comparisons'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_audit_snapshot_comparisons_pair ON dbo.seo_audit_snapshot_comparisons(organization_id, from_snapshot_id, to_snapshot_id);
GO

IF OBJECT_ID(N'dbo.seo_audit_snapshot_comparisons', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_audit_snapshot_comparisons_website' AND object_id = OBJECT_ID(N'dbo.seo_audit_snapshot_comparisons'))
    CREATE NONCLUSTERED INDEX IX_seo_audit_snapshot_comparisons_website ON dbo.seo_audit_snapshot_comparisons(organization_id, website_id, created_at DESC);
GO

/* 6. Immutability: a completed snapshot, its issue copy and the lifecycle history can never be updated or deleted. */

IF OBJECT_ID(N'dbo.trg_seo_audit_snapshots_immutable', N'TR') IS NULL
EXEC(N'CREATE TRIGGER dbo.trg_seo_audit_snapshots_immutable ON dbo.seo_audit_snapshots
       INSTEAD OF UPDATE, DELETE
       AS
       BEGIN
           SET NOCOUNT ON;
           THROW 51001, N''seo_audit_snapshots is immutable.'', 1;
       END');
GO

IF OBJECT_ID(N'dbo.trg_seo_audit_snapshot_issues_immutable', N'TR') IS NULL
EXEC(N'CREATE TRIGGER dbo.trg_seo_audit_snapshot_issues_immutable ON dbo.seo_audit_snapshot_issues
       INSTEAD OF UPDATE, DELETE
       AS
       BEGIN
           SET NOCOUNT ON;
           THROW 51002, N''seo_audit_snapshot_issues is immutable.'', 1;
       END');
GO

IF OBJECT_ID(N'dbo.trg_seo_issue_lifecycle_events_append_only', N'TR') IS NULL
EXEC(N'CREATE TRIGGER dbo.trg_seo_issue_lifecycle_events_append_only ON dbo.seo_issue_lifecycle_events
       INSTEAD OF UPDATE, DELETE
       AS
       BEGIN
           SET NOCOUNT ON;
           THROW 51003, N''seo_issue_lifecycle_events is append-only.'', 1;
       END');
GO
