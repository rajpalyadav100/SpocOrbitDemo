/*
DG-OFF-007 — AI Backlink Opportunity Discovery
SQL Server schema for the existing SpocOrbit MVC monolith.

Tables:
  dbo.off_page_opportunities
  dbo.off_page_opportunity_evidence
  dbo.off_page_opportunity_scores

Reuse dbo.websites and existing organization/user, authorization, entitlement,
audit, AI gateway, worker and scheduler infrastructure. Reuse DG-OFF-002 through
DG-OFF-006 data; do not duplicate their entities.

Assumption: dbo.websites.id is UNIQUEIDENTIFIER. Verify deployed key types and
table names before applying migrations. Optional cross-module references are
stored as source references until exact deployed schemas are confirmed.
An opportunity is a prospect, never an acquired backlink.
*/
SET XACT_ABORT ON;
GO
BEGIN TRY
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.off_page_opportunities',N'U') IS NULL
BEGIN
CREATE TABLE dbo.off_page_opportunities
(
 id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_opportunities_id DEFAULT NEWSEQUENTIALID(),
 organization_id UNIQUEIDENTIFIER NOT NULL,
 website_id UNIQUEIDENTIFIER NOT NULL,
 opportunity_type NVARCHAR(50) NOT NULL,
 title NVARCHAR(250) NOT NULL,
 description NVARCHAR(3000) NULL,
 rationale NVARCHAR(3000) NULL,
 referring_domain NVARCHAR(253) NULL,
 normalized_domain NVARCHAR(253) NULL,
 domain_hash VARBINARY(32) NULL,
 source_url NVARCHAR(2048) NULL,
 suggested_target_url NVARCHAR(2048) NULL,
 industry NVARCHAR(200) NULL,
 topic NVARCHAR(300) NULL,
 target_country NVARCHAR(100) NULL,
 target_language NVARCHAR(50) NULL,
 discovery_method NVARCHAR(50) NOT NULL,
 discovery_run_reference NVARCHAR(200) NULL,
 competitor_id UNIQUEIDENTIFIER NULL,
 competitor_analysis_id UNIQUEIDENTIFIER NULL,
 strategy_id UNIQUEIDENTIFIER NULL,
 strategy_item_id UNIQUEIDENTIFIER NULL,
 status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_opportunities_status DEFAULT(N'discovered'),
 priority NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_opportunities_priority DEFAULT(N'medium'),
 qualification_status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_opportunities_qualification DEFAULT(N'pending'),
 first_discovered_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunities_first DEFAULT(SYSDATETIMEOFFSET()),
 last_seen_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunities_last DEFAULT(SYSDATETIMEOFFSET()),
 last_validated_at DATETIMEOFFSET(7) NULL,
 expires_at DATETIMEOFFSET(7) NULL,
 assigned_to UNIQUEIDENTIFIER NULL,
 qualified_by UNIQUEIDENTIFIER NULL,
 qualified_at DATETIMEOFFSET(7) NULL,
 dismissed_by UNIQUEIDENTIFIER NULL,
 dismissed_at DATETIMEOFFSET(7) NULL,
 dismissal_reason NVARCHAR(1000) NULL,
 acquired_backlink_id UNIQUEIDENTIFIER NULL,
 acquired_verified_at DATETIMEOFFSET(7) NULL,
 tags_json NVARCHAR(MAX) NULL,
 attributes_json NVARCHAR(MAX) NULL,
 notes NVARCHAR(2000) NULL,
 created_by UNIQUEIDENTIFIER NULL,
 updated_by UNIQUEIDENTIFIER NULL,
 created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunities_created DEFAULT(SYSDATETIMEOFFSET()),
 updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunities_updated DEFAULT(SYSDATETIMEOFFSET()),
 CONSTRAINT PK_off_page_opportunities PRIMARY KEY CLUSTERED(id),
 CONSTRAINT FK_off_page_opportunities_websites FOREIGN KEY(website_id) REFERENCES dbo.websites(id),
 CONSTRAINT CK_off_page_opportunities_type CHECK(opportunity_type IN
 (N'competitor_link_gap',N'resource_page',N'guest_contribution',N'digital_pr',N'broken_link',N'unlinked_mention',N'partnership',N'industry_directory',N'content_collaboration',N'other')),
 CONSTRAINT CK_off_page_opportunities_method CHECK(discovery_method IN
 (N'internal_crawl',N'competitor_analysis',N'link_gap',N'ai_research',N'strategy',N'manual',N'import')),
 CONSTRAINT CK_off_page_opportunities_status CHECK(status IN
 (N'discovered',N'under_review',N'qualified',N'in_progress',N'converted',N'dismissed',N'expired',N'unavailable')),
 CONSTRAINT CK_off_page_opportunities_priority CHECK(priority IN(N'low',N'medium',N'high',N'critical')),
 CONSTRAINT CK_off_page_opportunities_qualification CHECK(qualification_status IN(N'pending',N'qualified',N'rejected',N'needs_validation')),
 CONSTRAINT CK_off_page_opportunities_hash CHECK(domain_hash IS NULL OR DATALENGTH(domain_hash)=32),
 CONSTRAINT CK_off_page_opportunities_dates CHECK(expires_at IS NULL OR expires_at>=first_discovered_at),
 CONSTRAINT CK_off_page_opportunities_acquired CHECK(
   (status<>N'converted' AND acquired_backlink_id IS NULL AND acquired_verified_at IS NULL)
   OR (status=N'converted' AND acquired_backlink_id IS NOT NULL AND acquired_verified_at IS NOT NULL)),
 CONSTRAINT CK_off_page_opportunities_tags CHECK(tags_json IS NULL OR ISJSON(tags_json)=1),
 CONSTRAINT CK_off_page_opportunities_attributes CHECK(attributes_json IS NULL OR ISJSON(attributes_json)=1)
);
END;

