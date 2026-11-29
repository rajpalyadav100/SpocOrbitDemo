/*
 BE-OFF-009 (DG-OFF-009) V071 - reconcile the V068 content-asset draft with the approved content behaviour.
 Forward-only, additive and idempotent. V068 is never edited. Single batch, no GO, safe to re-run.

 1. Assets: brief / fact-check / tags JSON (ISJSON), assigned reviewer, publication confirmation columns, widened type and status checks
    (adds article_outline, content_brief, research_proposal types and the rejected status).
 2. Versions: parent version, content hash, word count, validation summary, idempotency key (one version per generation key), widened status check (rejected),
    and a trigger that makes saved versions immutable (content can change only while status = 'draft'; rows are never deleted).
 3. Reviews: at most one open (pending / in_progress) review per version.
 Rollback (manual, not run by the forward-only migrator): drop the trigger TR_off_page_content_versions_immutable, the added indexes and the added columns.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.off_page_content_assets', N'U') IS NULL OR OBJECT_ID(N'dbo.off_page_content_versions', N'U') IS NULL OR OBJECT_ID(N'dbo.off_page_content_reviews', N'U') IS NULL
    THROW 51071, 'V068 content tables are missing; apply V068 first.', 1;

/* ---- 1. assets ---- */
IF COL_LENGTH(N'dbo.off_page_content_assets', N'brief_json') IS NULL ALTER TABLE dbo.off_page_content_assets ADD brief_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'fact_check_json') IS NULL ALTER TABLE dbo.off_page_content_assets ADD fact_check_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'tags_json') IS NULL ALTER TABLE dbo.off_page_content_assets ADD tags_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'assigned_reviewer_user_id') IS NULL ALTER TABLE dbo.off_page_content_assets ADD assigned_reviewer_user_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'publisher_site') IS NULL ALTER TABLE dbo.off_page_content_assets ADD publisher_site NVARCHAR(255) NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'publication_confirmation_source') IS NULL ALTER TABLE dbo.off_page_content_assets ADD publication_confirmation_source VARCHAR(40) NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'publication_evidence_reference') IS NULL ALTER TABLE dbo.off_page_content_assets ADD publication_evidence_reference NVARCHAR(1000) NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'publication_confirmed_by_user_id') IS NULL ALTER TABLE dbo.off_page_content_assets ADD publication_confirmed_by_user_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.off_page_content_assets', N'publication_failure_note') IS NULL ALTER TABLE dbo.off_page_content_assets ADD publication_failure_note NVARCHAR(1000) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_assets_brief_json' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_assets'))
    EXEC (N'ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT CK_off_page_content_assets_brief_json CHECK (brief_json IS NULL OR ISJSON(brief_json) = 1)');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_assets_fact_json' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_assets'))
    EXEC (N'ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT CK_off_page_content_assets_fact_json CHECK (fact_check_json IS NULL OR ISJSON(fact_check_json) = 1)');
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_assets_tags_json' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_assets'))
    EXEC (N'ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT CK_off_page_content_assets_tags_json CHECK (tags_json IS NULL OR ISJSON(tags_json) = 1)');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_assets_type' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_assets') AND definition LIKE N'%research_proposal%')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_assets_type' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_assets'))
        ALTER TABLE dbo.off_page_content_assets DROP CONSTRAINT CK_off_page_content_assets_type;
    ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT CK_off_page_content_assets_type CHECK (asset_type IN
        ('guest_article','resource_guide','case_study','original_research','expert_commentary','digital_pr','infographic_brief','partnership_content','linkable_asset','other',
         'article_outline','content_brief','research_proposal'));
END;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_assets_status' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_assets') AND definition LIKE N'%rejected%')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_assets_status' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_assets'))
        ALTER TABLE dbo.off_page_content_assets DROP CONSTRAINT CK_off_page_content_assets_status;
    ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT CK_off_page_content_assets_status CHECK (status IN
        ('draft','in_review','changes_requested','approved','rejected','ready_for_publication','published','archived'));
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_assets') AND name = N'IX_off_page_content_assets_strategy')
    CREATE INDEX IX_off_page_content_assets_strategy ON dbo.off_page_content_assets (organization_id, website_id, strategy_id) WHERE strategy_id IS NOT NULL;

