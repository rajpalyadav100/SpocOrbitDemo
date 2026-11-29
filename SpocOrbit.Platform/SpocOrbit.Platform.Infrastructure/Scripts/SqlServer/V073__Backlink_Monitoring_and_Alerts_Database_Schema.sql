/*
DG-OFF-011 — Backlink Monitoring and Alerts
Database: Microsoft SQL Server
Schema: dbo
Architecture: Existing SpocOrbit MVC monolith

Purpose:
Store actionable alerts for backlink changes detected by DG-OFF-003
and monitoring events from the existing crawl/verification infrastructure.

Design principles:
- Reuse dbo.websites, dbo.off_page_backlinks, dbo.off_page_backlink_checks,
  existing organization/user, notification, audit, worker and scheduler services.
- This table stores alert lifecycle and delivery coordination only.
- Do not duplicate backlink snapshots/history or the notification delivery system.
- Confirm exact deployed PK/FK types and column names before applying.
*/

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.off_page_backlink_alerts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.off_page_backlink_alerts
    (
        id                       UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_off_page_backlink_alerts PRIMARY KEY
            CONSTRAINT DF_off_page_backlink_alerts_id DEFAULT NEWSEQUENTIALID(),

        organization_id          UNIQUEIDENTIFIER NOT NULL,
        website_id               UNIQUEIDENTIFIER NOT NULL,
        backlink_id              UNIQUEIDENTIFIER NULL,

        -- Alert classification and importance
        alert_type               NVARCHAR(50) NOT NULL,
        severity                 NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_severity DEFAULT N'Info',
        title                    NVARCHAR(250) NOT NULL,
        message                  NVARCHAR(2000) NULL,

        -- Evidence and source references
        source_type              NVARCHAR(40) NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_source_type DEFAULT N'BacklinkMonitor',
        source_reference_id      UNIQUEIDENTIFIER NULL,
        source_url               NVARCHAR(2048) NULL,
        target_url               NVARCHAR(2048) NULL,
        previous_value           NVARCHAR(1000) NULL,
        current_value            NVARCHAR(1000) NULL,
        evidence_json            NVARCHAR(MAX) NULL,

        -- Deduplication and lifecycle
        fingerprint              NVARCHAR(300) NOT NULL,
        status                   NVARCHAR(20) NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_status DEFAULT N'Open',
        first_detected_at        DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_first_detected DEFAULT SYSDATETIMEOFFSET(),
        last_detected_at         DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_last_detected DEFAULT SYSDATETIMEOFFSET(),
        occurrence_count         INT NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_occurrence_count DEFAULT (1),

        -- User handling
        assigned_to_user_id      UNIQUEIDENTIFIER NULL,
        acknowledged_by_user_id UNIQUEIDENTIFIER NULL,
        acknowledged_at          DATETIMEOFFSET(0) NULL,
        resolved_by_user_id      UNIQUEIDENTIFIER NULL,
        resolved_at              DATETIMEOFFSET(0) NULL,
        resolution_note          NVARCHAR(2000) NULL,
        dismissed_by_user_id     UNIQUEIDENTIFIER NULL,
        dismissed_at             DATETIMEOFFSET(0) NULL,
        snoozed_until            DATETIMEOFFSET(0) NULL,

        -- Notification dispatch coordination; actual delivery records remain
        -- in the existing notification infrastructure.
        notification_required    BIT NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_notification_required DEFAULT (1),
        notification_queued_at   DATETIMEOFFSET(0) NULL,
        notification_reference   NVARCHAR(200) NULL,

        created_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_created_at DEFAULT SYSDATETIMEOFFSET(),
        updated_at               DATETIMEOFFSET(0) NOT NULL
            CONSTRAINT DF_off_page_backlink_alerts_updated_at DEFAULT SYSDATETIMEOFFSET(),

        row_version              ROWVERSION NOT NULL,

        CONSTRAINT FK_off_page_backlink_alerts_websites
            FOREIGN KEY (website_id) REFERENCES dbo.websites(id),

        CONSTRAINT CK_off_page_backlink_alerts_type
            CHECK (alert_type IN
            (
                N'BacklinkLost',
                N'BacklinkRestored',
                N'BacklinkStatusChanged',
                N'LinkAttributeChanged',
                N'AnchorTextChanged',
                N'TargetUrlChanged',
                N'ReferringPageUnavailable',
                N'ReferringPageNoindex',
                N'CanonicalChanged',
                N'RedirectChanged',
                N'QualityScoreChanged',
                N'SuspiciousChange',
                N'VerificationFailed',
                N'MonitoringRunFailed',
                N'Other'
            )),

        CONSTRAINT CK_off_page_backlink_alerts_severity
            CHECK (severity IN (N'Info', N'Low', N'Medium', N'High', N'Critical')),

        CONSTRAINT CK_off_page_backlink_alerts_status
            CHECK (status IN
            (
                N'Open',
                N'Acknowledged',
                N'InProgress',
                N'Resolved',
                N'Dismissed',
                N'Snoozed'
            )),

        CONSTRAINT CK_off_page_backlink_alerts_source_type
            CHECK (source_type IN
            (
                N'BacklinkMonitor',
                N'BacklinkCheck',
                N'Crawl',
                N'QualityScoring',
                N'Manual',
                N'Other'
            )),

        CONSTRAINT CK_off_page_backlink_alerts_occurrence_count
            CHECK (occurrence_count >= 1),

        CONSTRAINT CK_off_page_backlink_alerts_evidence_json
            CHECK (evidence_json IS NULL OR ISJSON(evidence_json) = 1),

        CONSTRAINT CK_off_page_backlink_alerts_acknowledgement
            CHECK
            (
                (acknowledged_at IS NULL AND acknowledged_by_user_id IS NULL)
                OR
                (acknowledged_at IS NOT NULL AND acknowledged_by_user_id IS NOT NULL)
            ),

        CONSTRAINT CK_off_page_backlink_alerts_resolution
            CHECK
            (
                (resolved_at IS NULL AND resolved_by_user_id IS NULL)
                OR
                (resolved_at IS NOT NULL AND resolved_by_user_id IS NOT NULL)
            ),

        CONSTRAINT CK_off_page_backlink_alerts_dismissal
            CHECK
            (
                (dismissed_at IS NULL AND dismissed_by_user_id IS NULL)
                OR
                (dismissed_at IS NOT NULL AND dismissed_by_user_id IS NOT NULL)
            )
    );