IF OBJECT_ID(N'dbo.off_page_opportunity_evidence',N'U') IS NULL
BEGIN
CREATE TABLE dbo.off_page_opportunity_evidence
(
 id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_opportunity_evidence_id DEFAULT NEWSEQUENTIALID(),
 organization_id UNIQUEIDENTIFIER NOT NULL,
 website_id UNIQUEIDENTIFIER NOT NULL,
 opportunity_id UNIQUEIDENTIFIER NOT NULL,
 evidence_type NVARCHAR(50) NOT NULL,
 evidence_role NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_opportunity_evidence_role DEFAULT(N'supporting'),
 source_module NVARCHAR(50) NOT NULL,
 source_entity NVARCHAR(100) NULL,
 source_record_id UNIQUEIDENTIFIER NULL,
 source_reference NVARCHAR(500) NULL,
 source_url NVARCHAR(2048) NULL,
 observed_value NVARCHAR(2000) NULL,
 evidence_summary NVARCHAR(2000) NULL,
 evidence_payload_json NVARCHAR(MAX) NULL,
 confidence_score DECIMAL(6,2) NULL,
 observed_at DATETIMEOFFSET(7) NULL,
 collected_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunity_evidence_collected DEFAULT(SYSDATETIMEOFFSET()),
 is_current BIT NOT NULL CONSTRAINT DF_off_page_opportunity_evidence_current DEFAULT(1),
 created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunity_evidence_created DEFAULT(SYSDATETIMEOFFSET()),
 CONSTRAINT PK_off_page_opportunity_evidence PRIMARY KEY CLUSTERED(id),
 CONSTRAINT FK_off_page_opportunity_evidence_opportunity FOREIGN KEY(opportunity_id) REFERENCES dbo.off_page_opportunities(id),
 CONSTRAINT CK_off_page_opportunity_evidence_type CHECK(evidence_type IN
 (N'competitor_backlink',N'competitor_link_gap',N'referring_page',N'topic_relevance',N'page_content',N'broken_link',N'unlinked_mention',N'contact_or_publisher_info',N'target_page_match',N'quality_signal',N'other')),
 CONSTRAINT CK_off_page_opportunity_evidence_role CHECK(evidence_role IN(N'supporting',N'contradicting',N'context')),
 CONSTRAINT CK_off_page_opportunity_evidence_module CHECK(source_module IN
 (N'discovery',N'backlinks',N'competitors',N'quality',N'strategy',N'ai_research',N'manual',N'external_public_source')),
 CONSTRAINT CK_off_page_opportunity_evidence_confidence CHECK(confidence_score IS NULL OR confidence_score BETWEEN 0 AND 100),
 CONSTRAINT CK_off_page_opportunity_evidence_json CHECK(evidence_payload_json IS NULL OR ISJSON(evidence_payload_json)=1)
);
END;

