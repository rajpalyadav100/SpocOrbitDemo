# GAP-28: Duplicate migration number V093 (BE)

Status: **implemented; not built or run** (per instructions). The environment check (step 1) is still open.

## Decision
- Both V093 scripts are **pinned** in `KnownDuplicateScripts`, and **neither is renamed**. This keeps the GAP-27 decision.
  - `V093__gap09_normalize_legacy_schedules.sql` (GAP-09)
  - `V093__unified_issue_status.sql` (GAP-18)
- Why: `SqlScriptMigrator` skips a script by its full file name (`schema_migrations.script_name`). A renamed script that was already applied would run again under its new name and leave an orphan history row. Pinning is safe whether or not either script has been applied.
- The story's "rename to V095" no longer applies: `V095__gap24_issue_run_status_modules.sql` exists. The next free version is **V096**.

## The order does not matter
The runner applies the pair in ordinal name order (`gap09…` first). The two scripts reference no common table:

| Script | Tables |
|---|---|
| GAP-09 | `dbo.crawl_schedules` (UPDATE only, data only) |
| GAP-18 | `dbo.seo_issue_lifecycle_state`, `dbo.seo_issue_lifecycle_events` (CHECK constraints, UPDATE), `dbo.seo_findings` (read only) |

V094 and V095 depend on neither script.

## Rule (also in the test's XML summary)
A new script takes the **highest existing version + 1**. Never rename or renumber a script that may be applied anywhere. Adding to `KnownDuplicateScripts` needs an explicit team decision and proof that the duplicates do not depend on each other's order.

## What changed
`SpocOrbit.Platform.Tests/Infrastructure/SqlServerMigrationScriptsTests.cs` (tests only):
- GAP-28 comments on the class, on the V093 pins and on the duplicate test. The highest + 1 rule is now in that test's summary.
- New test `V093Scripts_ReferenceNoCommonTable_SoTheirOrderDoesNotMatter`. It collects the `dbo.<table>` names in each V093 script, with comments stripped, and asserts that the two sets do not overlap.

No production code, DI, API, DTO, port or schema change. No migration (CLAUDE.md rule 6).

## Still to do
1. Run `SELECT script_name, applied_at FROM dbo.schema_migrations WHERE script_name LIKE 'V093[_][_]%';` in local, dev, staging and production, and record the result here:

   | Environment | gap09 applied | unified_issue_status applied |
   |---|---|---|
   | local | ? | ? |
   | dev | ? | ? |
   | staging | ? | ? |
   | production | ? | ? |

2. Only if every cell is "no" may `V093__unified_issue_status.sql` be renamed to `V096__…`, removing both V093 pins. Otherwise keep the pins.
3. Run `dotnet test --filter FullyQualifiedName~SqlServerMigrationScriptsTests`, then the full suite (add `--artifacts-path` if WebApi is running). Expect 0 failed and 28 skipped live tests.

## Unrelated (noted, not fixed)
- About 72 build warnings (see GAP-27).
