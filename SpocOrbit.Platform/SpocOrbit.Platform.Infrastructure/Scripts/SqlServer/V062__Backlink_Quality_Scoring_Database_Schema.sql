/*
    DG-OFF-005 — Backlink Quality Scoring Engine
    SQL Server schema for the existing SpocOrbit MVC monolith.

    Tables:
      dbo.off_page_quality_rules
      dbo.off_page_quality_scores
      dbo.off_page_quality_score_history

    Dependencies / reuse:
      dbo.websites
      dbo.off_page_backlinks (DG-OFF-003)
      Existing organization, user, authorization, audit, AI gateway and worker infrastructure.

    Deployment order:
      DG-OFF-003 backlink tables must exist before this script is deployed.

    IMPORTANT:
      - This schema stores explainable scores for observed backlinks.
      - A score is an assessment, not a promise of ranking improvement.
      - Missing evidence must remain unknown; do not silently treat it as zero.
      - Confirm live table names, key types and migration conventions before deployment.
*/

SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    /* ---------------------------------------------------------------
       1. Quality scoring rules
       Versioned rule definitions used by the scoring engine.
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_quality_rules', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_quality_rules
        (
            id                      UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_quality_rules_id DEFAULT NEWSEQUENTIALID(),

            organization_id         UNIQUEIDENTIFIER NULL,
            rule_code               NVARCHAR(100) NOT NULL,
            rule_name               NVARCHAR(200) NOT NULL,
            description             NVARCHAR(2000) NULL,

            rule_category           NVARCHAR(40) NOT NULL,
            scoring_method          NVARCHAR(40) NOT NULL,
            weight                  DECIMAL(7,4) NOT NULL,
            is_required             BIT NOT NULL
                CONSTRAINT DF_off_page_quality_rules_required DEFAULT(0),

            configuration_json      NVARCHAR(MAX) NULL,
            evidence_requirements_json NVARCHAR(MAX) NULL,

            rule_version            INT NOT NULL
                CONSTRAINT DF_off_page_quality_rules_version DEFAULT(1),
            is_system_rule          BIT NOT NULL
                CONSTRAINT DF_off_page_quality_rules_system DEFAULT(0),
            is_enabled              BIT NOT NULL
                CONSTRAINT DF_off_page_quality_rules_enabled DEFAULT(1),

            effective_from          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_rules_effective_from DEFAULT(SYSDATETIMEOFFSET()),
            effective_to            DATETIMEOFFSET(7) NULL,

            created_by              UNIQUEIDENTIFIER NULL,
            updated_by              UNIQUEIDENTIFIER NULL,
            created_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_rules_created DEFAULT(SYSDATETIMEOFFSET()),
            updated_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_rules_updated DEFAULT(SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_quality_rules PRIMARY KEY CLUSTERED(id),

            CONSTRAINT CK_off_page_quality_rules_category
                CHECK(rule_category IN
                    (N'relevance',N'trust',N'editorial',N'link_attributes',
                     N'source_quality',N'spam_risk',N'technical',N'referral_potential',N'other')),

            CONSTRAINT CK_off_page_quality_rules_method
                CHECK(scoring_method IN
                    (N'boolean',N'range',N'threshold',N'weighted',N'classification',N'custom')),

            CONSTRAINT CK_off_page_quality_rules_weight
                CHECK(weight >= 0 AND weight <= 100),

            CONSTRAINT CK_off_page_quality_rules_version
                CHECK(rule_version > 0),

            CONSTRAINT CK_off_page_quality_rules_effective_dates
                CHECK(effective_to IS NULL OR effective_to > effective_from),

            CONSTRAINT CK_off_page_quality_rules_configuration_json
                CHECK(configuration_json IS NULL OR ISJSON(configuration_json)=1),

            CONSTRAINT CK_off_page_quality_rules_evidence_json
                CHECK(evidence_requirements_json IS NULL OR ISJSON(evidence_requirements_json)=1)
        );
    END;

    /* ---------------------------------------------------------------
       2. Current quality score per backlink
       Stores the latest calculated score and its explainable components.
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_quality_scores', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_quality_scores
        (
            id                      UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_quality_scores_id DEFAULT NEWSEQUENTIALID(),

            organization_id         UNIQUEIDENTIFIER NOT NULL,
            website_id              UNIQUEIDENTIFIER NOT NULL,
            backlink_id             UNIQUEIDENTIFIER NOT NULL,

            scoring_version         INT NOT NULL,
            scoring_status          NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_quality_scores_status DEFAULT(N'completed'),

            overall_score           DECIMAL(6,2) NULL,
            quality_grade           NVARCHAR(20) NULL,
            quality_label           NVARCHAR(40) NULL,
            confidence_score        DECIMAL(6,2) NULL,

            relevance_score         DECIMAL(6,2) NULL,
            trust_score             DECIMAL(6,2) NULL,
            editorial_score         DECIMAL(6,2) NULL,
            link_attribute_score    DECIMAL(6,2) NULL,
            source_quality_score    DECIMAL(6,2) NULL,
            spam_risk_score         DECIMAL(6,2) NULL,
            technical_score         DECIMAL(6,2) NULL,
            referral_potential_score DECIMAL(6,2) NULL,

            evaluated_rules_count   INT NOT NULL
                CONSTRAINT DF_off_page_quality_scores_rules_count DEFAULT(0),
            unavailable_rules_count INT NOT NULL
                CONSTRAINT DF_off_page_quality_scores_unavailable_count DEFAULT(0),

            score_breakdown_json    NVARCHAR(MAX) NULL,
            evidence_json           NVARCHAR(MAX) NULL,
            warnings_json           NVARCHAR(MAX) NULL,

            scoring_started_at      DATETIMEOFFSET(7) NULL,
            scored_at               DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_scores_scored_at DEFAULT(SYSDATETIMEOFFSET()),
            next_reassessment_at    DATETIMEOFFSET(7) NULL,

            created_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_scores_created DEFAULT(SYSDATETIMEOFFSET()),
            updated_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_scores_updated DEFAULT(SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_quality_scores PRIMARY KEY CLUSTERED(id),

            CONSTRAINT FK_off_page_quality_scores_websites
                FOREIGN KEY(website_id) REFERENCES dbo.websites(id),

            CONSTRAINT FK_off_page_quality_scores_backlinks
                FOREIGN KEY(backlink_id) REFERENCES dbo.off_page_backlinks(id),

            CONSTRAINT UQ_off_page_quality_scores_backlink
                UNIQUE(backlink_id),

            CONSTRAINT CK_off_page_quality_scores_status
                CHECK(scoring_status IN(N'queued',N'running',N'completed',N'partial',N'failed',N'not_scored')),

            CONSTRAINT CK_off_page_quality_scores_version
                CHECK(scoring_version > 0),

            CONSTRAINT CK_off_page_quality_scores_counts
                CHECK(evaluated_rules_count >= 0 AND unavailable_rules_count >= 0),

            CONSTRAINT CK_off_page_quality_scores_overall
                CHECK(overall_score IS NULL OR overall_score BETWEEN 0 AND 100),

            CONSTRAINT CK_off_page_quality_scores_confidence
                CHECK(confidence_score IS NULL OR confidence_score BETWEEN 0 AND 100),

            CONSTRAINT CK_off_page_quality_scores_components
                CHECK(
                    (relevance_score IS NULL OR relevance_score BETWEEN 0 AND 100) AND
                    (trust_score IS NULL OR trust_score BETWEEN 0 AND 100) AND
                    (editorial_score IS NULL OR editorial_score BETWEEN 0 AND 100) AND
                    (link_attribute_score IS NULL OR link_attribute_score BETWEEN 0 AND 100) AND
                    (source_quality_score IS NULL OR source_quality_score BETWEEN 0 AND 100) AND
                    (spam_risk_score IS NULL OR spam_risk_score BETWEEN 0 AND 100) AND
                    (technical_score IS NULL OR technical_score BETWEEN 0 AND 100) AND
                    (referral_potential_score IS NULL OR referral_potential_score BETWEEN 0 AND 100)
                ),

            CONSTRAINT CK_off_page_quality_scores_grade
                CHECK(quality_grade IS NULL OR quality_grade IN(N'A',N'B',N'C',N'D',N'F')),

            CONSTRAINT CK_off_page_quality_scores_breakdown_json
                CHECK(score_breakdown_json IS NULL OR ISJSON(score_breakdown_json)=1),

            CONSTRAINT CK_off_page_quality_scores_evidence_json
                CHECK(evidence_json IS NULL OR ISJSON(evidence_json)=1),

            CONSTRAINT CK_off_page_quality_scores_warnings_json
                CHECK(warnings_json IS NULL OR ISJSON(warnings_json)=1)
        );
    END;

    /* ---------------------------------------------------------------
       3. Append-only score history
       One row per score recalculation/change. Keep prior assessments.
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_quality_score_history', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_quality_score_history
        (
            id                      UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_quality_score_history_id DEFAULT NEWSEQUENTIALID(),

            organization_id         UNIQUEIDENTIFIER NOT NULL,
            website_id              UNIQUEIDENTIFIER NOT NULL,
            backlink_id             UNIQUEIDENTIFIER NOT NULL,
            quality_score_id        UNIQUEIDENTIFIER NOT NULL,

            event_type              NVARCHAR(40) NOT NULL,
            previous_score          DECIMAL(6,2) NULL,
            current_score           DECIMAL(6,2) NULL,
            previous_grade          NVARCHAR(20) NULL,
            current_grade           NVARCHAR(20) NULL,
            previous_confidence     DECIMAL(6,2) NULL,
            current_confidence      DECIMAL(6,2) NULL,

            previous_breakdown_json NVARCHAR(MAX) NULL,
            current_breakdown_json  NVARCHAR(MAX) NULL,
            change_summary          NVARCHAR(2000) NULL,
            evidence_reference_json NVARCHAR(MAX) NULL,

            scoring_version         INT NOT NULL,
            changed_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_score_history_changed DEFAULT(SYSDATETIMEOFFSET()),
            created_at              DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_quality_score_history_created DEFAULT(SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_quality_score_history PRIMARY KEY CLUSTERED(id),

            CONSTRAINT FK_off_page_quality_score_history_websites
                FOREIGN KEY(website_id) REFERENCES dbo.websites(id),

            CONSTRAINT FK_off_page_quality_score_history_backlinks
                FOREIGN KEY(backlink_id) REFERENCES dbo.off_page_backlinks(id),

            CONSTRAINT FK_off_page_quality_score_history_scores
                FOREIGN KEY(quality_score_id) REFERENCES dbo.off_page_quality_scores(id),

            CONSTRAINT CK_off_page_quality_score_history_event
                CHECK(event_type IN
                    (N'initial_score',N'rescored',N'rule_set_changed',N'evidence_changed',
                     N'score_corrected',N'status_changed')),

            CONSTRAINT CK_off_page_quality_score_history_scores
                CHECK(
                    (previous_score IS NULL OR previous_score BETWEEN 0 AND 100) AND
                    (current_score IS NULL OR current_score BETWEEN 0 AND 100) AND
                    (previous_confidence IS NULL OR previous_confidence BETWEEN 0 AND 100) AND
                    (current_confidence IS NULL OR current_confidence BETWEEN 0 AND 100)
                ),

            CONSTRAINT CK_off_page_quality_score_history_version
                CHECK(scoring_version > 0),

            CONSTRAINT CK_off_page_quality_score_history_previous_json
                CHECK(previous_breakdown_json IS NULL OR ISJSON(previous_breakdown_json)=1),

            CONSTRAINT CK_off_page_quality_score_history_current_json
                CHECK(current_breakdown_json IS NULL OR ISJSON(current_breakdown_json)=1),

            CONSTRAINT CK_off_page_quality_score_history_evidence_json
                CHECK(evidence_reference_json IS NULL OR ISJSON(evidence_reference_json)=1)
        );
    END;

    /* ---------------------------------------------------------------
       4. Indexes
       --------------------------------------------------------------- */
    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name=N'IX_off_page_quality_rules_scope_enabled'
          AND object_id=OBJECT_ID(N'dbo.off_page_quality_rules')
    )
        CREATE INDEX IX_off_page_quality_rules_scope_enabled
        ON dbo.off_page_quality_rules(is_enabled,rule_category,rule_code,rule_version)
        INCLUDE(weight,is_required,effective_from,effective_to,organization_id);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name=N'IX_off_page_quality_scores_org_website_score'
          AND object_id=OBJECT_ID(N'dbo.off_page_quality_scores')
    )
        CREATE INDEX IX_off_page_quality_scores_org_website_score
        ON dbo.off_page_quality_scores(organization_id,website_id,overall_score DESC)
        INCLUDE(backlink_id,quality_grade,quality_label,scoring_status,scored_at);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name=N'IX_off_page_quality_scores_status_scored'
          AND object_id=OBJECT_ID(N'dbo.off_page_quality_scores')
    )
        CREATE INDEX IX_off_page_quality_scores_status_scored
        ON dbo.off_page_quality_scores(website_id,scoring_status,scored_at DESC)
        INCLUDE(backlink_id,overall_score,quality_grade);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name=N'IX_off_page_quality_score_history_backlink_changed'
          AND object_id=OBJECT_ID(N'dbo.off_page_quality_score_history')
    )
        CREATE INDEX IX_off_page_quality_score_history_backlink_changed
        ON dbo.off_page_quality_score_history(backlink_id,changed_at DESC)
        INCLUDE(quality_score_id,event_type,previous_score,current_score,scoring_version);

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE name=N'IX_off_page_quality_score_history_org_website'
          AND object_id=OBJECT_ID(N'dbo.off_page_quality_score_history')
    )
        CREATE INDEX IX_off_page_quality_score_history_org_website
        ON dbo.off_page_quality_score_history(organization_id,website_id,changed_at DESC)
        INCLUDE(backlink_id,event_type,current_score,current_grade);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/*
    APPLICATION / SCORING ENGINE REQUIREMENTS

    1. Validate organization_id and website_id against dbo.websites and ensure
       the referenced backlink belongs to the same website and organization.
    2. Use only verified/eligible DG-OFF-003 backlink evidence according to the
       approved scoring policy. Do not silently score unverified candidates as
       active backlinks.
    3. Seed system quality rules through a versioned migration/seed process.
       Do not hardcode scoring weights independently in multiple code locations.
    4. Rule changes must be versioned. Do not overwrite a rule definition that
       was used for an earlier score; create a new version or effective rule set.
    5. Keep unavailable dimensions NULL and expose unavailable evidence and
       confidence. Do not convert missing metrics into zero or a negative score.
    6. Define and document how the overall score is normalized when some rules
       are unavailable or not applicable. Store evaluated/unavailable counts.
    7. Store the per-rule result, applied weight, evidence references and
       explanation in score_breakdown_json/evidence_json.
    8. Treat spam_risk_score as risk (higher means more risk) and document how
       it contributes to the final score; do not accidentally reward higher risk.
    9. Update the current score and insert a history row in the same transaction.
       History rows must be append-only in normal application flows.
   10. Reuse existing worker/scheduler for batch scoring and reassessment.
   11. Do not claim that a score guarantees ranking gains or publisher quality.
   12. Do not store full HTML, secrets or unnecessary personal data in score JSON.
*/
