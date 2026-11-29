-- BE-FIX-001 / DG-FIX-001: Fix Center v2 - template-catalogue recommendations, fingerprint-keyed review marks,
-- and an append-only audit. Additive and idempotent. Legacy fix_recommendations columns stay (and are still
-- filled) so DG-FIX-002 verification and the current frontend keep working. Statements that reference columns
-- added in this same batch go through EXEC so the batch compiles before the columns exist.

-- ---------- fix_recommendations: v2 columns ----------
IF COL_LENGTH(N'dbo.fix_recommendations', N'fingerprint') IS NULL ALTER TABLE dbo.fix_recommendations ADD fingerprint NVARCHAR(128) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'category') IS NULL ALTER TABLE dbo.fix_recommendations ADD category NVARCHAR(30) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'template_key') IS NULL
ALTER TABLE dbo.fix_recommendations ADD template_key NVARCHAR(80) NOT NULL CONSTRAINT df_fix_rec_template_key DEFAULT N'legacy';
IF COL_LENGTH(N'dbo.fix_recommendations', N'template_version') IS NULL
ALTER TABLE dbo.fix_recommendations ADD template_version INT NOT NULL CONSTRAINT df_fix_rec_template_version DEFAULT 0;
IF COL_LENGTH(N'dbo.fix_recommendations', N'evidence_hash') IS NULL
ALTER TABLE dbo.fix_recommendations ADD evidence_hash NVARCHAR(64) NOT NULL CONSTRAINT df_fix_rec_evidence_hash DEFAULT N'';
IF COL_LENGTH(N'dbo.fix_recommendations', N'fix_type') IS NULL ALTER TABLE dbo.fix_recommendations ADD fix_type NVARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'confidence_score') IS NULL ALTER TABLE dbo.fix_recommendations ADD confidence_score SMALLINT NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'confidence_band') IS NULL ALTER TABLE dbo.fix_recommendations ADD confidence_band NVARCHAR(10) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'confidence_factors') IS NULL ALTER TABLE dbo.fix_recommendations ADD confidence_factors NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'review_requirement') IS NULL ALTER TABLE dbo.fix_recommendations ADD review_requirement NVARCHAR(12) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'review_reasons') IS NULL ALTER TABLE dbo.fix_recommendations ADD review_reasons NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'impact') IS NULL ALTER TABLE dbo.fix_recommendations ADD impact NVARCHAR(1000) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'steps') IS NULL ALTER TABLE dbo.fix_recommendations ADD steps NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'code_examples') IS NULL ALTER TABLE dbo.fix_recommendations ADD code_examples NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'before_after_metadata') IS NULL ALTER TABLE dbo.fix_recommendations ADD before_after_metadata NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'references_json') IS NULL ALTER TABLE dbo.fix_recommendations ADD references_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.fix_recommendations', N'other_elements') IS NULL ALTER TABLE dbo.fix_recommendations ADD other_elements NVARCHAR(MAX) NULL;

