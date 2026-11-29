/*
 V075 - DG-OFF-011 (BE-OFF-011): Backlink Monitoring and Alerts - reconcile on top of V073 (V073 is NOT edited; V074 belongs to DG-OFF-012).

 Reuse: dbo.off_page_backlink_alerts (V073), dbo.off_page_backlinks (V058, id UNIQUEIDENTIFIER PK), dbo.off_page_backlink_monitoring/runs (V059: schedule and run records),
 notification_preferences/report_deliveries (delivery and history stay there), off_page_audit_events (lifecycle audit). Nothing here duplicates them.
 Adds (all additive, idempotent, single batch, no GO, no explicit transaction; dynamic SQL where a statement depends on objects created earlier):
   1. alert_type CHECK gains 'NewBacklinkDetected' (the story requires "new backlink detected"; V073's list had no such type).
   2. FK_off_page_backlink_alerts_backlinks (backlink_id -> off_page_backlinks.id), added only after the PK type is confirmed as uniqueidentifier.
   3. dbo.off_page_backlink_alert_rules  one row per website: monitored alert types, minimum notification severity, optional default assignee.
   4. dbo.off_page_backlink_alert_prefs  per website and user: in-app/email channels, minimum severity, assignment/resolution notices. The existing
      notification_preferences table is org/user level only and cannot represent website or severity settings; delivery status and history stay in report_deliveries.
 Rollback (manual, not run by the forward-only migrator): drop the two tables and the FK; re-create CK_off_page_backlink_alerts_type with the V073 list.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.off_page_backlink_alerts', N'U') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE name = N'CK_off_page_backlink_alerts_type' AND parent_object_id = OBJECT_ID(N'dbo.off_page_backlink_alerts')
                 AND definition NOT LIKE N'%NewBacklinkDetected%')
BEGIN
    EXEC (N'ALTER TABLE dbo.off_page_backlink_alerts DROP CONSTRAINT CK_off_page_backlink_alerts_type');
    EXEC (N'ALTER TABLE dbo.off_page_backlink_alerts ADD CONSTRAINT CK_off_page_backlink_alerts_type CHECK (alert_type IN (
        N''NewBacklinkDetected'', N''BacklinkLost'', N''BacklinkRestored'', N''BacklinkStatusChanged'', N''LinkAttributeChanged'', N''AnchorTextChanged'',
        N''TargetUrlChanged'', N''ReferringPageUnavailable'', N''ReferringPageNoindex'', N''CanonicalChanged'', N''RedirectChanged'', N''QualityScoreChanged'',
        N''SuspiciousChange'', N''VerificationFailed'', N''MonitoringRunFailed'', N''Other''))');
END;

-- The backlink FK is only valid when the deployed backlink PK is a uniqueidentifier (confirmed in V058).
IF OBJECT_ID(N'dbo.off_page_backlink_alerts', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_backlink_alerts_backlinks')
   AND EXISTS (SELECT 1 FROM sys.columns c JOIN sys.types t ON t.user_type_id = c.user_type_id
               WHERE c.object_id = OBJECT_ID(N'dbo.off_page_backlinks') AND c.name = N'id' AND t.name = N'uniqueidentifier')
    EXEC (N'ALTER TABLE dbo.off_page_backlink_alerts ADD CONSTRAINT FK_off_page_backlink_alerts_backlinks
            FOREIGN KEY (backlink_id) REFERENCES dbo.off_page_backlinks(id)');

IF OBJECT_ID(N'dbo.off_page_backlink_alert_rules', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_backlink_alert_rules
    (
        id                       UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlink_alert_rules_id DEFAULT NEWSEQUENTIALID(),
        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,
        enabled_types_json       NVARCHAR(MAX) NULL,   -- JSON array of alert types; NULL = all types
        min_notify_severity      NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_backlink_alert_rules_sev DEFAULT (N'Medium'),
        default_assignee_user_id UNIQUEIDENTIFIER NULL,
        updated_by               UNIQUEIDENTIFIER NULL,
        created_at               DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_alert_rules_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_alert_rules_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT PK_off_page_backlink_alert_rules PRIMARY KEY (id),
        CONSTRAINT FK_off_page_backlink_alert_rules_websites FOREIGN KEY (website_id) REFERENCES dbo.websites(id),
        CONSTRAINT UQ_off_page_backlink_alert_rules_website UNIQUE (website_id),
        CONSTRAINT CK_off_page_backlink_alert_rules_sev CHECK (min_notify_severity IN (N'Info', N'Low', N'Medium', N'High', N'Critical')),
        CONSTRAINT CK_off_page_backlink_alert_rules_json CHECK (enabled_types_json IS NULL OR ISJSON(enabled_types_json) = 1)
    );
END;

IF OBJECT_ID(N'dbo.off_page_backlink_alert_prefs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_backlink_alert_prefs
    (
        id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlink_alert_prefs_id DEFAULT NEWSEQUENTIALID(),
        organization_id     UNIQUEIDENTIFIER NOT NULL,
        website_id          UNIQUEIDENTIFIER NOT NULL,
        user_id             UNIQUEIDENTIFIER NOT NULL,
        in_app_enabled      BIT NOT NULL CONSTRAINT DF_off_page_backlink_alert_prefs_inapp DEFAULT (1),
        email_enabled       BIT NOT NULL CONSTRAINT DF_off_page_backlink_alert_prefs_email DEFAULT (1),
        min_severity        NVARCHAR(20) NOT NULL CONSTRAINT DF_off_page_backlink_alert_prefs_sev DEFAULT (N'Medium'),
        notify_assignment   BIT NOT NULL CONSTRAINT DF_off_page_backlink_alert_prefs_assign DEFAULT (1),
        notify_resolution   BIT NOT NULL CONSTRAINT DF_off_page_backlink_alert_prefs_resolve DEFAULT (0),
        updated_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_alert_prefs_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT PK_off_page_backlink_alert_prefs PRIMARY KEY (id),
        CONSTRAINT FK_off_page_backlink_alert_prefs_websites FOREIGN KEY (website_id) REFERENCES dbo.websites(id),
        CONSTRAINT UQ_off_page_backlink_alert_prefs_user UNIQUE (website_id, user_id),
        CONSTRAINT CK_off_page_backlink_alert_prefs_sev CHECK (min_severity IN (N'Info', N'Low', N'Medium', N'High', N'Critical'))
    );
END;
