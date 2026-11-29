/*
 V051 - BE-ON-015: CMS/website change application (connections, change applications, immutable CMS audit, plan features).

 Reuse: dbo.organizations, dbo.websites and dbo.seo_page_recommendations (the BE-ON-011 recommendations). dbo.fix_recommendations / fix_audit_events /
 fix_audit_log belong to Fix Center, whose action CHECK constraint and columns do not fit CMS publishing, so they are not touched.
 Adds:
   1. dbo.cms_connections          non-secret connection metadata. The secret is NEVER stored: credential_ref is an opaque reference resolved by the secret store.
   2. dbo.cms_change_applications  one row per CMS field change (before / proposed / approved value, change hash, status, idempotency, lease, rollback data).
                                   Batches share approval_id. A unique index allows only one open change per recommendation, field and connection (no duplicate publishing).
   3. dbo.cms_audit_events         append-only audit trail (the repository exposes no change or removal operation).
   4. plan_features seed for onpage_cms_integration and onpage_cms_changes_per_month (limits are product assumptions to confirm; NOT MATCHED only).
 Nothing existing is altered or removed.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.cms_connections', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.cms_connections
    (
        id                  UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_cms_connections PRIMARY KEY,
        organization_id     UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_connections_org REFERENCES dbo.organizations (id),
        website_id          UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_connections_website REFERENCES dbo.websites (id),
        provider            NVARCHAR(40)      NOT NULL,
        name                NVARCHAR(120)     NOT NULL,
        site_identifier     NVARCHAR(500)     NOT NULL,
        credential_ref      NVARCHAR(100)     NOT NULL,
        status              NVARCHAR(20)      NOT NULL CONSTRAINT DF_cms_connections_status DEFAULT N'Pending',
        last_tested_at      DATETIMEOFFSET(7) NULL,
        last_successful_at  DATETIMEOFFSET(7) NULL,
        last_test_message   NVARCHAR(500)     NULL,
        created_by          UNIQUEIDENTIFIER  NOT NULL,
        created_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_cms_connections_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at          DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_cms_connections_updated DEFAULT SYSDATETIMEOFFSET()
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_cms_connections_org_website' AND object_id = OBJECT_ID(N'dbo.cms_connections'))
    CREATE INDEX IX_cms_connections_org_website ON dbo.cms_connections (organization_id, website_id);

-- One live connection name per website (a disconnected connection frees its name).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_cms_connections_name' AND object_id = OBJECT_ID(N'dbo.cms_connections'))
    CREATE UNIQUE INDEX ux_cms_connections_name ON dbo.cms_connections (website_id, name) WHERE status <> N'Disconnected';

IF OBJECT_ID(N'dbo.cms_change_applications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.cms_change_applications
    (
        id                      UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_cms_change_applications PRIMARY KEY,
        organization_id         UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_change_org REFERENCES dbo.organizations (id),
        website_id              UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_change_website REFERENCES dbo.websites (id),
        recommendation_id       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_change_recommendation REFERENCES dbo.seo_page_recommendations (id),
        connection_id           UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_change_connection REFERENCES dbo.cms_connections (id),
        approval_id             UNIQUEIDENTIFIER  NULL,
        resource_id             NVARCHAR(200)     NOT NULL,
        page_url                NVARCHAR(2048)    NOT NULL,
        change_type             NVARCHAR(30)      NOT NULL,
        before_value            NVARCHAR(2000)    NOT NULL,
        proposed_value          NVARCHAR(2000)    NOT NULL,
        approved_value          NVARCHAR(2000)    NULL,
        change_hash             CHAR(64)          NOT NULL,
        status                  NVARCHAR(30)      NOT NULL,
        requested_by            UNIQUEIDENTIFIER  NOT NULL,
        approved_by             UNIQUEIDENTIFIER  NULL,
        approved_at             DATETIMEOFFSET(7) NULL,
        preview_expires_at      DATETIMEOFFSET(7) NULL,
        applied_at              DATETIMEOFFSET(7) NULL,
        cms_response            NVARCHAR(500)     NULL,
        failure_details         NVARCHAR(1000)    NULL,
        error_kind              NVARCHAR(30)      NULL,
        idempotency_key         NVARCHAR(100)     NULL,
        attempt_count           INT               NOT NULL CONSTRAINT DF_cms_change_attempts DEFAULT 0,
        lease_expires_at        DATETIMEOFFSET(7) NULL,
        rollback_requested_at   DATETIMEOFFSET(7) NULL,
        rollback_requested_by   UNIQUEIDENTIFIER  NULL,
        rollback_current_value  NVARCHAR(2000)    NULL,
        rollback_response       NVARCHAR(500)     NULL,
        rolled_back_at          DATETIMEOFFSET(7) NULL,
        created_at              DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_cms_change_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at              DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_cms_change_updated DEFAULT SYSDATETIMEOFFSET()
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_cms_change_org_website' AND object_id = OBJECT_ID(N'dbo.cms_change_applications'))
    CREATE INDEX IX_cms_change_org_website ON dbo.cms_change_applications (organization_id, website_id, created_at DESC);

-- No duplicate publishing: at most one open change per recommendation, field and connection.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_cms_change_open' AND object_id = OBJECT_ID(N'dbo.cms_change_applications'))
    CREATE UNIQUE INDEX ux_cms_change_open ON dbo.cms_change_applications (recommendation_id, change_type, connection_id)
        WHERE status IN (N'Draft', N'PendingApproval', N'Approved', N'ConflictDetected', N'Queued', N'Processing', N'RollbackPending');

-- Worker claim: only in-flight rows are scanned.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_cms_change_claim' AND object_id = OBJECT_ID(N'dbo.cms_change_applications'))
    CREATE INDEX IX_cms_change_claim ON dbo.cms_change_applications (status, updated_at) WHERE status IN (N'Queued', N'Processing');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_cms_change_approval' AND object_id = OBJECT_ID(N'dbo.cms_change_applications'))
    CREATE INDEX IX_cms_change_approval ON dbo.cms_change_applications (approval_id) WHERE approval_id IS NOT NULL;

-- Idempotent apply: a repeat with the same key by the same user returns the rows queued the first time. A batch shares one key, so this index is not unique;
-- the duplicate-publish guarantee comes from ux_cms_change_open plus the Approved to Queued compare-and-set.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_cms_change_idempotency' AND object_id = OBJECT_ID(N'dbo.cms_change_applications'))
    CREATE INDEX IX_cms_change_idempotency ON dbo.cms_change_applications (organization_id, requested_by, idempotency_key) WHERE idempotency_key IS NOT NULL;

IF OBJECT_ID(N'dbo.cms_audit_events', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.cms_audit_events
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_cms_audit_events PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_audit_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_cms_audit_website REFERENCES dbo.websites (id),
        connection_id     UNIQUEIDENTIFIER  NULL,
        change_id         UNIQUEIDENTIFIER  NULL,
        recommendation_id UNIQUEIDENTIFIER  NULL,
        action            NVARCHAR(40)      NOT NULL,
        before_value      NVARCHAR(2000)    NULL,
        after_value       NVARCHAR(2000)    NULL,
        user_id           UNIQUEIDENTIFIER  NULL,
        result            NVARCHAR(20)      NOT NULL,
        cms_response      NVARCHAR(500)     NULL,
        occurred_at       DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_cms_audit_occurred DEFAULT SYSDATETIMEOFFSET()
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_cms_audit_org_website' AND object_id = OBJECT_ID(N'dbo.cms_audit_events'))
    CREATE INDEX IX_cms_audit_org_website ON dbo.cms_audit_events (organization_id, website_id, occurred_at DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_cms_audit_change' AND object_id = OBJECT_ID(N'dbo.cms_audit_events'))
    CREATE INDEX IX_cms_audit_change ON dbo.cms_audit_events (change_id) WHERE change_id IS NOT NULL;

-- Plan features. Free plan (code 0) is disabled; limits are product assumptions to confirm (DG-ON-016 owns plan entitlements). NOT MATCHED only.
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'onpage_cms_integration' AS feature_code,
           CAST(1 AS BIGINT) AS numeric_limit,
           CAST(CASE WHEN p.code = 0 THEN 0 ELSE 1 END AS BIT) AS is_enabled
    FROM dbo.plans p
    UNION ALL
    SELECT p.id, N'onpage_cms_changes_per_month',
           CAST(CASE p.code WHEN 0 THEN 0 WHEN 1 THEN 50 WHEN 2 THEN 500 ELSE 5000 END AS BIGINT),
           CAST(CASE WHEN p.code = 0 THEN 0 ELSE 1 END AS BIT)
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
