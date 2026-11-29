/*
DG-OFF-012 — SEO-to-Lead Intelligence and ROI
Database: Microsoft SQL Server
Schema: dbo
Architecture: Existing SpocOrbit MVC monolith

Tables:
  1. dbo.off_page_campaign_costs
  2. dbo.off_page_attribution_events
  3. dbo.off_page_roi_snapshots

Design principles:
- Reuse existing dbo.websites, organization/user, campaign, prospect, lead/CRM,
  analytics, billing, audit, notification and reporting infrastructure.
- These tables store campaign cost records, attribution evidence/events and
  calculated ROI snapshots. They do not replace the source systems.
- Confirm deployed PK/FK names and data types before enabling optional FKs.
- Never infer revenue, lead attribution or ROI when source evidence is unavailable.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

/* ============================================================
   1. CAMPAIGN COSTS
   ============================================================ */
IF OBJECT_ID(N'dbo.off_page_campaign_costs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_campaign_costs
    (
        id                    UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_campaign_costs PRIMARY KEY
            CONSTRAINT DF_off_page_campaign_costs_id DEFAULT NEWSEQUENTIALID(),

        organization_id       UNIQUEIDENTIFIER NOT NULL,
        website_id            UNIQUEIDENTIFIER NOT NULL,
        campaign_id           UNIQUEIDENTIFIER NOT NULL,
        campaign_item_id      UNIQUEIDENTIFIER NULL,

        cost_type             NVARCHAR(40) NOT NULL,
        cost_status           NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_campaign_costs_status DEFAULT N'Estimated',

        description           NVARCHAR(1000) NOT NULL,
        vendor_name           NVARCHAR(250) NULL,
        reference_number      NVARCHAR(150) NULL,

        amount                DECIMAL(19,4) NOT NULL,
        currency_code         CHAR(3) NOT NULL,

        incurred_at           DATETIMEOFFSET(0) NULL,
        due_at                DATETIMEOFFSET(0) NULL,
        paid_at               DATETIMEOFFSET(0) NULL,

        is_recurring          BIT NOT NULL
            CONSTRAINT DF_off_page_campaign_costs_recurring DEFAULT (0),
        recurrence_rule       NVARCHAR(500) NULL,

        source_type           NVARCHAR(40) NOT NULL
            CONSTRAINT DF_off_page_campaign_costs_source DEFAULT N'Manual',
        source_reference_id   UNIQUEIDENTIFIER NULL,
        evidence_url          NVARCHAR(2048) NULL,
        notes                 NVARCHAR(2000) NULL,
        metadata_json         NVARCHAR(MAX) NULL,

        recorded_by_user_id   UNIQUEIDENTIFIER NULL,
        approved_by_user_id   UNIQUEIDENTIFIER NULL,
        approved_at           DATETIMEOFFSET(0) NULL,

        created_at            DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_costs_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at            DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_costs_updated DEFAULT SYSDATETIMEOFFSET(),

        row_version           ROWVERSION NOT NULL,

        CONSTRAINT FK_off_page_campaign_costs_website
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT CK_off_page_campaign_costs_type
            CHECK (cost_type IN
            (
                N'ContentCreation',
                N'Outreach',
                N'Placement',
                N'Partnership',
                N'Tool',
                N'Agency',
                N'Freelancer',
                N'Travel',
                N'Other'
            )),

        CONSTRAINT CK_off_page_campaign_costs_status
            CHECK (cost_status IN
            (
                N'Estimated',
                N'PendingApproval',
                N'Approved',
                N'Committed',
                N'Invoiced',
                N'Paid',
                N'Cancelled',
                N'Rejected'
            )),

        CONSTRAINT CK_off_page_campaign_costs_source
            CHECK (source_type IN
            (
                N'Manual',
                N'Campaign',
                N'Invoice',
                N'Billing',
                N'Integration',
                N'Other'
            )),

        CONSTRAINT CK_off_page_campaign_costs_amount
            CHECK (amount >= 0),

        CONSTRAINT CK_off_page_campaign_costs_currency
            CHECK (currency_code LIKE '[A-Z][A-Z][A-Z]'),

        CONSTRAINT CK_off_page_campaign_costs_metadata
            CHECK (metadata_json IS NULL OR ISJSON(metadata_json) = 1),

        CONSTRAINT CK_off_page_campaign_costs_approval
            CHECK
            (
                (approved_at IS NULL AND approved_by_user_id IS NULL)
                OR
                (approved_at IS NOT NULL AND approved_by_user_id IS NOT NULL)
            )
    );
END;

/* ============================================================
   2. ATTRIBUTION EVENTS
   ============================================================ */
IF OBJECT_ID(N'dbo.off_page_attribution_events', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_attribution_events
    (
        id                    UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_attribution_events PRIMARY KEY
            CONSTRAINT DF_off_page_attribution_events_id DEFAULT NEWSEQUENTIALID(),

        organization_id       UNIQUEIDENTIFIER NOT NULL,
        website_id            UNIQUEIDENTIFIER NOT NULL,

        campaign_id           UNIQUEIDENTIFIER NULL,
        campaign_item_id      UNIQUEIDENTIFIER NULL,
        prospect_id           UNIQUEIDENTIFIER NULL,
        backlink_id           UNIQUEIDENTIFIER NULL,

        -- External CRM/analytics/lead IDs remain references, not duplicate records.
        external_lead_id      NVARCHAR(200) NULL,
        external_contact_id   NVARCHAR(200) NULL,
        external_session_id   NVARCHAR(200) NULL,

        event_type            NVARCHAR(40) NOT NULL,
        attribution_status    NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_attribution_events_status DEFAULT N'Observed',
        attribution_model     NVARCHAR(40) NOT NULL
            CONSTRAINT DF_off_page_attribution_events_model DEFAULT N'LastTouch',

        event_occurred_at     DATETIMEOFFSET(0) NOT NULL,
        event_recorded_at     DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_attribution_events_recorded DEFAULT SYSDATETIMEOFFSET(),

        source_channel        NVARCHAR(40) NOT NULL
            CONSTRAINT DF_off_page_attribution_events_channel DEFAULT N'Referral',
        referrer_url          NVARCHAR(2048) NULL,
        landing_url           NVARCHAR(2048) NULL,
        utm_source            NVARCHAR(250) NULL,
        utm_medium            NVARCHAR(250) NULL,
        utm_campaign          NVARCHAR(250) NULL,
        click_id              NVARCHAR(250) NULL,

        -- Monetary value is optional and only populated when supplied by a
        -- trusted analytics/CRM/revenue source with a known currency.
        conversion_value      DECIMAL(19,4) NULL,
        currency_code         CHAR(3) NULL,

        attribution_weight    DECIMAL(9,6) NULL,
        attribution_evidence  NVARCHAR(MAX) NULL,
        source_system         NVARCHAR(100) NULL,
        source_event_id       NVARCHAR(200) NULL,
        idempotency_key       NVARCHAR(250) NOT NULL,

        metadata_json         NVARCHAR(MAX) NULL,
        created_at            DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_attribution_events_created DEFAULT SYSDATETIMEOFFSET(),

        CONSTRAINT FK_off_page_attribution_events_website
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT CK_off_page_attribution_events_type
            CHECK (event_type IN
            (
                N'ReferralVisit',
                N'LeadCreated',
                N'QualifiedLead',
                N'OpportunityCreated',
                N'CustomerConverted',
                N'RevenueRecorded',
                N'Other'
            )),

        CONSTRAINT CK_off_page_attribution_events_status
            CHECK (attribution_status IN
            (
                N'Observed',
                N'Attributed',
                N'Assisted',
                N'Unattributed',
                N'Rejected'
            )),

        CONSTRAINT CK_off_page_attribution_events_model
            CHECK (attribution_model IN
            (
                N'FirstTouch',
                N'LastTouch',
                N'Linear',
                N'TimeDecay',
                N'PositionBased',
                N'RuleBased',
                N'External',
                N'Unassigned'
            )),

        CONSTRAINT CK_off_page_attribution_events_channel
            CHECK (source_channel IN
            (
                N'Referral',
                N'OrganicSearch',
                N'Direct',
                N'Social',
                N'Email',
                N'Paid',
                N'Other',
                N'Unknown'
            )),

        CONSTRAINT CK_off_page_attribution_events_value
            CHECK (conversion_value IS NULL OR conversion_value >= 0),

        CONSTRAINT CK_off_page_attribution_events_currency
            CHECK
            (
                currency_code IS NULL
                OR currency_code LIKE '[A-Z][A-Z][A-Z]'
            ),

        CONSTRAINT CK_off_page_attribution_events_weight
            CHECK
            (
                attribution_weight IS NULL
                OR (attribution_weight >= 0 AND attribution_weight <= 1)
            ),

        CONSTRAINT CK_off_page_attribution_events_evidence
            CHECK (attribution_evidence IS NULL OR ISJSON(attribution_evidence) = 1),

        CONSTRAINT CK_off_page_attribution_events_metadata
            CHECK (metadata_json IS NULL OR ISJSON(metadata_json) = 1)
    );
END;

/* ============================================================
   3. ROI SNAPSHOTS
   ============================================================ */
IF OBJECT_ID(N'dbo.off_page_roi_snapshots', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_roi_snapshots
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_roi_snapshots PRIMARY KEY
            CONSTRAINT DF_off_page_roi_snapshots_id DEFAULT NEWSEQUENTIALID(),

        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,
        campaign_id              UNIQUEIDENTIFIER NULL,

        period_type              NVARCHAR(20) NOT NULL,
        period_start             DATE NOT NULL,
        period_end               DATE NOT NULL,
        snapshot_at              DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_roi_snapshots_snapshot DEFAULT SYSDATETIMEOFFSET(),

        currency_code            CHAR(3) NULL,

        total_estimated_cost     DECIMAL(19,4) NULL,
        total_approved_cost      DECIMAL(19,4) NULL,
        total_committed_cost     DECIMAL(19,4) NULL,
        total_actual_cost        DECIMAL(19,4) NULL,

        attributed_revenue       DECIMAL(19,4) NULL,
        attributed_leads          INT NULL,
        qualified_leads           INT NULL,
        conversions               INT NULL,

        verified_backlinks        INT NULL,
        confirmed_publications    INT NULL,
        referral_visits           BIGINT NULL,

        roi_percentage            DECIMAL(19,6) NULL,
        cost_per_lead             DECIMAL(19,4) NULL,
        cost_per_qualified_lead   DECIMAL(19,4) NULL,
        cost_per_conversion       DECIMAL(19,4) NULL,

        attribution_model         NVARCHAR(40) NULL,
        calculation_status        NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_roi_snapshots_status DEFAULT N'Complete',
        unavailable_metrics_json  NVARCHAR(MAX) NULL,
        calculation_inputs_json   NVARCHAR(MAX) NULL,
        calculation_version       NVARCHAR(50) NOT NULL,

        created_at                DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_roi_snapshots_created DEFAULT SYSDATETIMEOFFSET(),

        CONSTRAINT FK_off_page_roi_snapshots_website
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT CK_off_page_roi_snapshots_period_type
            CHECK (period_type IN (N'Daily', N'Weekly', N'Monthly', N'Quarterly', N'Custom')),

        CONSTRAINT CK_off_page_roi_snapshots_period
            CHECK (period_end >= period_start),

        CONSTRAINT CK_off_page_roi_snapshots_status
            CHECK (calculation_status IN
            (
                N'Complete',
                N'Partial',
                N'InsufficientData',
                N'Failed'
            )),

        CONSTRAINT CK_off_page_roi_snapshots_nonnegative_counts
            CHECK
            (
                (attributed_leads IS NULL OR attributed_leads >= 0)
                AND (qualified_leads IS NULL OR qualified_leads >= 0)
                AND (conversions IS NULL OR conversions >= 0)
                AND (verified_backlinks IS NULL OR verified_backlinks >= 0)
                AND (confirmed_publications IS NULL OR confirmed_publications >= 0)
                AND (referral_visits IS NULL OR referral_visits >= 0)
            ),

        CONSTRAINT CK_off_page_roi_snapshots_money
            CHECK
            (
                (total_estimated_cost IS NULL OR total_estimated_cost >= 0)
                AND (total_approved_cost IS NULL OR total_approved_cost >= 0)
                AND (total_committed_cost IS NULL OR total_committed_cost >= 0)
                AND (total_actual_cost IS NULL OR total_actual_cost >= 0)
                AND (attributed_revenue IS NULL OR attributed_revenue >= 0)
                AND (cost_per_lead IS NULL OR cost_per_lead >= 0)
                AND (cost_per_qualified_lead IS NULL OR cost_per_qualified_lead >= 0)
                AND (cost_per_conversion IS NULL OR cost_per_conversion >= 0)
            ),

        CONSTRAINT CK_off_page_roi_snapshots_currency
            CHECK
            (
                currency_code IS NULL
                OR currency_code LIKE '[A-Z][A-Z][A-Z]'
            ),

        CONSTRAINT CK_off_page_roi_snapshots_unavailable_json
            CHECK
            (
                unavailable_metrics_json IS NULL
                OR ISJSON(unavailable_metrics_json) = 1
            ),

        CONSTRAINT CK_off_page_roi_snapshots_inputs_json
            CHECK
            (
                calculation_inputs_json IS NULL
                OR ISJSON(calculation_inputs_json) = 1
            )
    );
END;

/* ============================================================
   INDEXES
   ============================================================ */

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_campaign_costs_campaign_status_date'
      AND object_id = OBJECT_ID(N'dbo.off_page_campaign_costs')
)
    CREATE INDEX IX_off_page_campaign_costs_campaign_status_date
        ON dbo.off_page_campaign_costs
        (organization_id, website_id, campaign_id, cost_status, incurred_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_campaign_costs_item'
      AND object_id = OBJECT_ID(N'dbo.off_page_campaign_costs')
)
    CREATE INDEX IX_off_page_campaign_costs_item
        ON dbo.off_page_campaign_costs (campaign_item_id, incurred_at DESC)
        WHERE campaign_item_id IS NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_attribution_events_website_time'
      AND object_id = OBJECT_ID(N'dbo.off_page_attribution_events')
)
    CREATE INDEX IX_off_page_attribution_events_website_time
        ON dbo.off_page_attribution_events
        (organization_id, website_id, event_occurred_at DESC, event_type);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_attribution_events_campaign'
      AND object_id = OBJECT_ID(N'dbo.off_page_attribution_events')
)
    CREATE INDEX IX_off_page_attribution_events_campaign
        ON dbo.off_page_attribution_events
        (campaign_id, event_occurred_at DESC)
        WHERE campaign_id IS NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_off_page_attribution_events_idempotency'
      AND object_id = OBJECT_ID(N'dbo.off_page_attribution_events')
)
    CREATE UNIQUE INDEX UX_off_page_attribution_events_idempotency
        ON dbo.off_page_attribution_events
        (organization_id, website_id, idempotency_key);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_attribution_events_lead'
      AND object_id = OBJECT_ID(N'dbo.off_page_attribution_events')
)
    CREATE INDEX IX_off_page_attribution_events_lead
        ON dbo.off_page_attribution_events
        (external_lead_id, event_occurred_at DESC)
        WHERE external_lead_id IS NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_roi_snapshots_website_period'
      AND object_id = OBJECT_ID(N'dbo.off_page_roi_snapshots')
)
    CREATE INDEX IX_off_page_roi_snapshots_website_period
        ON dbo.off_page_roi_snapshots
        (organization_id, website_id, period_type, period_start DESC, snapshot_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_roi_snapshots_campaign_period'
      AND object_id = OBJECT_ID(N'dbo.off_page_roi_snapshots')
)
    CREATE INDEX IX_off_page_roi_snapshots_campaign_period
        ON dbo.off_page_roi_snapshots
        (campaign_id, period_start DESC, snapshot_at DESC)
        WHERE campaign_id IS NOT NULL;