END;

-- A website-scoped fingerprint supports alert deduplication. The application
-- should reopen/update the existing active alert and increment occurrence_count
-- rather than creating repeated alerts for the same unresolved condition.
IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_off_page_backlink_alerts_active_fingerprint'
      AND object_id = OBJECT_ID(N'dbo.off_page_backlink_alerts')
)
BEGIN
    CREATE UNIQUE INDEX UX_off_page_backlink_alerts_active_fingerprint
        ON dbo.off_page_backlink_alerts (organization_id, website_id, fingerprint)
        WHERE status IN (N'Open', N'Acknowledged', N'InProgress', N'Snoozed');
END;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_backlink_alerts_website_status_detected'
      AND object_id = OBJECT_ID(N'dbo.off_page_backlink_alerts')
)
    CREATE INDEX IX_off_page_backlink_alerts_website_status_detected
        ON dbo.off_page_backlink_alerts
        (organization_id, website_id, status, last_detected_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_backlink_alerts_type_severity'
      AND object_id = OBJECT_ID(N'dbo.off_page_backlink_alerts')
)
    CREATE INDEX IX_off_page_backlink_alerts_type_severity
        ON dbo.off_page_backlink_alerts
        (organization_id, website_id, alert_type, severity, last_detected_at DESC);

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_backlink_alerts_backlink'
      AND object_id = OBJECT_ID(N'dbo.off_page_backlink_alerts')
)
    CREATE INDEX IX_off_page_backlink_alerts_backlink
        ON dbo.off_page_backlink_alerts (backlink_id, last_detected_at DESC)
        WHERE backlink_id IS NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_backlink_alerts_assignee'
      AND object_id = OBJECT_ID(N'dbo.off_page_backlink_alerts')
)
    CREATE INDEX IX_off_page_backlink_alerts_assignee
        ON dbo.off_page_backlink_alerts
        (organization_id, assigned_to_user_id, status, last_detected_at DESC)
        WHERE assigned_to_user_id IS NOT NULL;

IF NOT EXISTS
(
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_off_page_backlink_alerts_snoozed'
      AND object_id = OBJECT_ID(N'dbo.off_page_backlink_alerts')
)
    CREATE INDEX IX_off_page_backlink_alerts_snoozed
        ON dbo.off_page_backlink_alerts (snoozed_until, status)
        WHERE status = N'Snoozed';

COMMIT TRANSACTION;
GO

/*
INTEGRATION NOTES
1. Verify dbo.websites(id) is the deployed UNIQUEIDENTIFIER primary key.
2. Verify dbo.off_page_backlinks(id) before adding a backlink FK. It is intentionally
   not constrained here until the DG-OFF-003 deployed schema is confirmed.
3. source_reference_id may reference a backlink check/crawl/quality record; exact
   target table and key must be confirmed before adding a FK.
4. Enforce organization_id and website_id consistency against the website and
   backlink in the service layer (or a verified composite FK).
5. Reuse existing notification delivery and user preference infrastructure.
   notification_reference stores only a correlation/reference, not a duplicate
   notification payload or delivery log.
6. Repeated unresolved detections should update last_detected_at and
   occurrence_count using a transaction and the fingerprint uniqueness rule.
7. Resolved/dismissed alerts may be recreated as a new alert on a later recurrence.
8. Apply through the application's standard EF Core migration/deployment process.
*/
