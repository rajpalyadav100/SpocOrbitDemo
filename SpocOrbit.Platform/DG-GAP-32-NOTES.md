# GAP-32 — Approve and seed the On-Page plan limits (BE)

## Decisions
- **D2 behaviour (already in code):** a missing `plan_features` row for an On-Page metered code (`OnPageFeatureCodes`) means blocked; a missing or disabled `max_pages_per_website` row blocks new crawls.
- **Approved values = the GAP-14 / V083 / V088 seeds.** The approved table is the source of truth: V098 overwrites any row that differs (including manual edits) and inserts missing rows. Free stays disabled for AI credits, performance and CMS changes (PLAN-FREE-001).
- **Active plans only, codes 0–3.** Inactive plans are skipped.

## Approved table

| Feature code | Free (0) | Starter (1) | Pro (2) | Agency (3) |
|---|---|---|---|---|
| `onpage_pages_per_month` | 50 | 3,000 | 60,000 | 1,000,000 |
| `onpage_keyword_mappings` | 25 | 500 | 2,500 | 10,000 |
| `max_pages_per_website` | 8 | 100 | 500 | 2,000 |
| `onpage_ai_credits` | 0 (disabled) | 200 | 1,000 | 5,000 |
| `onpage_performance_pages` | 20 (disabled) | 500 | 2,500 | 10,000 |
| `onpage_reports_per_month` | 5 | 50 | 250 | 1,000 |
| `onpage_report_exports_per_month` | 20 | 200 | 1,000 | 5,000 |
| `onpage_cms_changes_per_month` | 0 (disabled) | 50 | 500 | 5,000 |

## Delivered
- `V098__gap32_onpage_limit_values.sql`: MERGE (matched and different → UPDATE with `updated_at`, not matched → INSERT), seed only, idempotent. V083, V088 and V090 are not edited.
- Tests:
  - `Gap32MigrationTests`: static check that V098 is embedded, seed-only, has no `GO`, and has a row for every metered code on plans 0–3.
  - `Gap32LiveSqlTests`: done-when check against a real SQL Server (skipped unless `SPOCORBIT_TEST_SQLSERVER` is set).
- No C#, API, DTO or frontend change. `GET /api/v1/onpage/usage` reads the limits from the database.

## Verification query (staging, read-only)
Lists every active plan × code that has no row. It must return no rows; then compare the values against the table above.
```sql
SELECT p.code, p.name, c.feature_code, pf.numeric_limit, pf.is_enabled
FROM dbo.plans p
CROSS JOIN (VALUES (N'onpage_pages_per_month'), (N'onpage_keyword_mappings'), (N'max_pages_per_website'),
                   (N'onpage_ai_credits'), (N'onpage_performance_pages'), (N'onpage_reports_per_month'),
                   (N'onpage_report_exports_per_month'), (N'onpage_cms_changes_per_month')) AS c(feature_code)
LEFT JOIN dbo.plan_features pf ON pf.plan_id = p.id AND pf.feature_code = c.feature_code
WHERE p.is_active = 1
ORDER BY p.code, c.feature_code;
```

## Open items
- **Behaviour change.** On an environment where rows were edited by hand, V098 resets them to the approved values. An org over a lowered limit sees `overLimit` and is blocked until the next month (monthly codes) or until it archives mappings (keyword mappings).
- **Plans with a code other than 0–3.** These get no rows and are fully blocked. They need their own approved values in a later script (V099+).
- **`onpage_cms_integration`** is a plan switch, not a metered code, so it is out of scope.
- **Product to confirm:** keyword mappings are counted per organization, and `onpage_ai_credits` is shared with Off-Page AI (a copy suggestion costs 10 credits).
- **GAP-17 step 11** is not in this repo. Run it on staging after deploying.
- **Script number.** Re-check that V098 is still free after any rebase or merge.