COMMIT TRANSACTION;
GO

/*
INTEGRATION / IMPLEMENTATION NOTES

1. Verify dbo.websites(id) is the deployed UNIQUEIDENTIFIER primary key.
2. Verify DG-OFF-010 deployed campaign/item PK names and types before adding
   FKs for campaign_id and campaign_item_id.
3. Verify DG-OFF-008 prospect IDs, DG-OFF-003 backlink IDs, and connected CRM/
   analytics lead identifiers before adding optional FKs. External IDs remain
   strings unless a local FK target is confirmed.
4. All three tables carry organization_id and website_id for tenant scoping.
   Service layer must validate that referenced campaign/item/backlink/lead
   belongs to the same organization and website.
5. Cost records distinguish Estimated, Approved, Committed, Invoiced and Paid.
   Do not treat an estimate as actual spend. Paid placement/partnership cost
   must be linked to the appropriate DG-OFF-010 approval before commitment.
6. Attribution events are evidence records. A referral visit is not a lead;
   a lead is not a qualified lead; a conversion is not revenue unless the
   source system confirms it.
7. Use idempotency_key to prevent duplicate ingestion of analytics/CRM events.
8. ROI snapshots are derived, versioned aggregates. Rebuild them from source
   cost and attribution records; do not treat snapshots as source-of-truth.
9. ROI formula must be documented by the service. Common ROI formula:
      ((attributed_revenue - eligible_cost) / eligible_cost) * 100
   Only calculate when both revenue and eligible cost are known and eligible
   cost is greater than zero. Otherwise leave ROI NULL and explain the
   unavailable metric in unavailable_metrics_json.
10. Currency must be normalized before aggregation. Never add amounts across
    different currencies without a documented exchange-rate source, rate and
    conversion timestamp. Do not invent exchange rates.
11. Do not store analytics credentials, access tokens or personal sensitive
    data in metadata/evidence JSON.
12. Apply using the existing EF Core migration/deployment process after schema
    and FK reconciliation. This script has not been executed.
*/
