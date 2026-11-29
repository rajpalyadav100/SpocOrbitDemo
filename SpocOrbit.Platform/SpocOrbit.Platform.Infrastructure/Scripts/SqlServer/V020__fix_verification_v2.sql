-- BE-FIX-002: asynchronous Fix Verification. Additive and idempotent (SQL Server).
--   verification_runs     one row per verification request; also the work queue (Queued/Running, leased by locked_until)
--   problem_resolutions   one row per passed verification that resolved a problem (Active -> Reopened)
--   seo_findings / a11y_findings.resolution_id + CHECK: a finding can be workflow-Resolved (status = 1) only when it points at
--                         a resolution of the SAME problem (composite FK on website_id + fingerprint) whose backing run PASSED
--                         (composite FK from the resolution to the run on outcome = 'Passed').
--   fix_audit_events      action CHECK extended with the verification actions.
-- Design notes (SQL Server):
--   * No triggers on the findings tables: the repositories use UPDATE ... OUTPUT, which SQL Server rejects on tables with triggers.
--     The guarantee is declarative (CHECK + composite foreign keys) instead.
--   * Residual gap: a direct-SQL writer could point resolution_id at a Reopened resolution (a CHECK cannot read another table's
--     state). The application clears resolution_id whenever it reopens a problem.
--   * Findings that v1 verification left Resolved have no resolution, so they are reset to Open when the CHECK is first added.

-- ---------- verification_runs ----------
IF OBJECT_ID(N'dbo.verification_runs', N'U') IS NULL
CREATE TABLE dbo.verification_runs (
    id                   UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id           UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    source               NVARCHAR(20)      NOT NULL,              -- "Seo" | "Accessibility"
    finding_id           UNIQUEIDENTIFIER  NOT NULL,              -- seo_findings.id or a11y_findings.id (two tables, so no FK)
    fingerprint          NVARCHAR(128)     NOT NULL,
    rule_code            NVARCHAR(100)     NOT NULL,
    strategy             NVARCHAR(40)      NOT NULL,
    rule_version         NVARCHAR(40)      NOT NULL,              -- version of the check that produced the result
    url                  NVARCHAR(2048)    NOT NULL,
    status               NVARCHAR(20)      NOT NULL CONSTRAINT df_verification_runs_status DEFAULT N'Queued',
    phase                NVARCHAR(20)      NOT NULL CONSTRAINT df_verification_runs_phase DEFAULT N'Queued',
    outcome              NVARCHAR(20)      NULL,
    reason               NVARCHAR(40)      NULL,
    message              NVARCHAR(500)     NULL,
    requested_by_user_id UNIQUEIDENTIFIER  NOT NULL,              -- no FK: a user row must never block or cascade into history
    idempotency_key      NVARCHAR(64)      NOT NULL,
    attempt              INT               NOT NULL CONSTRAINT df_verification_runs_attempt DEFAULT 0,
    max_attempts         INT               NOT NULL CONSTRAINT df_verification_runs_max_attempts DEFAULT 3,
    locked_until         DATETIMEOFFSET(7) NULL,
    before_snapshot      NVARCHAR(MAX)     NULL,
    after_snapshot       NVARCHAR(MAX)     NULL,
    cache_hint           NVARCHAR(100)     NULL,
    created_at           DATETIMEOFFSET(7) NOT NULL CONSTRAINT df_verification_runs_created DEFAULT SYSDATETIMEOFFSET(),
    started_at           DATETIMEOFFSET(7) NULL,
    completed_at         DATETIMEOFFSET(7) NULL,
    expires_at           DATETIMEOFFSET(7) NOT NULL,
    CONSTRAINT ck_verification_runs_source   CHECK (source IN (N'Seo', N'Accessibility')),
    CONSTRAINT ck_verification_runs_status   CHECK (status IN (N'Queued', N'Running', N'Completed', N'Expired')),
    CONSTRAINT ck_verification_runs_phase    CHECK (phase IN (N'Queued', N'FetchingPage', N'RunningRule', N'Comparing', N'Completed')),
    CONSTRAINT ck_verification_runs_outcome  CHECK (outcome IS NULL OR outcome IN (N'Passed', N'Failed', N'Inconclusive')),
    CONSTRAINT ck_verification_runs_strategy CHECK (strategy IN (N'PageRule', N'PageRuleWithCrawlContext', N'AxeRule', N'LinkTarget',
                                                                N'RedirectChain', N'WebsiteRule')),
    -- a final run always has an outcome; a queued or running run never does
    CONSTRAINT ck_verification_runs_final    CHECK ((status IN (N'Queued', N'Running') AND outcome IS NULL)
                                                 OR (status IN (N'Completed', N'Expired') AND outcome IS NOT NULL)),
    CONSTRAINT ck_verification_runs_attempts CHECK (attempt >= 0 AND max_attempts BETWEEN 1 AND 10),
    CONSTRAINT ck_verification_runs_before   CHECK (before_snapshot IS NULL OR ISJSON(before_snapshot) = 1),
    CONSTRAINT ck_verification_runs_after    CHECK (after_snapshot IS NULL OR ISJSON(after_snapshot) = 1)
);

