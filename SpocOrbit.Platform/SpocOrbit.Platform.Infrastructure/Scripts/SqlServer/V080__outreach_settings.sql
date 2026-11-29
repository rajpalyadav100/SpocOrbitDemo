/*
 BE-OFF-008 (DG-OFF-008) V080 - per-website Outreach CRM settings.
 Forward-only, additive and idempotent. One row per website (created with defaults on first read, like off_page_roi_settings); row_version is the ETag for optimistic concurrency.

 These are stored preferences. None of them sends anything: ai_draft_generation, auto_schedule_follow_ups and track_replies only record what the organization wants
 once those features exist, and default_from_email is not applied to any provider until a sender identity exists (the platform sender has a fixed From address).
*/
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.off_page_outreach_settings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_outreach_settings (
        id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_offpage_outreach_settings_id DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL,
        default_from_email NVARCHAR(320) NULL,
        daily_send_limit INT NOT NULL CONSTRAINT DF_offpage_outreach_settings_limit DEFAULT 50,
        ai_draft_generation BIT NOT NULL CONSTRAINT DF_offpage_outreach_settings_ai DEFAULT 0,
        auto_schedule_follow_ups BIT NOT NULL CONSTRAINT DF_offpage_outreach_settings_auto DEFAULT 0,
        track_replies BIT NOT NULL CONSTRAINT DF_offpage_outreach_settings_track DEFAULT 0,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_outreach_settings_created DEFAULT SYSDATETIMEOFFSET(),
        updated_by UNIQUEIDENTIFIER NULL,
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_outreach_settings_updated DEFAULT SYSDATETIMEOFFSET(),
        row_version ROWVERSION NOT NULL,
        CONSTRAINT PK_off_page_outreach_settings PRIMARY KEY CLUSTERED (id),
        CONSTRAINT UQ_offpage_outreach_settings_website UNIQUE (website_id),
        CONSTRAINT FK_offpage_outreach_settings_website FOREIGN KEY (website_id) REFERENCES dbo.websites (id),
        CONSTRAINT CK_offpage_outreach_settings_limit CHECK (daily_send_limit BETWEEN 1 AND 1000)
    );
END;
