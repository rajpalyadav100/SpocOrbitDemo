# GAP-27: Fix the backend test project build (BE)

Status: **implemented; not yet re-run.** `SpocOrbit.Platform.Tests` compiles and runs. The first run found two failures that the compile error had been hiding. Both are now fixed in the tests (see "Fixed after the first run"). The suite has not been run again since those fixes.

## What changed
- `Tests/Application/SeoCopySuggestionPlanTests.cs` (`Build`) and `Tests/Application/SeoServiceOverviewTests.cs` (`Build`) now pass `new FakeIssueStatusService(new(), (_, _) => 0)` as the 8th `SeoService` constructor argument. GAP-18 added this argument (`IIssueStatusService issueStatus`). This fixes CS7036.
  - Neither test class sets a finding status, so a no-op fake is enough. A future finding-status test in these classes needs a fake that mirrors, like the one in `TechnicalSeoServiceTests`.
  - `SeoCopySuggestionPlanTests` line 32 already passed `null!` for this argument. It is unchanged.
- Only tests changed. Production code, DI, API, DTOs, ports and schema are untouched. There is no migration and no versioning impact.

## Test run (2026-11-27)
Run: `dotnet test SpocOrbit.Platform.Tests` (no live SQL or browser environment variables set).

**Failed 2 · Passed 1557 · Skipped 28 · Total 1587**

- **Skipped (expected, 28).** The opt-in live tests: `*LiveSqlTests`, `CrawlWriteAuthorizationLiveTests` and `OnPageReportsApiLiveTests`. The `OnPageReportsApiLiveTests` group includes the Playwright PDF test. They run when `SPOCORBIT_TEST_SQLSERVER` (and, for the PDF test, `SPOCORBIT_TEST_BROWSER=1`) is set.
- **Build note.** The normal `dotnet build` of the solution failed with MSB3027 because the running WebApi (Visual Studio debug session) locks `WebApi/bin`. The run used `--artifacts-path` to a temporary folder instead. This is an environment issue, not a code issue.

## Fixed after the first run (approved decisions, tests only)
- **V093.** Option (a): both V093 scripts are added to `KnownDuplicateScripts` in `SqlServerMigrationScriptsTests`. Neither script is renamed, because they may already be applied.
- **TECH-012/013.** Option (a): `FixTemplateTests` gets an `OnPageConfigChangeRuleCodes` list. These codes must resolve to `ConfigChange`, which matches `SeoHttpsTemplate` and `Gap08TechnicalRules_HaveFixTemplates`. Every other On-Page rule must still be guidance only.
- **Still to do:** re-run `dotnet test` and confirm Failed 0, Skipped 28.

## Failures found in the first run (details)

### 1. `SqlServerMigrationScriptsTests.EmbeddedScripts_ShareAVersionOnlyForTheKnownDuplicateScripts_AndKeepTheirDependencyOrder`
- Two scripts share version **V093**:
  - `V093__gap09_normalize_legacy_schedules.sql` (GAP-09)
  - `V093__unified_issue_status.sql` (GAP-18)
- This breaks the GAP-12 D1 rule that a new script takes the highest version + 1. Both scripts are embedded, and V094/V095 already follow them.
- The runner records full script names, so both scripts apply. The test fails because the pair is not in `KnownDuplicateScripts`.
- **Decision needed:**
  - (a) Pin the pair in `KnownDuplicateScripts`. This is the only option that is safe if either script has already been applied in any environment, because CLAUDE.md rule 6 forbids renaming or editing applied scripts.
  - (b) Renumber one script. This is only possible if neither script has been applied anywhere yet.
- This overlaps with GAP-28, the migration test.
- **Closed by GAP-28:** the pins are kept, and a test now checks that the pair references no common table (see `GAP-28-NOTES.md`).

### 2. `FixTemplateTests.EveryOnPageRuleCode_HasAGuidanceTemplate_AndReviewedContent`
- `TECH-012` (and `TECH-013`) map to `SeoHttpsTemplate` (`fix.seo.https`, `FixTypes.ConfigChange`) in `SeoTemplates.cs:225`. `Gap08TechnicalRules_HaveFixTemplates` asserts that mapping.
- This test, however, requires every On-Page rule that is not in `OnPageSnippetRuleCodes` to be `GuidanceOnly`.
- The two tests contradict each other; this conflict came in with GAP-08 (`V094__gap08_technical_hreflang_https.sql`).
- **Decision needed:**
  - (a) If a config-change fix is intended for the HTTPS rules, exempt `TECH-012`/`TECH-013` in this test, for example with an allow-list of non-guidance technical codes.
  - (b) Otherwise, give them a guidance-only template.

## Unrelated (noted, not fixed)
- About 72 build warnings in the solution. Not reviewed.
