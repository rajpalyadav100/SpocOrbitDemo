-- BILL-XXX: scheduled (end-of-period) subscription cancellation. Additive and idempotent.
-- Razorpay Orders are one-time payments, so cancellation is local state only: the paid plan stays effective until
-- current_period_end, then the billing reconciliation worker moves the subscription to the Free plan.
-- No payment details and no provider secrets are stored.

IF COL_LENGTH(N'dbo.subscriptions', N'cancel_at_period_end') IS NULL
ALTER TABLE dbo.subscriptions ADD cancel_at_period_end BIT NOT NULL
    CONSTRAINT df_subscriptions_cancel_at_period_end DEFAULT 0;

IF COL_LENGTH(N'dbo.subscriptions', N'cancel_requested_at') IS NULL
ALTER TABLE dbo.subscriptions ADD cancel_requested_at DATETIMEOFFSET(7) NULL;

IF COL_LENGTH(N'dbo.subscriptions', N'cancel_requested_by') IS NULL
ALTER TABLE dbo.subscriptions ADD cancel_requested_by UNIQUEIDENTIFIER NULL;

IF COL_LENGTH(N'dbo.subscriptions', N'canceled_at') IS NULL
ALTER TABLE dbo.subscriptions ADD canceled_at DATETIMEOFFSET(7) NULL;

-- Expiry scan: live (Trialing/Active/PastDue) subscriptions by period end.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_subscriptions_period_end_due' AND object_id = OBJECT_ID(N'dbo.subscriptions'))
EXEC (N'CREATE INDEX ix_subscriptions_period_end_due ON dbo.subscriptions (current_period_end)
      INCLUDE (organization_id, plan_id, status, cancel_at_period_end) WHERE status IN (0, 1, 2)');
