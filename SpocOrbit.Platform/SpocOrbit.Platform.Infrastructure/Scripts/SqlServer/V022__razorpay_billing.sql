-- BE-BILL-002: Razorpay subscriptions. Additive and idempotent; existing Stripe-era columns are untouched.
-- Razorpay customer / subscription ids reuse subscriptions.provider_customer_id / provider_subscription_id (V039);
-- the checkout session's provider_session_id holds the Razorpay subscription id.
-- No card/UPI/bank details and no provider secrets are ever stored.

IF COL_LENGTH(N'dbo.billing_checkout_sessions', N'provider_customer_id') IS NULL
ALTER TABLE dbo.billing_checkout_sessions ADD provider_customer_id NVARCHAR(100) NULL;

IF COL_LENGTH(N'dbo.billing_checkout_sessions', N'provider_payment_id') IS NULL
ALTER TABLE dbo.billing_checkout_sessions ADD provider_payment_id NVARCHAR(100) NULL;

IF COL_LENGTH(N'dbo.billing_checkout_sessions', N'verified_at') IS NULL
ALTER TABLE dbo.billing_checkout_sessions ADD verified_at DATETIMEOFFSET(7) NULL;

-- The status CHECK must accept the new PaymentVerified state (the name fits NVARCHAR(15)).
IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'ck_billing_checkout_sessions_status'
             AND parent_object_id = OBJECT_ID(N'dbo.billing_checkout_sessions')
             AND definition NOT LIKE N'%PaymentVerified%')
BEGIN
    ALTER TABLE dbo.billing_checkout_sessions DROP CONSTRAINT ck_billing_checkout_sessions_status;
    ALTER TABLE dbo.billing_checkout_sessions ADD CONSTRAINT ck_billing_checkout_sessions_status
        CHECK (status IN (N'Open', N'Completed', N'Expired', N'Cancelled', N'Failed', N'PaymentVerified'));
END

-- One subscription row per provider subscription id. Skipped (not failed) if legacy data already holds duplicates.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_subscriptions_provider_subscription' AND object_id = OBJECT_ID(N'dbo.subscriptions'))
   AND NOT EXISTS (SELECT 1 FROM dbo.subscriptions WHERE provider_subscription_id IS NOT NULL
                   GROUP BY provider_subscription_id HAVING COUNT(*) > 1)
EXEC (N'CREATE UNIQUE INDEX ux_subscriptions_provider_subscription ON dbo.subscriptions (provider_subscription_id) WHERE provider_subscription_id IS NOT NULL');
