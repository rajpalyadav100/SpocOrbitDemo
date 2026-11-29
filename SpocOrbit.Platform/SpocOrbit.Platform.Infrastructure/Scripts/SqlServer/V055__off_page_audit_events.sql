/*
 V055 - DG-OFF-001 (BE-OFF-001): Off-Page SEO configuration audit trail.

 Reuse: dbo.websites, dbo.off_page_website_settings (V054). No generic audit table exists in this repository (only per-module trails),
 so Off-Page SEO gets its own append-only event table, mirroring dbo.cms_audit_events. The repository exposes no change or removal operation.
 Adds:
   1. dbo.off_page_website_settings.updated_by  nullable actor of the last settings change (null for rows written before this script).
   2. dbo.off_page_audit_events                 settings_created / settings_updated / module_enabled / module_disabled.
                                                changed_fields holds field NAMES only (never values), so no business text or PII is audited.
 Nothing existing is altered beyond the additive nullable column. Single batch, no GO; safe to re-run.
 Rollback (manual, not run by the forward-only migrator): DROP TABLE dbo.off_page_audit_events; ALTER TABLE dbo.off_page_website_settings DROP COLUMN updated_by;
*/

SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.off_page_website_settings', N'updated_by') IS NULL
    ALTER TABLE dbo.off_page_website_settings ADD updated_by UNIQUEIDENTIFIER NULL;

IF OBJECT_ID(N'dbo.off_page_audit_events', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_audit_events
    (
        id               UNIQUEIDENTIFIER  NOT NULL CONSTRAINT DF_off_page_audit_events_id DEFAULT NEWSEQUENTIALID(),
        organization_id  UNIQUEIDENTIFIER  NOT NULL,
        website_id       UNIQUEIDENTIFIER  NOT NULL,
        actor_user_id    UNIQUEIDENTIFIER  NULL,
        event_type       NVARCHAR(40)      NOT NULL,
        changed_fields   NVARCHAR(200)     NULL,
        created_at       DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_audit_events_created DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT PK_off_page_audit_events PRIMARY KEY CLUSTERED (id),
        -- Single cascade path (website only); organization consistency is enforced by the application through the website lookup.
        CONSTRAINT FK_off_page_audit_events_websites FOREIGN KEY (website_id) REFERENCES dbo.websites (id) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_off_page_audit_events_org_website' AND object_id = OBJECT_ID(N'dbo.off_page_audit_events'))
    CREATE INDEX IX_off_page_audit_events_org_website ON dbo.off_page_audit_events (organization_id, website_id, created_at DESC);
