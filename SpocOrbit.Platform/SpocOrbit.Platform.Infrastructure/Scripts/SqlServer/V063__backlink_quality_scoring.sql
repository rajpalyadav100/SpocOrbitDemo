/*
 V063 - DG-OFF-005 (BE-OFF-005): Backlink Quality Scoring Engine - additions and seed on top of V062.

 Reuse: V062 (dbo.off_page_quality_rules, dbo.off_page_quality_scores, dbo.off_page_quality_score_history) is the approved schema and is NOT edited. Its column names
 and CHECK vocabularies are used as they are:
   scores.scoring_status  completed | partial | not_scored   (the engine's "scored" is persisted as "completed")
   scores.scoring_version INT = algorithm generation (1); the rule-set fingerprint is stored in the added rule_set_version column.
   rules.scoring_method   generic type (classification | threshold | weighted | custom); the evaluator name lives in configuration_json -> "evaluator".
   rules.rule_category    the V062 list (outbound-pattern rules use "other").
 This script only ADDS: nullable columns, the scoring work queue table, indexes and the seeded v1 system rules. Safe to re-run; single batch, no GO, no explicit
 transaction (the migrator wraps the script). Index/FK DDL that touches columns added here goes through dynamic SQL so it compiles after they exist.
 Adds:
   dbo.off_page_quality_scores         rule_set_version, algorithm_version (nullable).
   dbo.off_page_quality_score_history  run_id, rule_set_version, algorithm_version (nullable).
   dbo.off_page_quality_runs           scoring work queue (lease, idempotency key, counters); one queued/running run per website prevents duplicate concurrent scoring.
   unique rule versions per scope; seeded system rule set v1 (the only place rule weights are defined; quality weights sum to 100, spam_risk is a risk multiplier with weight 0).
 Rollback (manual, not run by the forward-only migrator): drop the added indexes, the FK FK_off_page_quality_history_runs, dbo.off_page_quality_runs and the added
 columns; delete the seeded system rows (organization_id IS NULL, rule_version = 1).
*/

SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.off_page_quality_scores', N'rule_set_version') IS NULL
    ALTER TABLE dbo.off_page_quality_scores ADD rule_set_version NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.off_page_quality_scores', N'algorithm_version') IS NULL
    ALTER TABLE dbo.off_page_quality_scores ADD algorithm_version NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.off_page_quality_score_history', N'run_id') IS NULL
    ALTER TABLE dbo.off_page_quality_score_history ADD run_id UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.off_page_quality_score_history', N'rule_set_version') IS NULL
    ALTER TABLE dbo.off_page_quality_score_history ADD rule_set_version NVARCHAR(40) NULL;

IF COL_LENGTH(N'dbo.off_page_quality_score_history', N'algorithm_version') IS NULL
    ALTER TABLE dbo.off_page_quality_score_history ADD algorithm_version NVARCHAR(40) NULL;