-- Legacy rows get their fingerprint from the finding they were generated for.
EXEC(N'UPDATE fr SET fr.fingerprint = sf.fingerprint
       FROM dbo.fix_recommendations fr
       JOIN dbo.seo_findings sf ON sf.id = fr.finding_id
       WHERE fr.source = N''Seo'' AND fr.fingerprint IS NULL');
EXEC(N'UPDATE fr SET fr.fingerprint = af.fingerprint
       FROM dbo.fix_recommendations fr
       JOIN dbo.a11y_findings af ON af.id = fr.finding_id
       WHERE fr.source = N''Accessibility'' AND fr.fingerprint IS NULL');

-- Consistency checks (only for v2 rows; legacy rows leave the new columns NULL).
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_fix_rec_type')
EXEC(N'ALTER TABLE dbo.fix_recommendations ADD CONSTRAINT ck_fix_rec_type CHECK
    (fix_type IS NULL OR fix_type IN (N''CodeChange'', N''ContentChange'', N''ConfigChange'', N''GuidanceOnly''))');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_fix_rec_band')
EXEC(N'ALTER TABLE dbo.fix_recommendations ADD CONSTRAINT ck_fix_rec_band CHECK
    (confidence_score IS NULL OR (confidence_score BETWEEN 0 AND 100 AND (
        (confidence_band = N''High''   AND confidence_score >= 80) OR
        (confidence_band = N''Medium'' AND confidence_score BETWEEN 50 AND 79) OR
        (confidence_band = N''Low''    AND confidence_score < 50))))');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_fix_rec_review')
EXEC(N'ALTER TABLE dbo.fix_recommendations ADD CONSTRAINT ck_fix_rec_review CHECK
    (review_requirement IS NULL OR review_requirement IN (N''None'', N''Recommended'', N''Required''))');
-- Acceptance criterion at the database level: a Low-confidence fix always requires a person to review it.
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_fix_rec_low_needs_review')
EXEC(N'ALTER TABLE dbo.fix_recommendations ADD CONSTRAINT ck_fix_rec_low_needs_review CHECK
    (confidence_band IS NULL OR confidence_band <> N''Low'' OR review_requirement = N''Required'')');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'ck_fix_rec_json')
EXEC(N'ALTER TABLE dbo.fix_recommendations ADD CONSTRAINT ck_fix_rec_json CHECK (
    (confidence_factors IS NULL OR ISJSON(confidence_factors) = 1) AND (review_reasons IS NULL OR ISJSON(review_reasons) = 1) AND
    (steps IS NULL OR ISJSON(steps) = 1) AND (code_examples IS NULL OR (ISJSON(code_examples) = 1 AND LEN(code_examples) <= 65536)) AND
    (before_after_metadata IS NULL OR ISJSON(before_after_metadata) = 1) AND (references_json IS NULL OR ISJSON(references_json) = 1) AND
    (other_elements IS NULL OR ISJSON(other_elements) = 1))');

-- The cache key replaces the one-row-per-finding unique index: a new template version or changed evidence
-- produces a new row, and old rows stay for audit.
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_fix_recommendations_finding' AND object_id = OBJECT_ID(N'dbo.fix_recommendations'))
DROP INDEX ux_fix_recommendations_finding ON dbo.fix_recommendations;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_recommendations_finding_lookup' AND object_id = OBJECT_ID(N'dbo.fix_recommendations'))
CREATE INDEX ix_fix_recommendations_finding_lookup ON dbo.fix_recommendations (website_id, source, finding_id, generated_at DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_fix_recommendations_key' AND object_id = OBJECT_ID(N'dbo.fix_recommendations'))
EXEC(N'CREATE UNIQUE INDEX ux_fix_recommendations_key
       ON dbo.fix_recommendations (website_id, fingerprint, template_key, template_version, evidence_hash)
       WHERE fingerprint IS NOT NULL');

-- ---------- fix_review_marks: keyed by (website, fingerprint) so a mark survives re-crawls ----------
IF OBJECT_ID(N'dbo.fix_review_marks', N'U') IS NULL
CREATE TABLE dbo.fix_review_marks (
    id                 UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id    UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id         UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    fingerprint        NVARCHAR(128)     NOT NULL,
    rule_code          NVARCHAR(100)     NOT NULL,
    state              NVARCHAR(20)      NOT NULL DEFAULT N'MarkedForReview',
    note               NVARCHAR(1000)    NULL,
    assignee_user_id   UNIQUEIDENTIFIER  NULL REFERENCES dbo.users (id) ON DELETE SET NULL,
    marked_by_user_id  UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id),
    marked_at          DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at         DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    -- SQL Server allows only one cascading action (here assignee SET NULL) from users onto this table.
    cleared_by_user_id UNIQUEIDENTIFIER  NULL REFERENCES dbo.users (id),
    cleared_at         DATETIMEOFFSET(7) NULL,
    row_version        ROWVERSION        NOT NULL,
    CONSTRAINT ck_fix_review_marks_state CHECK (state IN (N'MarkedForReview', N'Cleared'))
);
-- One active mark per problem identity; re-marking after a clear creates a new row (history kept).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_fix_review_marks_active' AND object_id = OBJECT_ID(N'dbo.fix_review_marks'))
CREATE UNIQUE INDEX ux_fix_review_marks_active ON dbo.fix_review_marks (website_id, fingerprint) WHERE state = N'MarkedForReview';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_review_marks_org_state' AND object_id = OBJECT_ID(N'dbo.fix_review_marks'))
CREATE INDEX ix_fix_review_marks_org_state ON dbo.fix_review_marks (organization_id, state, assignee_user_id);

-- ---------- fix_audit_events: append-only; details never contain code or note text ----------
IF OBJECT_ID(N'dbo.fix_audit_events', N'U') IS NULL
CREATE TABLE dbo.fix_audit_events (
    id                UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id   UNIQUEIDENTIFIER  NOT NULL,
    website_id        UNIQUEIDENTIFIER  NOT NULL,
    fingerprint       NVARCHAR(128)     NOT NULL,
    finding_id        UNIQUEIDENTIFIER  NOT NULL,
    recommendation_id UNIQUEIDENTIFIER  NULL,
    action            NVARCHAR(30)      NOT NULL,
    actor_user_id     UNIQUEIDENTIFIER  NULL,
    details           NVARCHAR(MAX)     NULL,
    correlation_id    NVARCHAR(64)      NULL,
    dedupe_key        NVARCHAR(200)     NULL,
    occurred_at       DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT ck_fix_audit_events_action CHECK (action IN
        (N'Generated', N'CodeCopied', N'GuidanceLinkOpened', N'MarkedForReview', N'ReviewUpdated', N'ReviewCleared', N'GenerationRejected')),
    CONSTRAINT ck_fix_audit_events_details CHECK (details IS NULL OR ISJSON(details) = 1)
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_audit_events_problem' AND object_id = OBJECT_ID(N'dbo.fix_audit_events'))
CREATE INDEX ix_fix_audit_events_problem ON dbo.fix_audit_events (organization_id, website_id, fingerprint, occurred_at DESC);
-- Client-reported copy events are de-duplicated per (user, recommendation, example, minute).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_fix_audit_events_dedupe' AND object_id = OBJECT_ID(N'dbo.fix_audit_events'))
CREATE UNIQUE INDEX ux_fix_audit_events_dedupe ON dbo.fix_audit_events (dedupe_key) WHERE dedupe_key IS NOT NULL;

-- Append-only: any UPDATE or DELETE is rejected (database roles/grants are not managed by this repo).
IF OBJECT_ID(N'dbo.trg_fix_audit_events_append_only', N'TR') IS NULL
EXEC(N'CREATE TRIGGER dbo.trg_fix_audit_events_append_only ON dbo.fix_audit_events
       INSTEAD OF UPDATE, DELETE
       AS
       BEGIN
           SET NOCOUNT ON;
           THROW 51000, N''fix_audit_events is append-only.'', 1;
       END');
