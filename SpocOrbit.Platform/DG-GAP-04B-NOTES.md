# GAP-04 (DG-GAP-04B) — Validate DB and worker behaviour in staging (notes)

`DG-GAP-04-NOTES.md` belongs to the earlier Fix Center story, so this story uses the `GAP-04B` id.

## What changed
| Area | Change |
|---|---|
| Live SQL tests | `CrawlJobClaimLiveSqlTests` covers 6 concurrent claimers getting each pending job exactly once (`UPDLOCK, READPAST`), an expired lease reclaimed under a new owner that the old runner can no longer finish, and `ux_crawl_jobs_active` / `ux_crawl_jobs_idem` surfacing as `ConflictException`. `SeoFindingUpsertLiveSqlTests` covers a re-crawl updating one row and 10 concurrent upserts of the same fingerprint leaving one row without duplicate-key errors. |
| Fixture | `LiveSqlServerFixture` now also exposes the real `CrawlJobRepository` and `SeoFindingRepository`. |
| CI | `.github/workflows/ci.yml` (repo root): build, unit tests, then the `*LiveSqlTests` / `*LiveTests` classes against a SQL Server 2022 service container. The job fails if any live test was skipped. A manual `staging-e2e` job runs the staging script. |
| Staging script | `Scripts/staging/gap04-e2e.ps1` plus a README with prerequisites and the log-review checklist. |

## Deviation from the approved plan
The plan named a new test project with Testcontainers and `Xunit.SkippableFact`. The repo already has a live SQL Server harness (`LiveSqlServerFixture`, `[SqlServerFact]`, env `SPOCORBIT_TEST_SQLSERVER`): it creates a throwaway database, applies every migration and drops the database afterwards. The story also allows no new dependencies. So the tests reuse that harness, and CI supplies the throwaway server through a GitHub Actions service container instead of Testcontainers. Net result: no new project, no package, no `.sln` change.

## Contract impact
No route, DTO, interface, enum or DB change, and no migration. Production code is unchanged.

## Limitations / follow-ups
- The resolved-to-regressed path of the upsert is not covered. It needs a passed `verification_runs` row and a `problem_resolutions` row (composite FKs and an immutability trigger).
- The claim tests take other tests' active crawl jobs out of the queue first, because the claim is global. The live tests share one collection, so they run sequentially.
- The repo root holding `.github/` was assumed to be `GrowthOrbit/`; move the workflow if the git root differs.
- Not fixed (out of scope): hard-coded DB password in `appsettings.json`.

## Staging run log
| Date | Website | Crawl jobs | Result | Notes |
|---|---|---|---|---|
| _pending first run_ | | | | |
