# DG-ON-017-FE — Crawl Completion Email Report Settings

## What was built
- An **Email crawl report** subsection was added inside the existing On-Page SEO → Settings → **Notifications** card. There is no new route, page or nav entry, and the DG-ON-016 notification switches are unchanged.
- The component is `features/onpage/settings/EmailReportSettings.tsx`, rendered by `NotificationsSection` only when `settings.emailReport` is not null. Styles are in the `DG-ON-017-FE` block in `layout.scss` (`.so-onset__report*`).
- **Event switches:** after a scheduled crawl, after a manual crawl, partially completed, failed, and page limit reached. A switch is shown only when the backend lists it in `supportedEvents`. Values always come from the backend, and each switch is independent.
- **Recipients:**
  - The list shows the recipients the backend returns.
  - Owners and Admins can add or remove recipients, and only when `canManageRecipients` is set.
  - On the client, an added address is checked for email format, duplicates (ignoring case) and the `maxRecipients` limit.
  - Members see the list read-only. When `recipientsVisible` is false, the list is replaced by a "managed by owners and admins" note.
  - The empty state says no one will receive reports. Organization members are never added automatically.
- **Preview:** a static list of what the report email contains. It shows no crawl figures.
- **Saving:** the existing Save button and `PUT` (`updateCrawlSettings`) are used. The event and recipient fields are part of the same draft, so they share the unsaved-changes guard, the 402/403/409/412/422 handling, input being kept on failure, and the success toast shown only after the backend confirms.

## Decisions (approved 2026-11-21)
1. **Draft contract.** DG-ON-017-BE (report generation and email delivery) does not exist in SpocOrbit.Platform. The frontend is built against the contract below, and the tests mock it.
2. **Recipient policy:** a per-website list of organization members. The backend checks that each recipient is a member and returns 422 otherwise.
3. **The DG-ON-016 FE/BE mismatch is noted, not fixed.** The adapter in `api/crawlSettingsApi.ts` (`fromBackend` / `toBackend`, real `/crawl-settings` endpoint) already bridges it. This story only passes `emailReport` through it: a backend response without the field maps to `null`, so the subsection stays hidden, and the PUT leaves `emailReport` out when it is `null`.

## Draft API contract (for DG-ON-017-BE)
This extends the existing settings resource, `GET`/`PUT /api/v1/websites/{websiteId}/crawl-settings` (`OnPageSettingsDto` / `SaveOnPageSettingsRequest`), with an `emailReport` property in camelCase JSON.

`CrawlSettings.emailReport`, or `null` when email reports are not offered:
```
{
  supportedEvents: ('ScheduledCompleted'|'ManualCompleted'|'PartiallyCompleted'|'Failed'|'PageLimitReached')[],
  emailAvailable: boolean, unavailableReason: string | null,
  events: { scheduledCompleted, manualCompleted, partiallyCompleted, failed, pageLimitReached: boolean },
  recipientsVisible: boolean,     // false: recipients is empty for this caller
  canManageRecipients: boolean,
  maxRecipients: number,
  recipients: { email: string, name: string | null }[]
}
```
`UpdateCrawlSettingsRequest.emailReport`: `{ events, recipients?: string[] }`. `recipients` is sent only when the caller can manage them; when it is omitted, the backend must keep the saved list. `emailReport` is `null` when the GET returned `null`.

The backend must:
- check that recipients are org members (422 with a field error)
- enforce the edit permission (403)
- leave every other section unchanged

## Open items
- **Until DG-ON-017-BE ships,** the real backend returns no `emailReport`, so the subsection is not shown. That is the intended "not supported" state.
- **The backend PUT only requires `OrgMember`,** but the UI lets only Owners and Admins edit. The backend must enforce the recipient and preference permissions itself.
- **The existing notification switches and the report events overlap** ("Crawl completed/failed" in-app notifications vs report emails). Both are kept, labelled separately. This needs product and design confirmation.
- **No approved DG-ON-017 design is in the repo.** Styling follows the DG-ON-016 Settings card; compare it with the design before sign-off.
- The client accepts any well-formed address. Membership is decided by the backend (no member picker was added).
- Unsubscribe, suppression and delivery tracking are backend-only.
