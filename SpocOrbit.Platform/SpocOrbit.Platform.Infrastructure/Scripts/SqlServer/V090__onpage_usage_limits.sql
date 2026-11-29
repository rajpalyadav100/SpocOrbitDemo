/*
GAP-14: On-Page usage metering connected to plan limits. Seed data only: forward-only, additive and idempotent (NOT MATCHED only,
so an existing plan row and any later product change to it are never overwritten). No schema change; applied scripts are not edited.

D2: for On-Page metered codes a missing plan_features row now means "not included" (blocked), and a missing or disabled
max_pages_per_website row blocks new crawls. This script therefore gives EVERY plan a row for every one of these codes.

1. New codes
   - onpage_pages_per_month   crawled pages per UTC month. PLACEHOLDER (TBD, product approval pending): monthly_scans x max_pages_per_website,
                              rounded up, so the new limit does not block anything the existing plan limits already allow.
   - onpage_keyword_mappings  active keyword mappings per organization (live count). PLACEHOLDER (TBD, product approval pending).
2. Backfill of existing codes for any plan that lacks the row, with the values of their original seeds
   (V004/V083, V041, V045 + V088, V049, V050, V051). Free stays disabled for the paid-service features (V088 / V041 / V051).
*/

SET NOCOUNT ON;

MERGE dbo.plan_features WITH (HOLDLOCK) AS t
USING (
    SELECT p.id AS plan_id, f.feature_code, f.numeric_limit, f.is_enabled
    FROM dbo.plans p
    JOIN (VALUES
        -- plan_code, feature_code,                         numeric_limit,            is_enabled
        -- 1. new codes (PLACEHOLDER values, TBD)
        (0, N'onpage_pages_per_month',          CAST(50 AS BIGINT),        CAST(1 AS BIT)),
        (1, N'onpage_pages_per_month',          CAST(3000 AS BIGINT),      CAST(1 AS BIT)),
        (2, N'onpage_pages_per_month',          CAST(60000 AS BIGINT),     CAST(1 AS BIT)),
        (3, N'onpage_pages_per_month',          CAST(1000000 AS BIGINT),   CAST(1 AS BIT)),

        (0, N'onpage_keyword_mappings',         CAST(25 AS BIGINT),        CAST(1 AS BIT)),
        (1, N'onpage_keyword_mappings',         CAST(500 AS BIGINT),       CAST(1 AS BIT)),
        (2, N'onpage_keyword_mappings',         CAST(2500 AS BIGINT),      CAST(1 AS BIT)),
        (3, N'onpage_keyword_mappings',         CAST(10000 AS BIGINT),     CAST(1 AS BIT)),

        -- 2. backfill of existing codes (original seed values; only inserted where the plan has no row)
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
) AS s
    ON t.plan_id = s.plan_id AND t.feature_code = s.feature_code
WHEN NOT MATCHED THEN
    INSERT (id, plan_id, feature_code, numeric_limit, is_enabled)
    VALUES (NEWID(), s.plan_id, s.feature_code, s.numeric_limit, s.is_enabled);
