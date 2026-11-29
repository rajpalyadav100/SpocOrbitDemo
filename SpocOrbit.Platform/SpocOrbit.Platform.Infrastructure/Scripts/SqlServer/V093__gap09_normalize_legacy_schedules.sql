/*
 GAP-09 - One scheduling API (SQL Server, dbo schema). Data only: no schema change.
 Forward-only and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 Rows written by the old PUT crawl/schedule could be Manual (frequency 0) or have no time of day / day of week, so the Settings page
 showed the product defaults while the Schedules page showed something else (and the job fired at another time). This normalizes them
 to what the single schedule writer (PUT crawl-settings) stores:
   1. Manual -> Weekly, disabled (status Disabled unless Archived), no next run; missing day/time get the defaults (Monday, 02:00).
   2. Daily/Weekly without a time of day -> time (and the weekday for Weekly) taken from next_run_at in UTC, timezone UTC, so the
      displayed time equals the next real run; without a next run the defaults (Monday, 02:00, UTC) are used.
 Day of week: 0 = Sunday ... 6 = Saturday, computed without DATEFIRST (1900-01-07 was a Sunday). Every UPDATE only matches rows that
 still need it, so a re-run changes nothing.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
BEGIN
    -- 1. Manual rows become a disabled weekly schedule.
    UPDATE dbo.crawl_schedules
    SET frequency = 2,
        enabled = 0,
        status = CASE WHEN status = N'Archived' THEN status ELSE N'Disabled' END,
        next_run_at = NULL,
        day_of_week = COALESCE(day_of_week, 1),
        time_of_day = COALESCE(time_of_day, CAST('02:00' AS TIME(0))),
        updated_at = SYSDATETIMEOFFSET()
    WHERE frequency = 0;

    -- 2a. Daily/Weekly rows without a time, with a next run: take the time (and weekday) from the next run in UTC.
    UPDATE dbo.crawl_schedules
    SET timezone = N'UTC',
        time_of_day = CAST(SWITCHOFFSET(next_run_at, '+00:00') AS TIME(0)),
        day_of_week = CASE WHEN frequency = 2
                           THEN DATEDIFF(DAY, CAST('19000107' AS DATE), CAST(SWITCHOFFSET(next_run_at, '+00:00') AS DATE)) % 7
                           ELSE day_of_week END,
        updated_at = SYSDATETIMEOFFSET()
    WHERE frequency IN (1, 2) AND time_of_day IS NULL AND next_run_at IS NOT NULL;

    -- 2b. Daily/Weekly rows without a time and without a next run: product defaults.
    UPDATE dbo.crawl_schedules
    SET timezone = N'UTC',
        time_of_day = CAST('02:00' AS TIME(0)),
        day_of_week = CASE WHEN frequency = 2 THEN COALESCE(day_of_week, 1) ELSE day_of_week END,
        updated_at = SYSDATETIMEOFFSET()
    WHERE frequency IN (1, 2) AND time_of_day IS NULL;

    -- 2c. Weekly rows that have a time but no weekday: the weekday of the next run in UTC, or Monday.
    UPDATE dbo.crawl_schedules
    SET day_of_week = CASE WHEN next_run_at IS NULL THEN 1
                           ELSE DATEDIFF(DAY, CAST('19000107' AS DATE), CAST(SWITCHOFFSET(next_run_at, '+00:00') AS DATE)) % 7 END,
        updated_at = SYSDATETIMEOFFSET()
    WHERE frequency = 2 AND day_of_week IS NULL;
END
