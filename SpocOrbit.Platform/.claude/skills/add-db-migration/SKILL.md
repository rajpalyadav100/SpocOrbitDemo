---
name: add-db-migration
description: Add a forward-only embedded T-SQL migration (V###__name.sql) for SQL Server. Use only when the current story requires a schema or seed-data change.
---

# Add DB Migration

Scope: only the schema change the story needs. If none is needed, do not create a migration. Runner: `Infrastructure/PersistentAdapters/SqlServer/Migrations/SqlScriptMigrator.cs`; embedded scripts in `Infrastructure/Scripts/SqlServer/` (list the folder for the current highest version). The PostgreSQL originals in `Infrastructure/Scripts/*.sql` are reference only and are not embedded.

## Steps
1. Find the highest existing `V###` in `Scripts/SqlServer/` and use the next number (highest + 1): `V###__short_snake_name.sql`. Never reuse a number. Re-check the number after rebasing or merging, because a parallel branch may have taken it. Never edit, rename or renumber an applied script (GAP-12: V035, V036, V065 and V076 already have two scripts each. They stay as they are, and `SqlServerMigrationScriptsTests` fails on any new duplicate).
2. Write additive, idempotent T-SQL, sent as ONE batch (no `GO`): `IF OBJECT_ID(N'dbo.x', N'U') IS NULL CREATE TABLE ...`, `IF COL_LENGTH(...) IS NULL ALTER TABLE ... ADD ...`, `IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = ... AND object_id = OBJECT_ID(...)) CREATE INDEX ...`, seed rows with `MERGE ... WITH (HOLDLOCK)` or `INSERT ... WHERE NOT EXISTS`.
3. Conventions: snake_case; `UNIQUEIDENTIFIER` ids; `DATETIMEOFFSET(7)` timestamps with `DEFAULT SYSDATETIMEOFFSET()`; `BIT` booleans; bounded `NVARCHAR(n)` for indexed text; tenant tables carry `organization_id` and index it. Unique indexes over nullable columns must be filtered (`WHERE col IS NOT NULL`) because SQL Server treats NULLs as equal.
4. Avoid multiple cascade paths (organizations -> websites -> child and organizations -> child): leave the redundant `organization_id` FK without `ON DELETE CASCADE` (see V007/V008/V010).
5. New plan features/limits: insert into the plan feature catalog the way `V004__plan_feature_catalog.sql` does and add the code to `Domain/Constants/FeatureCodes`.
6. Confirm the file is picked up by the `Scripts\SqlServer\*.sql` embed glob in the Infrastructure csproj and update the Row model/repository.

## Checklist
- Runs twice without error.
- Destructive changes (drop/rename) only if the story explicitly requires them, and flagged in the Breaking Change Check.
- Migrations apply at startup when `Database:RunMigrationsOnStartup=true`; no advisory lock exists, so avoid long locks.