IF OBJECT_ID(N'dbo.off_page_quality_runs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_quality_runs
    (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_quality_runs_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        trigger_type NVARCHAR(20) NOT NULL,
        status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_quality_runs_status DEFAULT (N'queued'),
        backlink_ids_json NVARCHAR(MAX) NULL,
        idempotency_key NVARCHAR(100) NULL,
        requested_by UNIQUEIDENTIFIER NULL,
        correlation_id NVARCHAR(100) NULL,
        attempt INT NOT NULL CONSTRAINT DF_off_page_quality_runs_attempt DEFAULT (0),
        claimed_at DATETIMEOFFSET(7) NULL,
        heartbeat_at DATETIMEOFFSET(7) NULL,
        started_at DATETIMEOFFSET(7) NULL,
        completed_at DATETIMEOFFSET(7) NULL,
        total_count INT NOT NULL CONSTRAINT DF_off_page_quality_runs_total DEFAULT (0),
        processed_count INT NOT NULL CONSTRAINT DF_off_page_quality_runs_processed DEFAULT (0),
        scored_count INT NOT NULL CONSTRAINT DF_off_page_quality_runs_scored DEFAULT (0),
        partial_count INT NOT NULL CONSTRAINT DF_off_page_quality_runs_partial DEFAULT (0),
        not_scored_count INT NOT NULL CONSTRAINT DF_off_page_quality_runs_not_scored DEFAULT (0),
        failed_count INT NOT NULL CONSTRAINT DF_off_page_quality_runs_failed DEFAULT (0),
        error_message NVARCHAR(2000) NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_quality_runs_created_at DEFAULT (SYSDATETIMEOFFSET()),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_quality_runs_updated_at DEFAULT (SYSDATETIMEOFFSET()),

        CONSTRAINT PK_off_page_quality_runs PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_off_page_quality_runs_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT CK_off_page_quality_runs_trigger CHECK (trigger_type IN (N'initial', N'batch', N'manual', N'scheduled', N'evidence', N'rule_change')),
        CONSTRAINT CK_off_page_quality_runs_status CHECK (status IN (N'queued', N'running', N'completed', N'partially_completed', N'failed')),
        CONSTRAINT CK_off_page_quality_runs_ids_json CHECK (backlink_ids_json IS NULL OR ISJSON(backlink_ids_json) = 1)
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_quality_history_runs')
    EXEC (N'ALTER TABLE dbo.off_page_quality_score_history ADD CONSTRAINT FK_off_page_quality_history_runs
            FOREIGN KEY (run_id) REFERENCES dbo.off_page_quality_runs (id)');

-- ---- indexes ----

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_quality_rules_system' AND object_id = OBJECT_ID(N'dbo.off_page_quality_rules'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_quality_rules_system ON dbo.off_page_quality_rules (rule_code, rule_version) WHERE organization_id IS NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_quality_rules_org' AND object_id = OBJECT_ID(N'dbo.off_page_quality_rules'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_quality_rules_org ON dbo.off_page_quality_rules (organization_id, rule_code, rule_version) WHERE organization_id IS NOT NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_quality_runs_active' AND object_id = OBJECT_ID(N'dbo.off_page_quality_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_quality_runs_active ON dbo.off_page_quality_runs (website_id) WHERE status IN (N''queued'', N''running'')');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_quality_runs_idempotency' AND object_id = OBJECT_ID(N'dbo.off_page_quality_runs'))
    EXEC (N'CREATE UNIQUE NONCLUSTERED INDEX UX_off_page_quality_runs_idempotency ON dbo.off_page_quality_runs (website_id, idempotency_key) WHERE idempotency_key IS NOT NULL');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_quality_runs_claim' AND object_id = OBJECT_ID(N'dbo.off_page_quality_runs'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_quality_runs_claim ON dbo.off_page_quality_runs (status, created_at) INCLUDE (heartbeat_at)');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_quality_scores_reassess' AND object_id = OBJECT_ID(N'dbo.off_page_quality_scores'))
    EXEC (N'CREATE NONCLUSTERED INDEX IX_off_page_quality_scores_reassess ON dbo.off_page_quality_scores (next_reassessment_at) INCLUDE (website_id, backlink_id, scored_at)');

-- ---- seed: system rule set v1 ----

DECLARE @from DATETIMEOFFSET(7) = '2026-01-01T00:00:00+00:00';

MERGE dbo.off_page_quality_rules WITH (HOLDLOCK) AS t
USING (VALUES
    (N'link_attributes', N'Link attributes', N'Follow, nofollow, sponsored and UGC semantics of the link.', N'link_attributes', N'classification', CAST(10 AS DECIMAL(7,4)), CAST(1 AS BIT),
        N'{"evaluator":"link_type","scores":{"dofollow":100,"mixed":75,"nofollow":55,"ugc":35,"sponsored":30}}'),
    (N'editorial_placement', N'Editorial placement', N'Contextual placement versus boilerplate, footer, sidebar, navigation or user-generated placement.', N'editorial', N'classification', CAST(20 AS DECIMAL(7,4)), CAST(1 AS BIT),
        N'{"evaluator":"placement","scores":{"content":100,"author_bio":75,"image":70,"other":50,"directory":35,"sidebar":30,"navigation":25,"footer":15,"comment":10}}'),
    (N'source_http_status', N'Source page availability', N'HTTP status of the referring page; temporary failures (5xx, 408, 429) stay unavailable and are never scored low.', N'technical', N'threshold', CAST(10 AS DECIMAL(7,4)), CAST(1 AS BIT),
        N'{"evaluator":"http_status","ok":100,"redirect":60,"gone":10,"clientError":30}'),
    (N'source_indexability', N'Source indexability and canonical', N'Robots directive and canonical behaviour of the referring page, where evidence exists.', N'technical', N'threshold', CAST(10 AS DECIMAL(7,4)), CAST(0 AS BIT),
        N'{"evaluator":"indexability","noindex":0,"canonicalMismatch":50,"ok":100}'),
    (N'anchor_quality', N'Anchor and referral suitability', N'Whether the anchor is descriptive enough to suit a real visitor.', N'referral_potential', N'classification', CAST(5 AS DECIMAL(7,4)), CAST(0 AS BIT),
        N'{"evaluator":"anchor_quality","empty":30,"image":60,"generic":40,"descriptive":90,"genericAnchors":["click here","here","read more","link","website","this","source"]}'),
    (N'outbound_pattern', N'Outbound link pattern', N'Outbound link volume of the referring page, when observed.', N'other', N'threshold', CAST(10 AS DECIMAL(7,4)), CAST(0 AS BIT),
        N'{"evaluator":"outbound_count","healthyMax":50,"highMax":150}'),
    (N'topical_relevance', N'Topical relevance', N'Relationship between the referring page topic, the target page topic and the website industry. Unavailable until topic evidence is stored.', N'relevance', N'custom', CAST(20 AS DECIMAL(7,4)), CAST(0 AS BIT),
        N'{"evaluator":"topic_signal"}'),
    (N'source_quality', N'Source quality signals', N'Evidence-based quality of the referring page or domain. Unavailable until such evidence is stored; no third-party authority score is used.', N'source_quality', N'custom', CAST(15 AS DECIMAL(7,4)), CAST(0 AS BIT),
        N'{"evaluator":"source_signals"}'),
    (N'spam_risk_signals', N'Spam and risk signals', N'Evidence-backed risk (higher means more risk); lowers the quality score by at most maxPenaltyPct and never raises it.', N'spam_risk', N'weighted', CAST(0 AS DECIMAL(7,4)), CAST(0 AS BIT),
        N'{"evaluator":"spam_signals","maxPenaltyPct":40,"maxOutbound":100,"outboundRisk":50,"outboundHighRisk":80,"noindexRisk":20}')
) AS s (rule_code, rule_name, description, rule_category, scoring_method, weight, is_required, configuration_json)
ON t.organization_id IS NULL AND t.rule_code = s.rule_code AND t.rule_version = 1
WHEN NOT MATCHED THEN
    INSERT (organization_id, rule_code, rule_name, description, rule_category, scoring_method, weight, is_required, configuration_json, rule_version, is_system_rule, is_enabled, effective_from)
    VALUES (NULL, s.rule_code, s.rule_name, s.description, s.rule_category, s.scoring_method, s.weight, s.is_required, s.configuration_json, 1, 1, 1, @from);
