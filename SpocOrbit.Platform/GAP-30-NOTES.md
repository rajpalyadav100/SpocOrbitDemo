# GAP-30: Monthly crawl schedule (BE + FE)

## Decision
- D9 was treated as **yes**: Monthly is offered. DG-ON-013's "no Monthly" assumption is replaced.
- Monthly is available on every plan. Only Daily stays behind `crawl_frequency_daily`.
- The day of month is limited to 1–28, so every month has the day. "Last day of month" is out of scope.

## Behaviour
- `CrawlFrequency.Monthly = 3` is added at the end. The stored values 0, 1 and 2 are unchanged.
- `ScheduleCalculator.NextRun(..., dayOfMonth)` returns this month's day at the saved time if it is still ahead, otherwise next month's. The time is in the schedule's timezone, with the same DST handling as Daily and Weekly.
- Missed runs: the schedule runs once, then jumps to the next future slot.
- Legacy rows without a time of day move forward by calendar months.
- If `NextRun` returns nothing, the scheduler moves the next run forward by one calendar month.

## Contract changes (additive, `/api/v1`)
- `frequency` now also accepts and returns `"Monthly"`.
- New optional `dayOfMonth` (int, 1–28):
  - `PUT websites/{id}/crawl-settings`: `schedule.dayOfMonth` in the request; `GET` and `PUT` return it in `schedule`.
  - `POST` / `PUT websites/{id}/audit-schedules[/{id}]` (deprecated): request body and `AuditScheduleDto`.
- Validation errors:
  - 422 `schedule.dayOfMonth` / `dayOfMonth` when Monthly has no day or the day is outside 1–28. The request validators check the range first.
  - The messages now list "Daily, Weekly or Monthly".
- Deprecated `PUT crawl/schedule`: "Monthly" turns the schedule on with the saved day of month, or day 1 if none is saved.
- The old crawl schedule path in `CrawlService` sets the next run to now + 1 month.
- Frontend: `types/crawlSettings.ts`, `types/auditSchedule.ts`, `types/crawl.ts` and `api/crawlSettingsApi.ts` are updated in the same change. `dayOfMonth` is sent only for Monthly.

## Database
- `V096__gap30_monthly_schedule.sql` adds `crawl_schedules.day_of_month INT NULL` and `CK_crawl_schedules_day_of_month` (NULL or 1–28).
- `frequency` has no CHECK on its values, so it needs no change. No backfill.

## Not changed / noted
- The performance schedules (`PerfFrequency`) and off-page monitoring schedules (`ScheduleFrequency`) are separate features and were left alone.
- Pre-existing: two `V093__*` scripts exist. V096 is the next free number.
