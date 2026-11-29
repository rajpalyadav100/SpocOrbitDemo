/*
DG-OFF-010 — Campaign Management and Human Approval
Database: Microsoft SQL Server
Schema: dbo
Architecture: Existing SpocOrbit MVC monolith

IMPORTANT:
- Review this migration against the deployed database before execution.
- The script reuses dbo.websites where its expected PK is dbo.websites.id.
- Organization/user/role table names and some upstream module FK contracts were not supplied.
  Those IDs are retained as GUID references without guessed foreign keys.
- Optional cross-module IDs (opportunity, prospect, content asset) are not FK-constrained
  here because the deployed schemas and exact key names must be confirmed first.
- No new worker, scheduler, credential, email integration, audit or notification framework
  is introduced by this schema.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- ---------------------------------------------------------------------------
-- 1. Campaigns: top-level campaign definition and lifecycle
-- ---------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.off_page_campaigns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_campaigns
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_campaigns PRIMARY KEY
            CONSTRAINT DF_off_page_campaigns_id DEFAULT NEWSEQUENTIALID(),

        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,

        name                     NVARCHAR(200) NOT NULL,
        description              NVARCHAR(2000) NULL,
        campaign_type            NVARCHAR(50) NOT NULL,
        objective                NVARCHAR(1000) NULL,

        status                   NVARCHAR(30) NOT NULL
            CONSTRAINT DF_off_page_campaigns_status DEFAULT N'Draft',
        priority                 TINYINT NOT NULL
            CONSTRAINT DF_off_page_campaigns_priority DEFAULT (2),

        start_at                 DATETIMEOFFSET(0) NULL,
        end_at                   DATETIMEOFFSET(0) NULL,
        timezone_id              NVARCHAR(100) NULL,

        owner_user_id            UNIQUEIDENTIFIER NULL,
        created_by_user_id       UNIQUEIDENTIFIER NOT NULL,
        updated_by_user_id       UNIQUEIDENTIFIER NULL,

        settings_json            NVARCHAR(MAX) NULL,
        goals_json               NVARCHAR(MAX) NULL,

        submitted_at             DATETIMEOFFSET(0) NULL,
        approved_at              DATETIMEOFFSET(0) NULL,
        completed_at             DATETIMEOFFSET(0) NULL,
        cancelled_at             DATETIMEOFFSET(0) NULL,

        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaigns_created_at DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaigns_updated_at DEFAULT SYSDATETIMEOFFSET(),
        is_archived              BIT NOT NULL
            CONSTRAINT DF_off_page_campaigns_is_archived DEFAULT (0),

        row_version              ROWVERSION NOT NULL,

        CONSTRAINT FK_off_page_campaigns_websites
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT CK_off_page_campaigns_status
            CHECK (status IN
                (N'Draft', N'PendingApproval', N'Approved', N'Rejected',
                 N'Scheduled', N'Active', N'Paused', N'Completed',
                 N'Cancelled', N'Archived')),

        CONSTRAINT CK_off_page_campaigns_priority
            CHECK (priority BETWEEN 1 AND 4),

        CONSTRAINT CK_off_page_campaigns_dates
            CHECK (end_at IS NULL OR start_at IS NULL OR end_at >= start_at),

        CONSTRAINT CK_off_page_campaigns_settings_json
            CHECK (settings_json IS NULL OR ISJSON(settings_json) = 1),

        CONSTRAINT CK_off_page_campaigns_goals_json
            CHECK (goals_json IS NULL OR ISJSON(goals_json) = 1)
    );
END;

-- ---------------------------------------------------------------------------
-- 2. Campaign items: work units included in a campaign
--    An item may represent an opportunity, prospect, content asset or task.
--    Exactly which source reference is used depends on item_type.
-- ---------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.off_page_campaign_items', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_campaign_items
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_campaign_items PRIMARY KEY
            CONSTRAINT DF_off_page_campaign_items_id DEFAULT NEWSEQUENTIALID(),

        campaign_id              UNIQUEIDENTIFIER NOT NULL,
        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,

        item_type                NVARCHAR(40) NOT NULL,
        title                    NVARCHAR(300) NOT NULL,
        description              NVARCHAR(2000) NULL,

        opportunity_id           UNIQUEIDENTIFIER NULL, -- DG-OFF-007, FK to be added after schema verification
        prospect_id              UNIQUEIDENTIFIER NULL, -- DG-OFF-008, FK to be added after schema verification
        content_asset_id         UNIQUEIDENTIFIER NULL, -- DG-OFF-009, FK to be added after schema verification

        target_url               NVARCHAR(2048) NULL,
        assigned_to_user_id      UNIQUEIDENTIFIER NULL,

        status                   NVARCHAR(30) NOT NULL
            CONSTRAINT DF_off_page_campaign_items_status DEFAULT N'Pending',
        priority                 TINYINT NOT NULL
            CONSTRAINT DF_off_page_campaign_items_priority DEFAULT (2),
        sequence_no              INT NOT NULL
            CONSTRAINT DF_off_page_campaign_items_sequence DEFAULT (0),

        planned_start_at         DATETIMEOFFSET(0) NULL,
        due_at                   DATETIMEOFFSET(0) NULL,
        completed_at             DATETIMEOFFSET(0) NULL,

        result_type              NVARCHAR(50) NULL,
        result_reference         NVARCHAR(2048) NULL,
        outcome_notes            NVARCHAR(2000) NULL,
        metadata_json            NVARCHAR(MAX) NULL,

        created_by_user_id       UNIQUEIDENTIFIER NOT NULL,
        updated_by_user_id       UNIQUEIDENTIFIER NULL,
        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_items_created_at DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_items_updated_at DEFAULT SYSDATETIMEOFFSET(),

        row_version              ROWVERSION NOT NULL,

        CONSTRAINT FK_off_page_campaign_items_campaign
            FOREIGN KEY (campaign_id) REFERENCES dbo.off_page_campaigns(id)
            ON DELETE CASCADE,

        CONSTRAINT CK_off_page_campaign_items_type
            CHECK (item_type IN
                (N'Opportunity', N'ProspectOutreach', N'ContentAsset',
                 N'LinkPlacement', N'Partnership', N'DigitalPR', N'Other')),

        CONSTRAINT CK_off_page_campaign_items_status
            CHECK (status IN
                (N'Pending', N'Ready', N'InProgress', N'Blocked',
                 N'AwaitingApproval', N'Completed', N'Skipped',
                 N'Cancelled', N'Failed')),

        CONSTRAINT CK_off_page_campaign_items_priority
            CHECK (priority BETWEEN 1 AND 4),

        CONSTRAINT CK_off_page_campaign_items_metadata_json
            CHECK (metadata_json IS NULL OR ISJSON(metadata_json) = 1)
    );
END;

-- ---------------------------------------------------------------------------
-- 3. Campaign approvals: versioned human decisions and approval workflow
-- ---------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.off_page_campaign_approvals', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_campaign_approvals
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_campaign_approvals PRIMARY KEY
            CONSTRAINT DF_off_page_campaign_approvals_id DEFAULT NEWSEQUENTIALID(),

        campaign_id              UNIQUEIDENTIFIER NOT NULL,
        campaign_item_id         UNIQUEIDENTIFIER NULL,
        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,

        approval_type            NVARCHAR(40) NOT NULL,
        approval_sequence        INT NOT NULL
            CONSTRAINT DF_off_page_campaign_approvals_sequence DEFAULT (1),
        status                   NVARCHAR(30) NOT NULL
            CONSTRAINT DF_off_page_campaign_approvals_status DEFAULT N'Pending',

        submitted_by_user_id     UNIQUEIDENTIFIER NOT NULL,
        assigned_reviewer_id     UNIQUEIDENTIFIER NULL,
        decided_by_user_id       UNIQUEIDENTIFIER NULL,

        submitted_at             DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_approvals_submitted_at DEFAULT SYSDATETIMEOFFSET(),
        decision_at              DATETIMEOFFSET(0) NULL,
        decision_reason          NVARCHAR(2000) NULL,
        reviewer_comments        NVARCHAR(MAX) NULL,
        checklist_json           NVARCHAR(MAX) NULL,
        approved_snapshot_json   NVARCHAR(MAX) NULL,

        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_approvals_created_at DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_approvals_updated_at DEFAULT SYSDATETIMEOFFSET(),

        row_version              ROWVERSION NOT NULL,

        CONSTRAINT FK_off_page_campaign_approvals_campaign
            FOREIGN KEY (campaign_id) REFERENCES dbo.off_page_campaigns(id)
            ON DELETE CASCADE,

        CONSTRAINT FK_off_page_campaign_approvals_item
            FOREIGN KEY (campaign_item_id) REFERENCES dbo.off_page_campaign_items(id),

        CONSTRAINT CK_off_page_campaign_approvals_type
            CHECK (approval_type IN
                (N'CampaignLaunch', N'CampaignChange', N'CampaignItem',
                 N'Budget', N'Outreach', N'Content', N'Other')),

        CONSTRAINT CK_off_page_campaign_approvals_status
            CHECK (status IN
                (N'Pending', N'InReview', N'Approved', N'Rejected',
                 N'ChangesRequested', N'Withdrawn', N'Cancelled')),

        CONSTRAINT CK_off_page_campaign_approvals_sequence
            CHECK (approval_sequence >= 1),

        CONSTRAINT CK_off_page_campaign_approvals_checklist_json
            CHECK (checklist_json IS NULL OR ISJSON(checklist_json) = 1),

        CONSTRAINT CK_off_page_campaign_approvals_snapshot_json
            CHECK (approved_snapshot_json IS NULL OR ISJSON(approved_snapshot_json) = 1)
    );
END;

-- ---------------------------------------------------------------------------
-- 4. Campaign activities: append-oriented campaign and item timeline
-- ---------------------------------------------------------------------------
IF OBJECT_ID(N'dbo.off_page_campaign_activities', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_campaign_activities
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_campaign_activities PRIMARY KEY
            CONSTRAINT DF_off_page_campaign_activities_id DEFAULT NEWSEQUENTIALID(),

        campaign_id              UNIQUEIDENTIFIER NOT NULL,
        campaign_item_id         UNIQUEIDENTIFIER NULL,
        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,

        activity_type            NVARCHAR(60) NOT NULL,
        title                    NVARCHAR(300) NOT NULL,
        description              NVARCHAR(2000) NULL,
        details_json             NVARCHAR(MAX) NULL,

        actor_type               NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_campaign_activities_actor_type DEFAULT N'User',
        actor_user_id            UNIQUEIDENTIFIER NULL,
        source_type              NVARCHAR(30) NULL,
        source_reference         NVARCHAR(200) NULL,
        correlation_id           UNIQUEIDENTIFIER NULL,

        occurred_at              DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_activities_occurred_at DEFAULT SYSDATETIMEOFFSET(),
        recorded_at              DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_campaign_activities_recorded_at DEFAULT SYSDATETIMEOFFSET(),

        CONSTRAINT FK_off_page_campaign_activities_campaign
            FOREIGN KEY (campaign_id) REFERENCES dbo.off_page_campaigns(id)
            ON DELETE CASCADE,

        CONSTRAINT FK_off_page_campaign_activities_item
            FOREIGN KEY (campaign_item_id) REFERENCES dbo.off_page_campaign_items(id),

        CONSTRAINT CK_off_page_campaign_activities_actor_type
            CHECK (actor_type IN (N'User', N'System', N'AI', N'Integration', N'Worker')),

        CONSTRAINT CK_off_page_campaign_activities_details_json
            CHECK (details_json IS NULL OR ISJSON(details_json) = 1)
    );
END;

-- ---------------------------------------------------------------------------
-- Indexes
-- ---------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaigns_org_website_status' AND object_id = OBJECT_ID(N'dbo.off_page_campaigns'))
    CREATE INDEX IX_off_page_campaigns_org_website_status
        ON dbo.off_page_campaigns (organization_id, website_id, status, is_archived, updated_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaigns_owner' AND object_id = OBJECT_ID(N'dbo.off_page_campaigns'))
    CREATE INDEX IX_off_page_campaigns_owner
        ON dbo.off_page_campaigns (organization_id, owner_user_id, status, start_at);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_items_campaign_status' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_items'))
    CREATE INDEX IX_off_page_campaign_items_campaign_status
        ON dbo.off_page_campaign_items (campaign_id, status, sequence_no);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_items_org_website_due' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_items'))
    CREATE INDEX IX_off_page_campaign_items_org_website_due
        ON dbo.off_page_campaign_items (organization_id, website_id, due_at, status);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_items_opportunity' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_items'))
    CREATE INDEX IX_off_page_campaign_items_opportunity
        ON dbo.off_page_campaign_items (opportunity_id)
        WHERE opportunity_id IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_items_prospect' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_items'))
    CREATE INDEX IX_off_page_campaign_items_prospect
        ON dbo.off_page_campaign_items (prospect_id)
        WHERE prospect_id IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_items_content_asset' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_items'))
    CREATE INDEX IX_off_page_campaign_items_content_asset
        ON dbo.off_page_campaign_items (content_asset_id)
        WHERE content_asset_id IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_approvals_org_status_reviewer' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_approvals'))
    CREATE INDEX IX_off_page_campaign_approvals_org_status_reviewer
        ON dbo.off_page_campaign_approvals (organization_id, status, assigned_reviewer_id, submitted_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_approvals_campaign' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_approvals'))
    CREATE INDEX IX_off_page_campaign_approvals_campaign
        ON dbo.off_page_campaign_approvals (campaign_id, approval_sequence DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_activities_campaign_time' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_activities'))
    CREATE INDEX IX_off_page_campaign_activities_campaign_time
        ON dbo.off_page_campaign_activities (campaign_id, occurred_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_campaign_activities_item_time' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_activities'))
    CREATE INDEX IX_off_page_campaign_activities_item_time
        ON dbo.off_page_campaign_activities (campaign_item_id, occurred_at DESC)
        WHERE campaign_item_id IS NOT NULL;

COMMIT TRANSACTION;
GO

/*
POST-DEPLOYMENT INTEGRATION CHECKLIST
1. Verify dbo.websites(id) is UNIQUEIDENTIFIER and is the deployed PK.
2. Verify organization_id on campaign records always matches dbo.websites.organization_id.
   Enforce this in the service layer or add a verified composite FK if the existing
   dbo.websites key/index design supports it.
3. Confirm exact PK/table names for DG-OFF-007 opportunities, DG-OFF-008 prospects,
   DG-OFF-009 content assets and existing user tables before adding optional FKs.
4. Reuse existing audit, notification, scheduler, worker, email and credential services.
5. Enforce campaign/item/approval tenant and website consistency in every API.
6. Apply migrations through the application's standard deployment pipeline.
*/
