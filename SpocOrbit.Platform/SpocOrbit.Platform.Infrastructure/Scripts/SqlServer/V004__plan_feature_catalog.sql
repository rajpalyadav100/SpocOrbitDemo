-- DG-BILL-001: fill out a consistent feature/limit matrix across the seeded plans so the
-- pricing/comparison UI and the limit-retrieval service have complete, configurable data. (SQL Server port of V004)
-- Idempotent: re-running updates the limits in place (plans stay configurable without code).
-- MERGE ... WITH (HOLDLOCK) is the T-SQL upsert.

MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, f.feature_code, f.numeric_limit, f.is_enabled
    FROM dbo.plans p
    JOIN (VALUES
        -- plan_code, feature_code,            numeric_limit,        is_enabled
        (0, N'max_websites',            CAST(1 AS BIGINT),    1),
        (0, N'max_pages_per_website',   CAST(25 AS BIGINT),   1),
        (0, N'max_team_members',        CAST(1 AS BIGINT),    1),
        (0, N'monthly_scans',           CAST(4 AS BIGINT),    1),
        (0, N'api_access',              CAST(NULL AS BIGINT), 0),

        (1, N'max_websites',            CAST(5 AS BIGINT),    1),
        (1, N'max_pages_per_website',   CAST(100 AS BIGINT),  1),
        (1, N'max_team_members',        CAST(3 AS BIGINT),    1),
        (1, N'monthly_scans',           CAST(30 AS BIGINT),   1),
        (1, N'api_access',              CAST(NULL AS BIGINT), 1),

        (2, N'max_websites',            CAST(25 AS BIGINT),   1),
        (2, N'max_pages_per_website',   CAST(500 AS BIGINT),  1),
        (2, N'max_team_members',        CAST(10 AS BIGINT),   1),
        (2, N'monthly_scans',           CAST(120 AS BIGINT),  1),
        (2, N'api_access',              CAST(NULL AS BIGINT), 1),

        (3, N'max_websites',            CAST(200 AS BIGINT),  1),
        (3, N'max_pages_per_website',   CAST(2000 AS BIGINT), 1),
        (3, N'max_team_members',        CAST(50 AS BIGINT),   1),
        (3, N'monthly_scans',           CAST(500 AS BIGINT),  1),
        (3, N'api_access',              CAST(NULL AS BIGINT), 1)
    ) AS f(plan_code, feature_code, numeric_limit, is_enabled) ON p.code = f.plan_code
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN MATCHED THEN
    UPDATE SET numeric_limit = s.numeric_limit,
               is_enabled    = s.is_enabled,
               updated_at    = SYSDATETIMEOFFSET()
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);

-- Supports "current plan for an organization" lookups (one active subscription per org).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_subscriptions_org_status' AND object_id = OBJECT_ID(N'dbo.subscriptions'))
CREATE INDEX ix_subscriptions_org_status ON dbo.subscriptions (organization_id, status);
