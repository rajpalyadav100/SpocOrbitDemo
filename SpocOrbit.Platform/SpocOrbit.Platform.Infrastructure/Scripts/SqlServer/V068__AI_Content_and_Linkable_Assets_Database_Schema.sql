/*
 DG-OFF-009 — AI Content and Linkable Asset Generator
 SpocOrbit | Microsoft SQL Server | dbo schema
 Migration draft: review against deployed schema and EF Core migrations before running.
 Reuses dbo.websites. Organization, user, opportunity, prospect, AI model, integration,
 and audit references are logical references until deployed PKs/FKs are verified.
 Execute in a controlled migration; do not modify existing tables.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRY
 BEGIN TRANSACTION;

 IF OBJECT_ID(N'dbo.websites', N'U') IS NULL
   THROW 51001, 'Required existing table dbo.websites was not found.', 1;

 IF OBJECT_ID(N'dbo.off_page_content_assets', N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_content_assets (
    id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_content_assets_id DEFAULT NEWSEQUENTIALID(),
    organization_id UNIQUEIDENTIFIER NOT NULL,
    website_id UNIQUEIDENTIFIER NOT NULL,
    opportunity_id UNIQUEIDENTIFIER NULL, -- DG-OFF-007 logical reference
    prospect_id UNIQUEIDENTIFIER NULL, -- DG-OFF-008 logical reference
    strategy_id UNIQUEIDENTIFIER NULL, -- DG-OFF-006 logical reference
    title NVARCHAR(300) NOT NULL,
    slug NVARCHAR(240) NULL,
    asset_type VARCHAR(40) NOT NULL,
    description NVARCHAR(2000) NULL,
    primary_topic NVARCHAR(250) NULL,
    target_audience NVARCHAR(500) NULL,
    target_country NVARCHAR(2) NULL,
    target_language NVARCHAR(20) NULL,
    target_page_url NVARCHAR(2048) NULL,
    intended_publisher_domain NVARCHAR(255) NULL,
    source_brief NVARCHAR(MAX) NULL,
    source_evidence_json NVARCHAR(MAX) NULL,
    status VARCHAR(30) NOT NULL CONSTRAINT DF_off_page_content_assets_status DEFAULT ('draft'),
    current_version_id UNIQUEIDENTIFIER NULL,
    approved_version_id UNIQUEIDENTIFIER NULL,
    owner_user_id UNIQUEIDENTIFIER NULL,
    created_by_user_id UNIQUEIDENTIFIER NULL,
    updated_by_user_id UNIQUEIDENTIFIER NULL,
    published_url NVARCHAR(2048) NULL,
    published_at DATETIMEOFFSET(7) NULL,
    archived_at DATETIMEOFFSET(7) NULL,
    created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_content_assets_created DEFAULT SYSDATETIMEOFFSET(),
    updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_content_assets_updated DEFAULT SYSDATETIMEOFFSET(),
    row_version ROWVERSION NOT NULL,
    CONSTRAINT PK_off_page_content_assets PRIMARY KEY (id),
    CONSTRAINT CK_off_page_content_assets_type CHECK (asset_type IN
      ('guest_article','resource_guide','case_study','original_research','expert_commentary',
       'digital_pr','infographic_brief','partnership_content','linkable_asset','other')),
    CONSTRAINT CK_off_page_content_assets_status CHECK (status IN
      ('draft','in_review','changes_requested','approved','ready_for_publication','published','archived')),
    CONSTRAINT CK_off_page_content_assets_title CHECK (LEN(LTRIM(RTRIM(title))) > 0),
    CONSTRAINT CK_off_page_content_assets_source_brief_json CHECK
      (source_evidence_json IS NULL OR ISJSON(source_evidence_json) = 1),
    CONSTRAINT CK_off_page_content_assets_published CHECK
      (status <> 'published' OR (published_url IS NOT NULL AND published_at IS NOT NULL)),
    CONSTRAINT CK_off_page_content_assets_dates CHECK (updated_at >= created_at)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_content_versions', N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_content_versions (
    id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_content_versions_id DEFAULT NEWSEQUENTIALID(),
    organization_id UNIQUEIDENTIFIER NOT NULL,
    website_id UNIQUEIDENTIFIER NOT NULL,
    asset_id UNIQUEIDENTIFIER NOT NULL,
    version_number INT NOT NULL,
    title NVARCHAR(300) NOT NULL,
    summary NVARCHAR(2000) NULL,
    content_format VARCHAR(20) NOT NULL CONSTRAINT DF_off_page_content_versions_format DEFAULT ('markdown'),
    content_body NVARCHAR(MAX) NOT NULL,
    seo_title NVARCHAR(300) NULL,
    seo_description NVARCHAR(1000) NULL,
    suggested_anchor_text NVARCHAR(300) NULL,
    suggested_target_url NVARCHAR(2048) NULL,
    citations_json NVARCHAR(MAX) NULL,
    fact_check_notes NVARCHAR(MAX) NULL,
    generation_source VARCHAR(20) NOT NULL CONSTRAINT DF_off_page_content_versions_source DEFAULT ('manual'),
    ai_model_reference NVARCHAR(250) NULL,
    ai_prompt_version NVARCHAR(100) NULL,
    ai_generation_run_id UNIQUEIDENTIFIER NULL,
    ai_usage_reference NVARCHAR(250) NULL,
    input_references_json NVARCHAR(MAX) NULL,
    change_summary NVARCHAR(1000) NULL,
    status VARCHAR(25) NOT NULL CONSTRAINT DF_off_page_content_versions_status DEFAULT ('draft'),
    submitted_for_review_at DATETIMEOFFSET(7) NULL,
    created_by_user_id UNIQUEIDENTIFIER NULL,
    created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_content_versions_created DEFAULT SYSDATETIMEOFFSET(),
    CONSTRAINT PK_off_page_content_versions PRIMARY KEY (id),
    CONSTRAINT UQ_off_page_content_versions_asset_version UNIQUE (asset_id, version_number),
    CONSTRAINT UQ_off_page_content_versions_asset_id UNIQUE (asset_id, id),
    CONSTRAINT CK_off_page_content_versions_number CHECK (version_number > 0),
    CONSTRAINT CK_off_page_content_versions_title CHECK (LEN(LTRIM(RTRIM(title))) > 0),
    CONSTRAINT CK_off_page_content_versions_format CHECK (content_format IN ('markdown','html','plain_text')),
    CONSTRAINT CK_off_page_content_versions_source CHECK (generation_source IN ('manual','ai','ai_assisted','imported')),
    CONSTRAINT CK_off_page_content_versions_status CHECK (status IN
      ('draft','in_review','changes_requested','approved','superseded')),
    CONSTRAINT CK_off_page_content_versions_citations CHECK
      (citations_json IS NULL OR ISJSON(citations_json) = 1),
    CONSTRAINT CK_off_page_content_versions_inputs CHECK
      (input_references_json IS NULL OR ISJSON(input_references_json) = 1),
    CONSTRAINT FK_off_page_content_versions_asset FOREIGN KEY (asset_id)
      REFERENCES dbo.off_page_content_assets(id)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_content_reviews', N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_content_reviews (
    id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_content_reviews_id DEFAULT NEWSEQUENTIALID(),
    organization_id UNIQUEIDENTIFIER NOT NULL,
    website_id UNIQUEIDENTIFIER NOT NULL,
    asset_id UNIQUEIDENTIFIER NOT NULL,
    version_id UNIQUEIDENTIFIER NOT NULL,
    review_round INT NOT NULL CONSTRAINT DF_off_page_content_reviews_round DEFAULT (1),
    reviewer_user_id UNIQUEIDENTIFIER NULL,
    requested_by_user_id UNIQUEIDENTIFIER NULL,
    review_status VARCHAR(25) NOT NULL CONSTRAINT DF_off_page_content_reviews_status DEFAULT ('pending'),
    decision VARCHAR(25) NULL,
    review_notes NVARCHAR(MAX) NULL,
    requested_changes_json NVARCHAR(MAX) NULL,
    checklist_json NVARCHAR(MAX) NULL,
    requested_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_content_reviews_requested DEFAULT SYSDATETIMEOFFSET(),
    reviewed_at DATETIMEOFFSET(7) NULL,
    created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_content_reviews_created DEFAULT SYSDATETIMEOFFSET(),
    updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_content_reviews_updated DEFAULT SYSDATETIMEOFFSET(),
    row_version ROWVERSION NOT NULL,
    CONSTRAINT PK_off_page_content_reviews PRIMARY KEY (id),
    CONSTRAINT CK_off_page_content_reviews_round CHECK (review_round > 0),
    CONSTRAINT CK_off_page_content_reviews_status CHECK (review_status IN ('pending','in_progress','completed','cancelled')),
    CONSTRAINT CK_off_page_content_reviews_decision CHECK
      (decision IS NULL OR decision IN ('approved','changes_requested','rejected')),
    CONSTRAINT CK_off_page_content_reviews_decision_consistency CHECK
      ((review_status = 'completed' AND decision IS NOT NULL AND reviewed_at IS NOT NULL)
       OR (review_status <> 'completed' AND decision IS NULL AND reviewed_at IS NULL)),
    CONSTRAINT CK_off_page_content_reviews_dates CHECK
      (reviewed_at IS NULL OR reviewed_at >= requested_at),
    CONSTRAINT CK_off_page_content_reviews_changes CHECK
      (requested_changes_json IS NULL OR ISJSON(requested_changes_json) = 1),
    CONSTRAINT CK_off_page_content_reviews_checklist CHECK
      (checklist_json IS NULL OR ISJSON(checklist_json) = 1),
    CONSTRAINT FK_off_page_content_reviews_asset FOREIGN KEY (asset_id)
      REFERENCES dbo.off_page_content_assets(id),
    CONSTRAINT FK_off_page_content_reviews_version FOREIGN KEY (asset_id, version_id)
      REFERENCES dbo.off_page_content_versions(asset_id, id)
  );
 END;

 -- Current/approved version must belong to the same content asset.
 IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_content_assets_current_version')
   ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT FK_off_page_content_assets_current_version
   FOREIGN KEY (id, current_version_id) REFERENCES dbo.off_page_content_versions(asset_id, id);
 IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_content_assets_approved_version')
   ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT FK_off_page_content_assets_approved_version
   FOREIGN KEY (id, approved_version_id) REFERENCES dbo.off_page_content_versions(asset_id, id);

 -- Existing website PK is known as id; confirm UNIQUEIDENTIFIER in the deployed schema.
 IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.websites')
            AND name = N'id' AND system_type_id = 36)
 BEGIN
  IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_content_assets_website')
   ALTER TABLE dbo.off_page_content_assets ADD CONSTRAINT FK_off_page_content_assets_website
     FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
  IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_content_versions_website')
   ALTER TABLE dbo.off_page_content_versions ADD CONSTRAINT FK_off_page_content_versions_website
     FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
  IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_content_reviews_website')
   ALTER TABLE dbo.off_page_content_reviews ADD CONSTRAINT FK_off_page_content_reviews_website
     FOREIGN KEY (website_id) REFERENCES dbo.websites(id);
 END
 ELSE THROW 51002, 'dbo.websites.id must be UNIQUEIDENTIFIER; reconcile schema before migration.', 1;

 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_assets') AND name = N'IX_off_page_content_assets_website_status')
  CREATE INDEX IX_off_page_content_assets_website_status ON dbo.off_page_content_assets
   (organization_id, website_id, status, updated_at DESC) INCLUDE (title, asset_type, owner_user_id);
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_assets') AND name = N'IX_off_page_content_assets_opportunity')
  CREATE INDEX IX_off_page_content_assets_opportunity ON dbo.off_page_content_assets
   (organization_id, website_id, opportunity_id) WHERE opportunity_id IS NOT NULL;
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_assets') AND name = N'IX_off_page_content_assets_prospect')
  CREATE INDEX IX_off_page_content_assets_prospect ON dbo.off_page_content_assets
   (organization_id, website_id, prospect_id) WHERE prospect_id IS NOT NULL;
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_versions') AND name = N'IX_off_page_content_versions_asset_created')
  CREATE INDEX IX_off_page_content_versions_asset_created ON dbo.off_page_content_versions
   (asset_id, created_at DESC) INCLUDE (version_number, status, generation_source);
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_reviews') AND name = N'IX_off_page_content_reviews_queue')
  CREATE INDEX IX_off_page_content_reviews_queue ON dbo.off_page_content_reviews
   (organization_id, website_id, review_status, requested_at DESC) INCLUDE (asset_id, version_id, reviewer_user_id);
 IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_content_reviews') AND name = N'IX_off_page_content_reviews_version')
  CREATE INDEX IX_off_page_content_reviews_version ON dbo.off_page_content_reviews
   (version_id, requested_at DESC) INCLUDE (decision, reviewer_user_id);

 COMMIT TRANSACTION;
 PRINT 'DG-OFF-009 schema migration completed successfully.';
END TRY
BEGIN CATCH
 IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
GO
/* IMPLEMENTATION NOTES
 1. Authorization must verify organization_id matches dbo.websites.organization_id on every read/write.
 2. Service layer must verify organization_id and website_id agree across asset/version/review rows.
 3. Version content is immutable after submission; edits create a new version.
 4. Approval applies to a specific version, not automatically to future versions.
 5. Published status requires confirmed publication URL/time and a separately authorized publishing workflow.
 6. DG-OFF-007/008 and AI gateway references are logical until physical schema is verified.
 7. AI-generated research, quotations, statistics and citations require factual verification; never fabricate sources.
 8. Linkable content asset is not an acquired backlink; DG-OFF-003 verification is authoritative.
 9. No credential storage or duplicate AI gateway, scheduler, audit or user tables.
 10. Current/approved version pointer changes and status transitions must be transactional and audited.
 11. Idempotent CREATE guards do not migrate older/different definitions: compare schema before deployment.
*/
