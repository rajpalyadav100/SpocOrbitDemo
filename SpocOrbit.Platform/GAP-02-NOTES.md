# GAP-02 — Duplicate migration numbers and the stale script test

Status: implemented. Build and tests not yet run. No applied `V###` script was edited and no new migration was added (no schema change).

## Findings
- **The runner keys on the full file name.** `SqlScriptMigrator` records `V035__content_analysis.sql` (etc.) in `schema_migrations.script_name` (PK, case-insensitive), so both scripts of each duplicate version (V035, V036, V065, V076) are applied and recorded once. No runner key change was needed.
- **Order is ordinal by file name** (uppercase before lowercase):
  `V035__Links_Images_Schema_SQL_Server` → `V035__content_analysis` → `V036__Sitemap_Analysis_SQL_Server_Schema` → `V036__links_images_analysis`;
  `V065__Backlink_Opportunity_Discovery_Database_Schema` → `V065__strategy_runner_and_decisions`;
  `V076__AI_SEO_Growth_Manager_and_Autonomous_Workflows_Database_Schema` → `V076__roi_reconcile`.
  This order satisfies the dependencies. **Do not change the comparer and do not rename these scripts**: a rename is a new key and the script runs again on every existing database.
- **GO is supported.** The runner splits on plain `GO` lines; 29 applied scripts use them. The test now checks that every `GO` line is a plain separator, instead of "no GO".
- **Nested transactions (V026, V028, V030, V032, V035, V036 …)** commit correctly inside the runner's transaction. On failure, the script's own `ROLLBACK` ended the outer transaction and the runner's rollback then threw "transaction has completed", hiding the real error. Fixed: the runner now rolls back only while the transaction is still open.
- **The stale test** expected 23 scripts, V041 as the On-Page removal script (it is now `V023__remove_onpage_seo.sql`) and no GO. It also failed on V062's `N'boolean'` string literal. It now checks rules instead of a fixed list and ignores string literals in the PostgreSQL check.

## Changes
- `Infrastructure/PersistentAdapters/SqlServer/Migrations/SqlScriptMigrator.cs`: guarded rollback (`RollbackIfActiveAsync`) and summary text.
- `Tests/Infrastructure/SqlServerMigrationScriptsTests.cs`: rewritten to check rules.
- `Tests/Infrastructure/SqlServerMigrationsLiveSqlTests.cs`: new live test (clean database to latest; second run applies nothing).

## Verification
1. `dotnet test SpocOrbit.Platform/SpocOrbit.Platform.sln --filter SqlServerMigrationScriptsTests`
2. Clean database: set `SPOCORBIT_TEST_SQLSERVER` (server connection string, database name ignored), then `dotnet test --filter SqlServerMigrationsLiveSqlTests`.
3. Staging (read-only, run by someone with access) **before deploy**:
   ```sql
   SELECT script_name, applied_at FROM dbo.schema_migrations ORDER BY script_name;
   ```
   Compare with the embedded list. Any current name **missing** from staging will run on deploy. This matters most for `V023__remove_onpage_seo.sql`, which drops tables and columns.
   Result: _pending_.

## Open risks (not fixed in this story)
- **R1 — earlier renumbering:** if staging recorded older names (for example, the On-Page removal script as V041), the current names count as new and will run again. Check step 3 first.
- **R2 — clean versus existing order:** on a clean database, V023 (drop On-Page columns) runs before V026/V030 add them, so clean databases keep columns that staging dropped. This is schema drift.
- **R4 — `SET XACT_ABORT ON`** set by V025/V026 stays on for the rest of the migrator's single connection.
- `V040`, `V043` and `V053` are not valid UTF-8 (cp1252 dashes). `StreamReader` replaces the bytes, and they only appear in comments.
- `.claude/skills/add-db-migration/SKILL.md` still says "V001..V010 exist".
