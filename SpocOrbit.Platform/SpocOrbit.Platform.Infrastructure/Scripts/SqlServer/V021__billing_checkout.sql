-- BE-FIX-BILL-001: plan upgrade via provider-hosted checkout. Additive and idempotent.
-- Provider price IDs live in configuration (Billing:Plans:*), not in the plans table.
-- No card data and no provider secrets are ever stored.

IF COL_LENGTH(N'dbo.subscriptions', N'provider_customer_id') IS NULL
ALTER TABLE dbo.subscriptions ADD provider_customer_id NVARCHAR(100) NULL;

IF COL_LENGTH(N'dbo.subscriptions', N'provider_subscription_id') IS NULL
ALTER TABLE dbo.subscriptions ADD provider_subscription_id NVARCHAR(100) NULL;

IF OBJECT_ID(N'dbo.billing_checkout_sessions', N'U') IS NULL
CREATE TABLE dbo.billing_checkout_sessions (
    id                  UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id     UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id) ON DELETE CASCADE,
    plan_code           NVARCHAR(30)      NOT NULL,
    billing_interval    NVARCHAR(10)      NOT NULL,
    provider            NVARCHAR(20)      NOT NULL,
    provider_session_id NVARCHAR(200)     NOT NULL,
    checkout_url        NVARCHAR(2000)    NULL,
    status              NVARCHAR(15)      NOT NULL,
    idempotency_key     NVARCHAR(100)     NOT NULL,
    created_by          UNIQUEIDENTIFIER  NOT NULL,
    created_at          DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    expires_at          DATETIMEOFFSET(7) NOT NULL,
    completed_at        DATETIMEOFFSET(7) NULL,
    CONSTRAINT ck_billing_checkout_sessions_status CHECK (status IN (N'Open', N'Completed', N'Expired', N'Cancelled', N'Failed'))
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_billing_checkout_sessions_provider' AND object_id = OBJECT_ID(N'dbo.billing_checkout_sessions'))
CREATE UNIQUE INDEX ux_billing_checkout_sessions_provider ON dbo.billing_checkout_sessions (provider, provider_session_id);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_billing_checkout_sessions_idem' AND object_id = OBJECT_ID(N'dbo.billing_checkout_sessions'))
CREATE UNIQUE INDEX ux_billing_checkout_sessions_idem ON dbo.billing_checkout_sessions (organization_id, created_by, idempotency_key);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_billing_checkout_sessions_org_status' AND object_id = OBJECT_ID(N'dbo.billing_checkout_sessions'))
CREATE INDEX ix_billing_checkout_sessions_org_status ON dbo.billing_checkout_sessions (organization_id, status, expires_at);

IF OBJECT_ID(N'dbo.billing_provider_events', N'U') IS NULL
CREATE TABLE dbo.billing_provider_events (
    provider          NVARCHAR(20)      NOT NULL,
    provider_event_id NVARCHAR(200)     NOT NULL,
    event_type        NVARCHAR(100)     NOT NULL,
    received_at       DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    processed_at      DATETIMEOFFSET(7) NULL,
    outcome           NVARCHAR(20)      NULL,
    CONSTRAINT pk_billing_provider_events PRIMARY KEY CLUSTERED (provider, provider_event_id)
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_subscriptions_provider_customer' AND object_id = OBJECT_ID(N'dbo.subscriptions'))
EXEC (N'CREATE INDEX ix_subscriptions_provider_customer ON dbo.subscriptions (provider_customer_id) WHERE provider_customer_id IS NOT NULL');
