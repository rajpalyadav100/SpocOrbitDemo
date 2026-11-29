# DG-ON-013 FE Flow 2 — Audit Scheduling, Notifications, Retention and Cleanup

## Status
Aligned with the real BE-ON-013-F2 contract (`AuditSchedulesController`, `AuditNotificationsController`, `AuditRetentionController`, `Models/AuditSchedule|AuditNotifications|AuditRetention`, `SpocOrbit.Platform/DG-ON-013-NOTES.md`). The first version was written against an assumed contract; the notifications page then crashed (`emailEvents` undefined), the backend was found, and the types, API clients, pages and tests were rewritten.
`typecheck` was run: no errors in the DG-ON-013 files. Tests, lint and build were **not** run.
Contract changes: edit `src/types/auditSchedule.ts`, `auditNotification.ts`, `auditRetention.ts` and `src/api/audit{Schedule,Notification,Retention}Api.ts` together.

## Routes (`?websiteId=` in every link)
`/on-page-seo/audit-schedules` (list), `/new`, `/:scheduleId/edit`, `/:scheduleId`; `/on-page-seo/audit-notifications`, `/history`; `/on-page-seo/audit-retention`, `/cleanup-status`, `/cleanup-history`.

## API (all `ApiResponse<T>`; paged lists use `page`/`pageSize`)
| Screen | Call | Access |
|---|---|---|
| Schedules | GET/POST `websites/{id}/audit-schedules` (list filter: `status` Active/Disabled), GET/PUT `.../{scheduleId}`, PATCH `.../{scheduleId}/status` `{status}`, GET `.../{scheduleId}/executions` | read: member; write: OrgMember |
| Notification preferences | GET/PUT `audit-notifications/preferences` (the caller's own; no website or user id) | member |
| Notification history | GET `websites/{id}/audit-notifications/history` (`status`, paging) | OrgAdmin |
| Retention | GET/PUT `websites/{id}/audit-retention` (PUT saves a website override) | OrgAdmin |
| Cleanup | GET `websites/{id}/audit-retention/cleanup-status`, `.../cleanup-history` (paging only) | OrgAdmin |

## Where the backend differs from the story (so the UI does not show it)
- **One schedule per website, Daily or Weekly only** (no Monthly, no max-pages field, no per-schedule enable toggle on the form). Create is offered only while the website has no schedule; enable/disable uses the status dialog (Active/Disabled). List: status filter and paging only, no sorting.
- **Notifications:** preferences are the user's own and global. There is **no recipient list** (emails go to each member's own address), no plan note and no permission flags; in-app is a single saved flag with no sub-events and no inbox yet. Extra backend toggle shown: "Scheduled run notices" (administrators). Weekly summary is always offered.
- **Notification history:** OrgAdmin only; filter by delivery status only; rows show the member id (the backend withholds addresses); no detail endpoint (detail panel shows the row); retries are automatic on the server, so no retry button.
- **Retention:** numeric day fields (not dropdowns); the form checks the backend bounds (minimums 30/7/30, plan maximum, page data ≤ snapshots). OrgAdmin only.
- **Cleanup:** status shows eligible pages/comparisons/snapshots and the last run's purged/deleted/archived counts (the story's "evaluated, skipped, failures" are not provided, so not shown). History: paging only, no filters, no detail endpoint, no applied-retention values.
- Members (non-admin) see an "administrators only" message on notification history, retention and cleanup screens, and those requests are not sent.
- Schedule delete/archive (DELETE exists) is not in the story's UI actions and was not built.

## Decisions
- Page-local state; forms use draft vs saved, a local validator in `auditSchedule/lib.ts`, `useUnsavedGuard`, one write at a time (`usePerfAction`) and a re-read or the backend response after success. Nothing shows success before the backend confirms.
- `ConfirmDialog` for enable/disable and for retention changes that shorten a period or switch cleanup on; dialogs are never rendered inside a `<form>`.
- Status is glyph + text. Backend errors show at form level (the server flattens field errors).
- Shared helpers: `api/dateRange.ts`; `timezones()` in `auditSchedule/lib.ts` (used by the 012 `ScheduleTab`).
- Unrelated, noted only: the `OnPageHeader` tab bar overflows on small screens; existing typecheck errors in other test files.
