-- DG-OFF-001: Off-Page SEO module plan switch. Additive and idempotent (NOT MATCHED only); no schema change.
-- Free plan (code 0) is disabled; paid plans enabled. These are product assumptions to confirm.
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'offpage_seo' AS feature_code,
           CAST(1 AS BIGINT) AS numeric_limit,
           CAST(CASE WHEN p.code = 0 THEN 0 ELSE 1 END AS BIT) AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
