# GAP-12: Fix the stale backend migration test and duplicate script numbers

Status: implemented. Build and tests not run (by instruction). No `V###` script was added, edited or renamed. No schema change.

## Findings
- **The story was stale.** GAP-02 had already replaced the "23 scripts" test with rule-based checks (see `GAP-02-NOTES.md`).
- **Four versions have two scripts each, not two:** V035, V036, V065 and V076 (93 scripts in total, V001–V089).
- **A gap was left.** The duplicate check compared only the *set of version keys*. A third `V065__*.sql` left the set unchanged, so the test still passed.
- **The cause** was the `add-db-migration` skill. It still said "V001..V010 exist" and gave `V011` as the example.

## Decision D1 (2026-11-26)
- The eight existing duplicate scripts stay as they are, permanently. Do not rename, renumber or merge them.
  - `SqlScriptMigrator` records scripts by full file name, so each one ran once.
  - A rename is a new key, so the renamed script would run again on every existing database.
- The allow-list is pinned by exact file name and closed. Adding to it needs an explicit team decision.
- A new script takes the highest version + 1.
- Rejected option: renaming the scripts and rewriting the `schema_migrations` rows. That edits applied history and is unsafe for any database that misses the rewrite.

## Changes
- `Tests/Infrastructure/SqlServerMigrationScriptsTests.cs`:
  - `KnownDuplicateVersions` (version keys) was replaced by `KnownDuplicateScripts` (eight exact file names).
  - The duplicate test now compares every script on a shared version with that list.
  - It fails on:
    - a new duplicate version (e.g. two `V090`);
    - a third script on a known version;
    - a rename of a pinned script.
  - The V035 → V036 dependency check is kept. The existing ordinal-order assertion already fixes the order inside each pair.
- `.claude/skills/add-db-migration/SKILL.md`: the stale "V001..V010 / V011" text is replaced with "highest + 1". It adds: never reuse a number, re-check after a rebase or merge, and the frozen duplicates.

## Contracts (Breaking Change Check)
None. The following are unchanged:
- routes, DTOs, interfaces;
- `schema_migrations`;
- applied scripts;
- the migrator's ordinal order and full-name keying.

## Verification
1. `dotnet test SpocOrbit.Platform/SpocOrbit.Platform.sln --filter SqlServerMigrationScriptsTests` should be green.
2. Negative check, locally only and never committed:
   - Add an empty `V065__x.sql` and rebuild. `EmbeddedScripts_ShareAVersionOnlyForTheKnownDuplicateScripts_…` must fail. Remove the file.
   - Repeat with two `V090__*.sql` files.
3. Full `dotnet test` on the solution.

## Open risks (carried over, not fixed here)
- The test only blocks a duplicate number from two parallel branches if CI runs `dotnet test` on the merged result.
- These GAP-02 items are still open:
  - the staging `schema_migrations` comparison (R1) is pending;
  - R2: drift between clean and existing databases around V023;
  - R4: `XACT_ABORT` stays on.
- V040, V043 and V053 are not valid UTF-8.
- `add-db-migration` step 2 still says "no `GO`". The runner supports plain `GO` since GAP-02. This was left as is because it is out of this story's scope.
