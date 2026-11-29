/*
 BE-OFF-008 (DG-OFF-008) V079 - prospect follow-ups.
 Forward-only, additive and idempotent. The story required an approved table when no task/scheduler entity exists; none does, so this is the one new table
 (approved by the product owner for BE-OFF-008). It records and schedules follow-ups only: nothing here sends mail.

 - Statuses are the story's set; the application currently uses planned, completed, cancelled and blocked.
 - One open (planned) follow-up per prospect (filtered unique index).
 - Tenant integrity: composite FKs to off_page_prospects / off_page_prospect_contacts (id, organization_id, website_id). That the contact belongs to the same
   prospect is enforced by the service.
*/
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.off_page_follow_ups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_follow_ups (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_offpage_followups_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        prospect_id UNIQUEIDENTIFIER NOT NULL,
        contact_id UNIQUEIDENTIFIER NULL,
        reason NVARCHAR(30) NOT NULL CONSTRAINT DF_offpage_followups_reason DEFAULT N'manual',
        due_at DATETIMEOFFSET(7) NOT NULL,
        time_zone NVARCHAR(64) NULL,
        owner_user_id UNIQUEIDENTIFIER NULL,
        status NVARCHAR(20) NOT NULL CONSTRAINT DF_offpage_followups_status DEFAULT N'planned',
        note NVARCHAR(1000) NULL,
        completed_at DATETIMEOFFSET(7) NULL,
        cancelled_at DATETIMEOFFSET(7) NULL,
        created_by UNIQUEIDENTIFIER NULL,
        updated_by UNIQUEIDENTIFIER NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_followups_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_followups_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT PK_off_page_follow_ups PRIMARY KEY CLUSTERED (id),
        CONSTRAINT FK_offpage_followups_prospect FOREIGN KEY (prospect_id, organization_id, website_id)
            REFERENCES dbo.off_page_prospects (id, organization_id, website_id),
        CONSTRAINT FK_offpage_followups_contact FOREIGN KEY (contact_id, organization_id, website_id)
            REFERENCES dbo.off_page_prospect_contacts (id, organization_id, website_id),
        CONSTRAINT CK_offpage_followups_status CHECK (status IN
            (N'planned', N'due', N'queued', N'sent', N'cancelled', N'skipped', N'blocked', N'failed', N'completed')),
        CONSTRAINT CK_offpage_followups_reason CHECK (reason IN (N'manual', N'no_reply', N'check_in', N'other'))
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_follow_ups') AND name = N'UX_offpage_followups_open')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_follow_ups WHERE status = N'planned' GROUP BY prospect_id HAVING COUNT(*) > 1)
    CREATE UNIQUE INDEX UX_offpage_followups_open ON dbo.off_page_follow_ups (prospect_id) WHERE status = N'planned';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_follow_ups') AND name = N'IX_offpage_followups_scope')
    CREATE INDEX IX_offpage_followups_scope ON dbo.off_page_follow_ups (organization_id, website_id, status, due_at) INCLUDE (prospect_id, contact_id);
