-- Free plan: max_pages_per_website 25 -> 8 (product decision). Seed-data only, forward-only and idempotent.
-- Limits live in plan_features (V002/V004 seeded 25); applied scripts are not edited.
-- Existing crawl configurations above 8 are not rewritten: CrawlConfigurationRules.Clamp caps every run (and the
-- settings shown) at the plan limit, and already-crawled pages are not deleted. Saving a configuration above 8 is
-- rejected by the existing plan-limit validation.

UPDATE pf
SET pf.numeric_limit = CAST(8 AS BIGINT),
    pf.is_enabled = 1,
    pf.updated_at = SYSDATETIMEOFFSET()
FROM dbo.plan_features pf
INNER JOIN dbo.plans p ON p.id = pf.plan_id
WHERE p.code = 0                                   -- PlanCode.Free
  AND pf.feature_code = N'max_pages_per_website'
  AND (pf.numeric_limit IS NULL OR pf.numeric_limit <> 8);
