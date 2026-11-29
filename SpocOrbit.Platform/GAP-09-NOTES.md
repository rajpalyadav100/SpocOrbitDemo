# GAP-09 — One scheduling API (P1)

## Finding
There is only one physical store. All three routes write the website's single `crawl_schedules` row, and `CrawlSchedulerService` reads
only `ListDueAsync` on that row. Double firing was already prevented: `TryClaimDueAsync` advances `next_run_at` optimistically, and the
idempotency key `sched:{id}:{ticks}` hits the `(website_id, idempotency_key)` unique index. The real gap was that each writer set
different columns:

| Writer | timezone / time / day | next_run_at | Manual | Daily plan check | history |
|---|---|---|---|---|---|
| PUT crawl/schedule (before) | not written | now + 1d / 7d | yes | no | no |
| audit-schedules (before) | written | ScheduleCalculator | no | yes | no |
| crawl-settings | written | ScheduleCalculator | disabled instead | yes | yes |

## Change
- **Single writer.** `IOnPageSettingsService.SaveScheduleAsync` is a schedule-only `SaveAsync`.
  `SaveLegacyFrequencyAsync` maps the legacy frequency onto it:
  - Manual: disables the schedule and keeps the saved frequency, day, time and timezone.
  - Daily/Weekly: enables the schedule with the saved (or default) day, time and timezone.
- **`PUT crawl/schedule`.** `SetCrawlScheduleHandler` now uses the single writer. The response shape is unchanged; a disabled schedule
  is reported as `Manual`.
- **audit-schedules writes** (create, update, status, archive) keep working:
  - Each change is also written to `crawl_settings_events`. The actor comes from the JWT, so `IAuditScheduleService`
    Update/SetStatus/Archive now take `userId`.
  - Saving an active schedule resets `consecutive_failures`, the same as crawl-settings does.
- **Deprecation.** Marked in XML docs only: `CrawlController.SetSchedule`, `SetCrawlScheduleRequest`,
  `ICrawlService.SetScheduleAsync` / `CrawlService.SetScheduleAsync`, `CrawlScheduleRepository.UpsertAsync`, and the audit-schedules
  write actions, requests and port methods. The GET routes stay current: they are the Schedules page's read model.
- **V093 (data only).** Normalizes legacy rows:
  - Manual rows become a disabled Weekly schedule.
  - Rows with no time take their time and weekday from `next_run_at` in UTC, or the defaults (Monday 02:00 UTC).
- **Frontend.**
  - `setCrawlSchedule`, `createAuditSchedule`, `updateAuditSchedule`, `setAuditScheduleStatus`, the schedule form page and
    `ScheduleDialog` are removed.
  - The Schedules list and detail pages are read-only and link to `/on-page-seo/settings`.
  - The old `/audit-schedules/new` and `/:id/edit` links redirect to the Settings page.
  - The Crawl & Discovery and website crawl panels link to Settings.

## Fixes needed to route the legacy call through `SaveAsync`
- **Daily plan check.** It now applies only when the schedule is being enabled, so a Daily schedule can always be switched off (the
  scheduler re-checks the plan before every run).
- **Discovery defaults.** A first save without a crawl source (for example, a schedule-only save) keeps the crawler's
  no-configuration discovery: homepage + sitemap. Before, it switched sitemap discovery off.

## Behaviour changes on deprecated routes
- `PUT crawl/schedule` with Daily returns 402 when the plan lacks `crawl_frequency_daily`.
- `PUT crawl/schedule` returns 422 for an archived website.
- `PUT crawl/schedule` sets `nextRunAt` from the saved or default time of day instead of now + N days.
- Manual is stored as a disabled schedule, not as frequency 0.
- A schedule-only save creates the website's `seo_audit_configurations` row if missing, with the default limits and homepage +
  sitemap discovery.

## Open / not done
- **Selected-pages scope.** Rows with `page_scope = Selected` (audit-schedules only) cannot be seen or changed on the Settings page;
  the Schedules detail page still shows the scope. Product confirmation is pending.
- **History writes.** audit-schedules history events are not in the same transaction as the schedule save; a failure is logged at
  Warning.
- **Follow-up.** Delete the deprecated routes and `CrawlService.SetScheduleAsync` / `CrawlScheduleRepository.UpsertAsync` once no
  external client uses them.
- **Out of scope (noted only).** No rate limiting on the schedule writes.