IF OBJECT_ID(N'dbo.off_page_opportunity_scores',N'U') IS NULL
BEGIN
CREATE TABLE dbo.off_page_opportunity_scores
(
 id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_opportunity_scores_id DEFAULT NEWSEQUENTIALID(),
 organization_id UNIQUEIDENTIFIER NOT NULL,
 website_id UNIQUEIDENTIFIER NOT NULL,
 opportunity_id UNIQUEIDENTIFIER NOT NULL,
 scoring_version INT NOT NULL,
 scoring_status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_opportunity_scores_status DEFAULT(N'completed'),
 overall_score DECIMAL(6,2) NULL,
 relevance_score DECIMAL(6,2) NULL,
 business_fit_score DECIMAL(6,2) NULL,
 link_quality_potential DECIMAL(6,2) NULL,
 evidence_confidence DECIMAL(6,2) NULL,
 effort_score DECIMAL(6,2) NULL,
 risk_score DECIMAL(6,2) NULL,
 priority NVARCHAR(20) NULL,
 score_explanation NVARCHAR(3000) NULL,
 score_breakdown_json NVARCHAR(MAX) NULL,
 evidence_snapshot_json NVARCHAR(MAX) NULL,
 warnings_json NVARCHAR(MAX) NULL,
 evaluated_signals_count INT NOT NULL CONSTRAINT DF_off_page_opportunity_scores_evaluated DEFAULT(0),
 unavailable_signals_count INT NOT NULL CONSTRAINT DF_off_page_opportunity_scores_unavailable DEFAULT(0),
 scored_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunity_scores_scored DEFAULT(SYSDATETIMEOFFSET()),
 next_reassessment_at DATETIMEOFFSET(7) NULL,
 created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunity_scores_created DEFAULT(SYSDATETIMEOFFSET()),
 updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_opportunity_scores_updated DEFAULT(SYSDATETIMEOFFSET()),
 CONSTRAINT PK_off_page_opportunity_scores PRIMARY KEY CLUSTERED(id),
 CONSTRAINT FK_off_page_opportunity_scores_opportunity FOREIGN KEY(opportunity_id) REFERENCES dbo.off_page_opportunities(id),
 CONSTRAINT UQ_off_page_opportunity_scores_opportunity UNIQUE(opportunity_id),
 CONSTRAINT CK_off_page_opportunity_scores_status CHECK(scoring_status IN(N'queued',N'running',N'completed',N'partial',N'failed',N'not_scored')),
 CONSTRAINT CK_off_page_opportunity_scores_version CHECK(scoring_version>0),
 CONSTRAINT CK_off_page_opportunity_scores_counts CHECK(evaluated_signals_count>=0 AND unavailable_signals_count>=0),
 CONSTRAINT CK_off_page_opportunity_scores_values CHECK(
  (overall_score IS NULL OR overall_score BETWEEN 0 AND 100) AND
  (relevance_score IS NULL OR relevance_score BETWEEN 0 AND 100) AND
  (business_fit_score IS NULL OR business_fit_score BETWEEN 0 AND 100) AND
  (link_quality_potential IS NULL OR link_quality_potential BETWEEN 0 AND 100) AND
  (evidence_confidence IS NULL OR evidence_confidence BETWEEN 0 AND 100) AND
  (effort_score IS NULL OR effort_score BETWEEN 0 AND 100) AND
  (risk_score IS NULL OR risk_score BETWEEN 0 AND 100)),
 CONSTRAINT CK_off_page_opportunity_scores_priority CHECK(priority IS NULL OR priority IN(N'low',N'medium',N'high',N'critical')),
 CONSTRAINT CK_off_page_opportunity_scores_breakdown CHECK(score_breakdown_json IS NULL OR ISJSON(score_breakdown_json)=1),
 CONSTRAINT CK_off_page_opportunity_scores_evidence CHECK(evidence_snapshot_json IS NULL OR ISJSON(evidence_snapshot_json)=1),
 CONSTRAINT CK_off_page_opportunity_scores_warnings CHECK(warnings_json IS NULL OR ISJSON(warnings_json)=1)
);
END;