-- Target of problem_resolutions' composite foreign key (only a PASSED run of the same problem can back a resolution).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_verification_runs_resolution_key' AND object_id = OBJECT_ID(N'dbo.verification_runs'))
CREATE UNIQUE INDEX ux_verification_runs_resolution_key ON dbo.verification_runs (id, website_id, fingerprint, outcome);
-- One active run per problem.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_verification_runs_active' AND object_id = OBJECT_ID(N'dbo.verification_runs'))
CREATE UNIQUE INDEX ux_verification_runs_active ON dbo.verification_runs (website_id, fingerprint) WHERE status IN (N'Queued', N'Running');
-- Idempotency: the same key from the same user replays the original run.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_verification_runs_idempotency' AND object_id = OBJECT_ID(N'dbo.verification_runs'))
CREATE UNIQUE INDEX ux_verification_runs_idempotency ON dbo.verification_runs (organization_id, requested_by_user_id, idempotency_key);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_verification_runs_queue' AND object_id = OBJECT_ID(N'dbo.verification_runs'))
CREATE INDEX ix_verification_runs_queue ON dbo.verification_runs (status, created_at) WHERE status IN (N'Queued', N'Running');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_verification_runs_problem' AND object_id = OBJECT_ID(N'dbo.verification_runs'))
CREATE INDEX ix_verification_runs_problem ON dbo.verification_runs (organization_id, website_id, fingerprint, created_at DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_verification_runs_quota' AND object_id = OBJECT_ID(N'dbo.verification_runs'))
CREATE INDEX ix_verification_runs_quota ON dbo.verification_runs (organization_id, website_id, created_at);

-- Final runs (Completed / Expired) are immutable. AFTER UPDATE only: deletes still cascade from websites. Code that updates
-- this table must not use a bare OUTPUT clause (SQL Server rejects it on tables with triggers).
IF OBJECT_ID(N'dbo.trg_verification_runs_immutable', N'TR') IS NULL
EXEC(N'CREATE TRIGGER dbo.trg_verification_runs_immutable ON dbo.verification_runs
       AFTER UPDATE
       AS
       BEGIN
           SET NOCOUNT ON;
           IF EXISTS (SELECT 1 FROM deleted WHERE status IN (N''Completed'', N''Expired''))
           BEGIN
               IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
               THROW 51001, N''A completed verification run is immutable.'', 1;
           END
       END');

-- ---------- problem_resolutions ----------
IF OBJECT_ID(N'dbo.problem_resolutions', N'U') IS NULL
CREATE TABLE dbo.problem_resolutions (
    id                  UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id     UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id          UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    source              NVARCHAR(20)      NOT NULL,
    finding_id          UNIQUEIDENTIFIER  NOT NULL,
    fingerprint         NVARCHAR(128)     NOT NULL,
    rule_code           NVARCHAR(100)     NOT NULL,
    verification_run_id UNIQUEIDENTIFIER  NOT NULL,
    outcome             NVARCHAR(20)      NOT NULL CONSTRAINT df_problem_resolutions_outcome DEFAULT N'Passed',
    state               NVARCHAR(20)      NOT NULL CONSTRAINT df_problem_resolutions_state DEFAULT N'Active',
    resolved_at         DATETIMEOFFSET(7) NOT NULL CONSTRAINT df_problem_resolutions_resolved DEFAULT SYSDATETIMEOFFSET(),
    resolved_by_user_id UNIQUEIDENTIFIER  NULL,
    reopened_at         DATETIMEOFFSET(7) NULL,
    reopen_reason       NVARCHAR(40)      NULL,
    CONSTRAINT ck_problem_resolutions_outcome CHECK (outcome = N'Passed'),
    CONSTRAINT ck_problem_resolutions_state   CHECK (state IN (N'Active', N'Reopened')),
    -- the run must be a PASSED run of this very problem
    CONSTRAINT fk_problem_resolutions_run FOREIGN KEY (verification_run_id, website_id, fingerprint, outcome)
        REFERENCES dbo.verification_runs (id, website_id, fingerprint, outcome)
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_problem_resolutions_key' AND object_id = OBJECT_ID(N'dbo.problem_resolutions'))
CREATE UNIQUE INDEX ux_problem_resolutions_key ON dbo.problem_resolutions (id, website_id, fingerprint);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_problem_resolutions_active' AND object_id = OBJECT_ID(N'dbo.problem_resolutions'))
CREATE UNIQUE INDEX ux_problem_resolutions_active ON dbo.problem_resolutions (website_id, fingerprint) WHERE state = N'Active';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_problem_resolutions_run' AND object_id = OBJECT_ID(N'dbo.problem_resolutions'))
CREATE UNIQUE INDEX ux_problem_resolutions_run ON dbo.problem_resolutions (verification_run_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_problem_resolutions_org' AND object_id = OBJECT_ID(N'dbo.problem_resolutions'))
CREATE INDEX ix_problem_resolutions_org ON dbo.problem_resolutions (organization_id, website_id, fingerprint);

-- ---------- findings: Resolved needs a resolution of the same problem ----------
IF COL_LENGTH(N'dbo.seo_findings', N'resolution_id') IS NULL
ALTER TABLE dbo.seo_findings ADD resolution_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.a11y_findings', N'resolution_id') IS NULL
ALTER TABLE dbo.a11y_findings ADD resolution_id UNIQUEIDENTIFIER NULL;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'fk_seo_findings_resolution')
EXEC(N'ALTER TABLE dbo.seo_findings ADD CONSTRAINT fk_seo_findings_resolution FOREIGN KEY (resolution_id, website_id, fingerprint)
       REFERENCES dbo.problem_resolutions (id, website_id, fingerprint)');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'fk_a11y_findings_resolution')
EXEC(N'ALTER TABLE dbo.a11y_findings ADD CONSTRAINT fk_a11y_findings_resolution FOREIGN KEY (resolution_id, website_id, fingerprint)
       REFERENCES dbo.problem_resolutions (id, website_id, fingerprint)');

-- Findings that the synchronous v1 flow left Resolved have no resolution: back to Open (run once, before the CHECK exists).
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_seo_findings_resolved_needs_resolution')
BEGIN
    EXEC(N'UPDATE dbo.seo_findings SET status = 0, updated_at = SYSDATETIMEOFFSET() WHERE status = 1 AND resolution_id IS NULL');
    EXEC(N'ALTER TABLE dbo.seo_findings ADD CONSTRAINT ck_seo_findings_resolved_needs_resolution CHECK (status <> 1 OR resolution_id IS NOT NULL)');
END
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_a11y_findings_resolved_needs_resolution')
BEGIN
    EXEC(N'UPDATE dbo.a11y_findings SET status = 0, updated_at = SYSDATETIMEOFFSET() WHERE status = 1 AND resolution_id IS NULL');
    EXEC(N'ALTER TABLE dbo.a11y_findings ADD CONSTRAINT ck_a11y_findings_resolved_needs_resolution CHECK (status <> 1 OR resolution_id IS NOT NULL)');
END

-- ---------- fix_audit_events: new actions (drop and re-create the CHECK; the table stays append-only) ----------
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_fix_audit_events_action' AND definition NOT LIKE N'%ResolutionAttemptRejected%')
BEGIN
    ALTER TABLE dbo.fix_audit_events DROP CONSTRAINT ck_fix_audit_events_action;
    ALTER TABLE dbo.fix_audit_events ADD CONSTRAINT ck_fix_audit_events_action CHECK (action IN
        (N'Generated', N'CodeCopied', N'GuidanceLinkOpened', N'MarkedForReview', N'ReviewUpdated', N'ReviewCleared', N'GenerationRejected',
         N'VerificationRequested', N'VerificationPassed', N'VerificationFailed', N'VerificationInconclusive',
         N'ProblemResolved', N'ProblemReopened', N'ResolutionAttemptRejected'));
END
