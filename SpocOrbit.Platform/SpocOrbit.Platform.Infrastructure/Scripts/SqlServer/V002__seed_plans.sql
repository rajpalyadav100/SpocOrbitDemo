-- Seed the configurable plan catalog with the tiers from the requirements. (SQL Server port of V002)
-- Idempotent: safe to re-run (INSERT ... WHERE NOT EXISTS is the T-SQL form of insert-if-absent).
INSERT INTO dbo.plans (id, code, name, monthly_price, currency, is_active)
SELECT v.id, v.code, v.name, v.monthly_price, v.currency, v.is_active
FROM (VALUES
    (CAST('11111111-1111-1111-1111-111111111111' AS UNIQUEIDENTIFIER), 0, N'Free',    CAST(0.00 AS DECIMAL(12,2)),   N'USD', 1),
    (CAST('22222222-2222-2222-2222-222222222222' AS UNIQUEIDENTIFIER), 1, N'Starter', CAST(19.00 AS DECIMAL(12,2)),  N'USD', 1),
    (CAST('33333333-3333-3333-3333-333333333333' AS UNIQUEIDENTIFIER), 2, N'Pro',     CAST(49.00 AS DECIMAL(12,2)),  N'USD', 1),
    (CAST('44444444-4444-4444-4444-444444444444' AS UNIQUEIDENTIFIER), 3, N'Agency',  CAST(149.00 AS DECIMAL(12,2)), N'USD', 1)
) AS v(id, code, name, monthly_price, currency, is_active)
WHERE NOT EXISTS (SELECT 1 FROM dbo.plans p WHERE p.code = v.code);

INSERT INTO dbo.plan_features (id, plan_id, feature_code, numeric_limit, is_enabled)
SELECT NEWID(), v.plan_id, v.feature_code, v.numeric_limit, v.is_enabled
FROM (VALUES
    (CAST('11111111-1111-1111-1111-111111111111' AS UNIQUEIDENTIFIER), N'max_websites',          CAST(1 AS BIGINT),   1),
    (CAST('11111111-1111-1111-1111-111111111111' AS UNIQUEIDENTIFIER), N'max_pages_per_website', CAST(25 AS BIGINT),  1),
    (CAST('22222222-2222-2222-2222-222222222222' AS UNIQUEIDENTIFIER), N'max_websites',          CAST(5 AS BIGINT),   1),
    (CAST('33333333-3333-3333-3333-333333333333' AS UNIQUEIDENTIFIER), N'max_websites',          CAST(25 AS BIGINT),  1),
    (CAST('44444444-4444-4444-4444-444444444444' AS UNIQUEIDENTIFIER), N'max_websites',          CAST(200 AS BIGINT), 1)
) AS v(plan_id, feature_code, numeric_limit, is_enabled)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.plan_features pf
    WHERE pf.plan_id = v.plan_id AND pf.feature_code = v.feature_code);
