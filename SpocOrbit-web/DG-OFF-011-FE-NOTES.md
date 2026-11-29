# DG-OFF-011 / FE-OFF-011 — Backlink Monitoring & Alerts (frontend notes)

## Contract
Hand-copied from `../SpocOrbit.Platform`: `OffPageBacklinkMonitoringController`, `Models/OffPage/BacklinkAlertModels.cs`, `DG-OFF-011-BE-NOTES.md`
(types in `src/types/monitoring.ts`, calls in `src/api/monitoringApi.ts`). Alert enums are PascalCase strings (`BacklinkLost`, `InProgress`, `High`);
run and backlink statuses are lower_snake. Backlink, check and history rows reuse the DG-OFF-003 types (`types/backlinks.ts`).

Routes under `/v1/websites/{id}/off-page/monitoring`: `status`, `dashboard`, `run` (POST, Idempotency-Key; returns the active run if one exists), `runs`, `runs/{id}`,
`schedule`, `settings` (GET/PUT, DG-OFF-003), `alerts`, `alerts/{id}`, `alerts/{id}/{acknowledge|assign|start|resolve|dismiss|snooze|reopen}` (POST, `rowVersion` in the body,
409 = stale), `alerts/{id}/activity`, `backlinks?view=` (all/active/new/lost/changed), `history` (DG-OFF-003 checks), `alert-rules`, `notification-preferences`.

## Behaviour that follows from the contract
- Allowed actions are derived in the browser from the server's transition table (`allowedActionsFor`) and the `status.permissions`; the server still validates.
  Assign and reopen are admin only (`canAssign`). Resolve requires a note (server); dismiss requires a reason (UI).
- Alert activity returns actor ids and event types only; names come from organization members (`useAssignees`).
- Dashboard "trend" is alerts per day (the API has no total/active/lost series). No previous-period comparison is available, so none is shown.
- Link Retention shows only when the API returns a percent and its definition.
- Verification state comes from the DG-OFF-003 backlink status: `active` = Verified active, `lost` = Confirmed lost, `blocked`/`not_verified` = Inconclusive.
  There is no restored/inconclusive view in the API; restored alerts are reachable through the alert Type filter.
- Alert tabs: All, New/Open (`status=Open`), Lost (`type=BacklinkLost`), then one tab per status. "Changed" alerts span several types and the API takes one type,
  so they are reached with the Type filter and the Backlinks "Changed" view.

## Not built (backend does not support it, or the UI would be a second copy)
- Bulk alert actions: the endpoint exists (acknowledge/snooze/dismiss, max 100) but the UI is deferred; no row selection or export yet.
- Campaign context (FE-12): DG-OFF-010 integration is not in the backend (`BE-NOTES`), so no campaign data is shown or linked.
- Alert run/check references, evidence beyond the stored text, per-alert notification state: not in the alert DTO.
- Quiet hours, digest delivery, per-website retry/grace: not supported by the backend.
- Design items with no API: due date, free-form notes on the list, Prev/Next alert, "Complete Flow" strip.

## Decisions
- Sidebar (`navLinks.ts`) untouched; "Monitoring & Alerts" is a tab in the Off-Page SEO tab bar like the other modules.
- One schedule editor (`ScheduleControls`, `settings` endpoint) serves Schedules and Settings → Monitoring.
- `/off-page-seo/monitoring/backlinks/:backlinkId` forwards to the DG-OFF-003 backlink detail.
- Types are imported by path, not re-exported from `types/index.ts` (name-collision risk).

## Figma board update (second pass)
UI now follows the 16-panel Figma board; routes stay under `/off-page-seo/monitoring/*` (decision: do not clash with DG-OFF-003's `/off-page-seo/backlinks`).
Each screen has its own SCSS in `features/offpage/monitoring/styles/` (`shell`, `overview`, `alerts`, `backlinks`, `history`, `schedules`, `settings`), imported by the page that uses it.

### Endpoints the UI calls that BE-OFF-011 does NOT have yet (backend to add; all under `/v1/websites/{id}/off-page/monitoring`)
| Figma control | Assumed call |
| --- | --- |
| Schedules list, Add/Edit Schedule | `GET/POST /schedules`, `PUT /schedules/{id}` — `{ id, name, frequency: Daily|Weekly|Monthly, nextRunAt, status: Active|Paused, startDate, startTime }` |
| Pause / Resume / Delete schedule | `POST /schedules/{id}/pause`, `POST /schedules/{id}/resume`, `DELETE /schedules/{id}` |
| Add Alert Rule popup and list | `GET/POST /rules`, `DELETE /rules/{id}` — `{ id, name, alertType, severity, notifyEmail, enabled }` |
| Export Alerts | `POST /alerts/export` `{ format: csv|xlsx, days, includeHistory, includeLinks }` returning a file |
| Assign popup: due date, comment | `dueDate` and `comment` on `POST /alerts/{id}/assign`; `dueDate` on the alert DTO |
| Bulk "Resolve" | `alerts/bulk-action` currently accepts acknowledge, snooze, dismiss only |
Until these exist, those panels show the API error with Retry (nothing is faked). Integration tab has no API and shows an "not available yet" state.

### Where the UI differs from the Figma, and why
- Change History keeps the real DG-OFF-003 check columns (result, link found, observed anchor/rel, failure) instead of Previous/Current Value: `GET /history` returns checks, not change rows.
- Backlinks "DA" column renders "—": the API has no domain authority.
- KPI trend deltas ("+42 (3.5%)") are omitted: the dashboard has no previous-period values. Trend chart is alerts per day.
- "Monitor For" groups write through `PUT /alert-rules` (same data as the Alert Rules tab).
- DG-OFF-011 ticket chip is the page header's eyebrow pill.
- Not verified against the Figma in a browser.