/* ---- 2. versions ---- */
IF COL_LENGTH(N'dbo.off_page_content_versions', N'parent_version_id') IS NULL ALTER TABLE dbo.off_page_content_versions ADD parent_version_id UNIQUEIDENTIFIER NULL;
IF COL_LENGTH(N'dbo.off_page_content_versions', N'content_hash') IS NULL ALTER TABLE dbo.off_page_content_versions ADD content_hash CHAR(64) NULL;
IF COL_LENGTH(N'dbo.off_page_content_versions', N'word_count') IS NULL ALTER TABLE dbo.off_page_content_versions ADD word_count INT NOT NULL CONSTRAINT DF_off_page_content_versions_words DEFAULT (0);
IF COL_LENGTH(N'dbo.off_page_content_versions', N'validation_summary_json') IS NULL ALTER TABLE dbo.off_page_content_versions ADD validation_summary_json NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.off_page_content_versions', N'idempotency_key') IS NULL ALTER TABLE dbo.off_page_content_versions ADD idempotency_key NVARCHAR(100) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_versions_validation_json' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_versions'))
    EXEC (N'ALTER TABLE dbo.off_page_content_versions ADD CONSTRAINT CK_off_page_content_versions_validation_json CHECK (validation_summary_json IS NULL OR ISJSON(validation_summary_json) = 1)');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_versions_status' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_versions') AND definition LIKE N'%rejected%')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_content_versions_status' AND parent_object_id = OBJECT_ID(N'dbo.off_page_content_versions'))
        ALTER TABLE dbo.off_page_content_versions DROP CONSTRAINT CK_off_page_content_versions_status;
    ALTER TABLE dbo.off_page_content_versions ADD CONSTRAINT CK_off_page_content_versions_status CHECK (status IN
        ('draft','in_review','changes_requested','approved','rejected','superseded'));
END;

-- One version per generation key: a retried generation can never create a second version.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_versions') AND name = N'UX_off_page_content_versions_idempotency')
    EXEC (N'IF NOT EXISTS (SELECT 1 FROM dbo.off_page_content_versions WHERE idempotency_key IS NOT NULL GROUP BY asset_id, idempotency_key HAVING COUNT(*) > 1)
    CREATE UNIQUE INDEX UX_off_page_content_versions_idempotency ON dbo.off_page_content_versions (asset_id, idempotency_key) WHERE idempotency_key IS NOT NULL');

/* Immutability: once a version leaves draft, its content never changes and no version is ever deleted. Status and submitted_for_review_at may change. */
IF OBJECT_ID(N'dbo.TR_off_page_content_versions_immutable', N'TR') IS NULL
    EXEC (N'CREATE TRIGGER dbo.TR_off_page_content_versions_immutable ON dbo.off_page_content_versions AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM inserted)
    BEGIN
        THROW 51072, ''Content versions are immutable and cannot be deleted.'', 1;
    END;
    IF EXISTS (SELECT 1 FROM deleted d JOIN inserted i ON i.id = d.id
               WHERE d.status <> ''draft''
                 AND (i.title <> d.title OR i.content_body <> d.content_body OR ISNULL(i.summary, N'''') <> ISNULL(d.summary, N'''')
                      OR ISNULL(i.content_hash, '''') <> ISNULL(d.content_hash, '''') OR i.version_number <> d.version_number OR i.asset_id <> d.asset_id
                      OR ISNULL(i.citations_json, N'''') <> ISNULL(d.citations_json, N'''') OR i.generation_source <> d.generation_source))
    BEGIN
        THROW 51073, ''A content version is immutable once it has left draft; create a new version instead.'', 1;
    END;
END');

/* ---- 3. reviews: one open review per version ---- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_reviews') AND name = N'UX_off_page_content_reviews_open_version')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_content_reviews WHERE review_status IN ('pending','in_progress') GROUP BY version_id HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_off_page_content_reviews_open_version ON dbo.off_page_content_reviews (version_id) WHERE review_status IN (''pending'',''in_progress'')');
