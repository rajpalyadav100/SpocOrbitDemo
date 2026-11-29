-- =====================================================================
-- Dev Growth Platform - Foundation baseline schema (V001) - SQL Server
-- Shared foundation only: Identity + Organizations + Billing catalog.
-- Feature tables (websites, crawls, findings, ...) are added by later
-- migrations owned by their respective tickets.
-- Port of Scripts/V001__foundation_baseline.sql (PostgreSQL reference).
-- One batch, no GO; idempotent (guarded by OBJECT_ID / sys.indexes).
-- =====================================================================

-- ---------- Identity ----------
IF OBJECT_ID(N'dbo.organizations', N'U') IS NULL
CREATE TABLE dbo.organizations (
    id          UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    name        NVARCHAR(200)     NOT NULL,
    slug        NVARCHAR(200)     NOT NULL,
    created_at  DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at  DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_organizations_slug' AND object_id = OBJECT_ID(N'dbo.organizations'))
CREATE UNIQUE INDEX ux_organizations_slug ON dbo.organizations (slug);

IF OBJECT_ID(N'dbo.users', N'U') IS NULL
CREATE TABLE dbo.users (
    id               UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    email            NVARCHAR(320)     NOT NULL,
    normalized_email NVARCHAR(320)     NOT NULL,
    password_hash    NVARCHAR(500)     NOT NULL,
    display_name     NVARCHAR(200)     NULL,
    status           INT               NOT NULL DEFAULT 0,
    created_at       DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at       DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_users_normalized_email' AND object_id = OBJECT_ID(N'dbo.users'))
CREATE UNIQUE INDEX ux_users_normalized_email ON dbo.users (normalized_email);

IF OBJECT_ID(N'dbo.organization_users', N'U') IS NULL
CREATE TABLE dbo.organization_users (
    id              UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id) ON DELETE CASCADE,
    user_id         UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id) ON DELETE CASCADE,
    role            INT               NOT NULL DEFAULT 0,
    created_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_org_users_org_user' AND object_id = OBJECT_ID(N'dbo.organization_users'))
CREATE UNIQUE INDEX ux_org_users_org_user ON dbo.organization_users (organization_id, user_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_org_users_user' AND object_id = OBJECT_ID(N'dbo.organization_users'))
CREATE INDEX ix_org_users_user ON dbo.organization_users (user_id);

-- ---------- Billing catalog (configurable) ----------
IF OBJECT_ID(N'dbo.plans', N'U') IS NULL
CREATE TABLE dbo.plans (
    id            UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    code          INT               NOT NULL,
    name          NVARCHAR(200)     NOT NULL,
    monthly_price DECIMAL(12,2)     NOT NULL DEFAULT 0,
    currency      NVARCHAR(10)      NOT NULL DEFAULT N'USD',
    is_active     BIT               NOT NULL DEFAULT 1,
    created_at    DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at    DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_plans_code' AND object_id = OBJECT_ID(N'dbo.plans'))
CREATE UNIQUE INDEX ux_plans_code ON dbo.plans (code);

IF OBJECT_ID(N'dbo.plan_features', N'U') IS NULL
CREATE TABLE dbo.plan_features (
    id            UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    plan_id       UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.plans (id) ON DELETE CASCADE,
    feature_code  NVARCHAR(100)     NOT NULL,
    numeric_limit BIGINT            NULL,
    is_enabled    BIT               NOT NULL DEFAULT 1,
    created_at    DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at    DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_plan_features_plan_code' AND object_id = OBJECT_ID(N'dbo.plan_features'))
CREATE UNIQUE INDEX ux_plan_features_plan_code ON dbo.plan_features (plan_id, feature_code);

IF OBJECT_ID(N'dbo.subscriptions', N'U') IS NULL
CREATE TABLE dbo.subscriptions (
    id                   UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id) ON DELETE CASCADE,
    plan_id              UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.plans (id),
    status               INT               NOT NULL DEFAULT 0,
    current_period_start DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    current_period_end   DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    created_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_subscriptions_org' AND object_id = OBJECT_ID(N'dbo.subscriptions'))
CREATE INDEX ix_subscriptions_org ON dbo.subscriptions (organization_id);