/* Indexes */
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_opportunities_org_website_status' AND object_id=OBJECT_ID(N'dbo.off_page_opportunities'))
 CREATE INDEX IX_off_page_opportunities_org_website_status ON dbo.off_page_opportunities(organization_id,website_id,status,priority,created_at DESC)
 INCLUDE(opportunity_type,title,normalized_domain,discovery_method,qualification_status);

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_opportunities_domain_hash' AND object_id=OBJECT_ID(N'dbo.off_page_opportunities'))
 CREATE INDEX IX_off_page_opportunities_domain_hash ON dbo.off_page_opportunities(website_id,domain_hash)
 INCLUDE(status,opportunity_type,normalized_domain);

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_opportunities_discovery_date' AND object_id=OBJECT_ID(N'dbo.off_page_opportunities'))
 CREATE INDEX IX_off_page_opportunities_discovery_date ON dbo.off_page_opportunities(website_id,first_discovered_at DESC)
 INCLUDE(status,priority,opportunity_type,title);

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_opportunity_evidence_opportunity' AND object_id=OBJECT_ID(N'dbo.off_page_opportunity_evidence'))
 CREATE INDEX IX_off_page_opportunity_evidence_opportunity ON dbo.off_page_opportunity_evidence(opportunity_id,is_current,collected_at DESC)
 INCLUDE(evidence_type,evidence_role,source_module,source_record_id,confidence_score);

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_opportunity_evidence_source' AND object_id=OBJECT_ID(N'dbo.off_page_opportunity_evidence'))
 CREATE INDEX IX_off_page_opportunity_evidence_source ON dbo.off_page_opportunity_evidence(source_module,source_entity,source_record_id)
 INCLUDE(opportunity_id,evidence_type,is_current);

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_opportunity_scores_org_website_score' AND object_id=OBJECT_ID(N'dbo.off_page_opportunity_scores'))
 CREATE INDEX IX_off_page_opportunity_scores_org_website_score ON dbo.off_page_opportunity_scores(organization_id,website_id,overall_score DESC)
 INCLUDE(opportunity_id,priority,scoring_status,scored_at);

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_opportunity_scores_status_scored' AND object_id=OBJECT_ID(N'dbo.off_page_opportunity_scores'))
 CREATE INDEX IX_off_page_opportunity_scores_status_scored ON dbo.off_page_opportunity_scores(website_id,scoring_status,scored_at DESC)
 INCLUDE(opportunity_id,overall_score,priority);

COMMIT TRANSACTION;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
GO

/*
APPLICATION RULES
1. Validate organization_id and website_id against dbo.websites and enforce
   tenant/site consistency for opportunity, evidence and score records.
2. Reuse DG-OFF-002 discovery, DG-OFF-003 backlink verification, DG-OFF-004
   competitor/link-gap evidence, DG-OFF-005 quality scores and DG-OFF-006
   strategy context. Do not duplicate those datasets.
3. Normalize domains centrally before hashing; use the same canonicalization
   policy throughout discovery, competitor and backlink modules.
4. Prevent duplicate active opportunities for the same website/domain/type/
   target context in application logic; finalize a unique key only after
   confirming business deduplication rules.
5. Evidence must retain source module/entity/record and observation timestamp.
   Mark stale evidence non-current rather than deleting it.
6. Missing evidence is unavailable, not zero. Scores need explanations,
   confidence and unavailable-signal counts. Define scoring weights/version.
7. Unknown traffic, authority, contacts, publisher acceptance and ranking gains
   must not be invented.
8. An opportunity is not a backlink. Set status=converted and populate the
   acquired backlink fields only after DG-OFF-003 verifies the target backlink.
   Validate that backlink reference in service logic; add its FK after schema
   inspection.
9. Reuse existing AI gateway, usage metering, workers, scheduler, authorization,
   audit and notification infrastructure.
10. This schema has no score-history table. If historical score snapshots are
    required, create a separate story/table; do not treat evidence as score history.
*/
