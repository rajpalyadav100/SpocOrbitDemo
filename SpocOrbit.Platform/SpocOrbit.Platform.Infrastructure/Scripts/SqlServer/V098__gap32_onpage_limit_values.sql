/*
GAP-32: approved On-Page plan limits. Seed data only: forward-only and idempotent, no schema change. V083, V088 and V090 are not
edited; V090 inserted the GAP-14 placeholders and only filled missing rows, so it could never correct a row.

D2: for the On-Page metered codes (OnPageFeatureCodes) a missing plan_features row means "not included" (blocked), and a missing
or disabled max_pages_per_website row blocks new crawls. This script makes every ACTIVE plan match the approved table below:
  - a row whose numeric_limit or is_enabled differs is updated (the approved table is the source of truth);
  - a missing row is inserted;
  - a row that already matches is not touched, so a second run changes nothing.

Approved table (GAP-32; values are the GAP-14 / V083 / V088 seeds, now approved and no longer placeholders):
  feature_code                     Free (0)      Starter (1)  Pro (2)   Agency (3)
  onpage_pages_per_month           50            3,000        60,000    1,000,000
  onpage_keyword_mappings          25            500          2,500     10,000
  max_pages_per_website            8             100          500       2,000
  onpage_ai_credits                0 (disabled)  200          1,000     5,000
  onpage_performance_pages         20 (disabled) 500          2,500     10,000
  onpage_reports_per_month         5             50           250       1,000
  onpage_report_exports_per_month  20            200          1,000     5,000
  onpage_cms_changes_per_month     0 (disabled)  50           500       5,000
Free stays disabled for the paid-service features (PLAN-FREE-001 / V088); its performance limit of 20 is kept but not usable.
Active plans with a code other than 0-3 are not covered: they need their own approved values (see DG-GAP-32-NOTES.md).
*/

SET NOCOUNT ON;

MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, f.feature_code, f.numeric_limit, f.is_enabled
    FROM dbo.plans p
    JOIN (VALUES
        -- plan_code, feature_code,                         numeric_limit,            is_enabled
        (0, N'onpage_pages_per_month',          CAST(50 AS BIGINT),        CAST(1 AS BIT)),
        (1, N'onpage_pages_per_month',          CAST(3000 AS BIGINT),      CAST(1 AS BIT)),
        (2, N'onpage_pages_per_month',          CAST(60000 AS BIGINT),     CAST(1 AS BIT)),
        (3, N'onpage_pages_per_month',          CAST(1000000 AS BIGINT),   CAST(1 AS BIT)),

        (0, N'onpage_keyword_mappings',         CAST(25 AS BIGINT),        CAST(1 AS BIT)),
        (1, N'onpage_keyword_mappings',         CAST(500 AS BIGINT),       CAST(1 AS BIT)),
        (2, N'onpage_keyword_mappings',         CAST(2500 AS BIGINT),      CAST(1 AS BIT)),
        (3, N'onpage_keyword_mappings',         CAST(10000 AS BIGINT),     CAST(1 AS BIT)),

        (0, N'max_pages_per_website',           CAST(8 AS BIGINT),         CAST(1 AS BIT)),
        (1, N'max_pages_per_website',           CAST(100 AS BIGINT),       CAST(1 AS BIT)),
        (2, N'max_pages_per_website',           CAST(500 AS BIGINT),       CAST(1 AS BIT)),
        (3, N'max_pages_per_website',           CAST(2000 AS BIGINT),      CAST(1 AS BIT)),

        (0, N'onpage_ai_credits',               CAST(0 AS BIGINT),         CAST(0 AS BIT)),
        (1, N'onpage_ai_credits',               CAST(200 AS BIGINT),       CAST(1 AS BIT)),
        (2, N'onpage_ai_credits',               CAST(1000 AS BIGINT),      CAST(1 AS BIT)),
        (3, N'onpage_ai_credits',               CAST(5000 AS BIGINT),      CAST(1 AS BIT)),

        (0, N'onpage_performance_pages',        CAST(20 AS BIGINT),        CAST(0 AS BIT)),
        (1, N'onpage_performance_pages',        CAST(500 AS BIGINT),       CAST(1 AS BIT)),
        (2, N'onpage_performance_pages',        CAST(2500 AS BIGINT),      CAST(1 AS BIT)),
        (3, N'onpage_performance_pages',        CAST(10000 AS BIGINT),     CAST(1 AS BIT)),

        (0, N'onpage_reports_per_month',        CAST(5 AS BIGINT),         CAST(1 AS BIT)),
        (1, N'onpage_reports_per_month',        CAST(50 AS BIGINT),        CAST(1 AS BIT)),
        (2, N'onpage_reports_per_month',        CAST(250 AS BIGINT),       CAST(1 AS BIT)),
        (3, N'onpage_reports_per_month',        CAST(1000 AS BIGINT),      CAST(1 AS BIT)),

        (0, N'onpage_report_exports_per_month', CAST(20 AS BIGINT),        CAST(1 AS BIT)),
        (1, N'onpage_report_exports_per_month', CAST(200 AS BIGINT),       CAST(1 AS BIT)),
        (2, N'onpage_report_exports_per_month', CAST(1000 AS BIGINT),      CAST(1 AS BIT)),
        (3, N'onpage_report_exports_per_month', CAST(5000 AS BIGINT),      CAST(1 AS BIT)),

        (0, N'onpage_cms_changes_per_month',    CAST(0 AS BIGINT),         CAST(0 AS BIT)),
        (1, N'onpage_cms_changes_per_month',    CAST(50 AS BIGINT),        CAST(1 AS BIT)),
        (2, N'onpage_cms_changes_per_month',    CAST(500 AS BIGINT),       CAST(1 AS BIT)),
        (3, N'onpage_cms_changes_per_month',    CAST(5000 AS BIGINT),      CAST(1 AS BIT))
    ) AS f(plan_code, feature_code, numeric_limit, is_enabled) ON p.code = f.plan_code
    WHERE p.is_active = 1
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN MATCHED AND (
        t.is_enabled <> s.is_enabled
     OR t.numeric_limit <> s.numeric_limit
     OR (t.numeric_limit IS NULL AND s.numeric_limit IS NOT NULL)
     OR (t.numeric_limit IS NOT NULL AND s.numeric_limit IS NULL)
) THEN
    UPDATE SET t.numeric_limit = s.numeric_limit,
               t.is_enabled    = s.is_enabled,
               t.updated_at    = SYSDATETIMEOFFSET()
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
