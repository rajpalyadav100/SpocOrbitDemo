# GAP-13: Fix the pre-existing failing backend tests

Status: done. No code change was needed. No `V###` script was added. No schema change.

## Findings
- **The story was stale.** `DG-ON-014-NOTES.md` reported 14 failures in crawl execution, migration scripts and URL handling. None of them fail now.
  - GAP-02 rewrote the migration-script tests, and GAP-12 fixed the duplicate-script test.
  - The crawl and URL changes made after DG-ON-014 fixed the rest.
- **Run on 2026-11-26:** `dotnet test` on `SpocOrbit.Platform.Tests` gave **Passed 1478, Failed 0, Skipped 17 (Total 1495)**.
- **All 17 skips are opt-in tests.** Each one reports as skipped and gives its reason:

| Class | Tests | Turned on by |
|---|---|---|
| `Infrastructure/OnPageReportsLiveSqlTests` | 8 | `SPOCORBIT_TEST_SQLSERVER` |
| `Infrastructure/SqlServerMigrationsLiveSqlTests` | 1 | `SPOCORBIT_TEST_SQLSERVER` |
| `WebApi/CrawlWriteAuthorizationLiveTests` | 3 | `SPOCORBIT_TEST_SQLSERVER` |
| `WebApi/OnPageReportsApiLiveTests` | 5 | `SPOCORBIT_TEST_SQLSERVER`. The PDF test also needs `SPOCORBIT_TEST_BROWSER=1` and an installed Playwright browser. |

## Build lock (environment, not a test failure)
- `dotnet test` fails to build while Visual Studio, or a running WebApi, holds `SpocOrbit.Platform.WebApi/bin`. The error is MSB3026/MSB3027 "file is locked by …".
- Fix it in one of two ways:
  - stop the WebApi first;
  - or build into a separate folder: `dotnet test SpocOrbit.Platform.Tests --artifacts-path <temp dir>`.

## Contracts (Breaking Change Check)
None changed. Routes, DTOs, interfaces, scripts and `schema_migrations` are unchanged.

## Verification
1. Stop the WebApi, then run `dotnet test SpocOrbit.Platform.sln`. You can also run with `--artifacts-path <temp dir>` while it is running.
2. Expected result: 0 failed and 17 skipped, with skip reasons that name `SPOCORBIT_TEST_SQLSERVER` or `SPOCORBIT_TEST_BROWSER`.
