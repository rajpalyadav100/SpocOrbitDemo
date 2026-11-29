-- PLAN-FREE-001: the Free plan (code 0) gets no feature that is backed by a paid third-party service.
-- Seed-data only, forward-only and idempotent; applied scripts are not edited. Existing history (measurements, AI suggestions,
-- delivered emails) is kept and stays readable; only new usage is blocked by the existing entitlement checks.

-- 1. Google PageSpeed measurements (onpage_performance_pages): Free 20/month -> disabled. Manual audits, re-audits and the
--    post-crawl Page Performance module are all rejected by EnsureWithinLimitAsync (402) / skipped by the post-crawl starter.
UPDATE pf
SET pf.is_enabled = 0,
    pf.updated_at = SYSDATETIMEOFFSET()
FROM dbo.plan_features pf
INNER JOIN dbo.plans p ON p.id = pf.plan_id
WHERE p.code = 0                                   -- PlanCode.Free
  AND pf.feature_code = N'onpage_performance_pages'
  AND pf.is_enabled <> 0;

-- 2. AI credits (onpage_ai_credits): already disabled for Free by V041; re-asserted so every AI path (recommendations, performance
--    explanations, SEO copy suggestions, Off-Page AI) stays blocked even if the row was edited.
UPDATE pf
SET pf.is_enabled = 0,
    pf.updated_at = SYSDATETIMEOFFSET()
FROM dbo.plan_features pf
INNER JOIN dbo.plans p ON p.id = pf.plan_id
WHERE p.code = 0
  AND pf.feature_code = N'onpage_ai_credits'
  AND pf.is_enabled <> 0;

-- 3. Notification and report emails (email_notifications): new plan switch, not metered (numeric_limit NULL). Free disabled, paid
--    plans enabled. NOT MATCHED only, so a later product change to the rows is not overwritten.
MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, N'email_notifications' AS feature_code,
           CAST(NULL AS BIGINT) AS numeric_limit,
           CAST(CASE WHEN p.code = 0 THEN 0 ELSE 1 END AS BIT) AS is_enabled
    FROM dbo.plans p
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
