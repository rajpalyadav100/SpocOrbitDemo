-- DG-BILL-002: usage tracking for entitlement enforcement. (SQL Server port of V005)
-- usage_counters holds the current summarised usage per org/feature/period (fast checks + display).
-- usage_events is an append-only audit log so usage is accurate and auditable.

IF OBJECT_ID(N'dbo.usage_counters', N'U') IS NULL
CREATE TABLE dbo.usage_counters (
    id              UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id) ON DELETE CASCADE,
    feature_code    NVARCHAR(100)     NOT NULL,
    period_start    DATETIMEOFFSET(7) NOT NULL,
    period_end      DATETIMEOFFSET(7) NOT NULL,
    used_value      BIGINT            NOT NULL DEFAULT 0,
    created_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_usage_counters_org_feature_period' AND object_id = OBJECT_ID(N'dbo.usage_counters'))
CREATE UNIQUE INDEX ux_usage_counters_org_feature_period
    ON dbo.usage_counters (organization_id, feature_code, period_start);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_usage_counters_org_period' AND object_id = OBJECT_ID(N'dbo.usage_counters'))
CREATE INDEX ix_usage_counters_org_period
    ON dbo.usage_counters (organization_id, period_start);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_usage_counters_org_feature' AND object_id = OBJECT_ID(N'dbo.usage_counters'))
CREATE INDEX ix_usage_counters_org_feature
    ON dbo.usage_counters (organization_id, feature_code);

IF OBJECT_ID(N'dbo.usage_events', N'U') IS NULL
CREATE TABLE dbo.usage_events (
    id              UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id) ON DELETE CASCADE,
    feature_code    NVARCHAR(100)     NOT NULL,
    delta           BIGINT            NOT NULL,
    actor_user_id   UNIQUEIDENTIFIER  NULL REFERENCES dbo.users (id) ON DELETE SET NULL,
    note            NVARCHAR(MAX)     NULL,
    occurred_at     DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_usage_events_org_feature_time' AND object_id = OBJECT_ID(N'dbo.usage_events'))
CREATE INDEX ix_usage_events_org_feature_time
    ON dbo.usage_events (organization_id, feature_code, occurred_at);
