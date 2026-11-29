# GAP-09 — Pass the selected website to Fix Center, Reports and History (FE)

## What changed
- `monitoring/ReportsPage` (`/reports`) and `monitoring/MonitoringHistoryPage` (`/history`) read `?websiteId` with `useSearchParams`.
  - If the value is a GUID that matches one of the user's websites (case-insensitive), that website is preselected. Otherwise the first website is, as before.
  - The URL sets only the starting website. Changing the dropdown does not rewrite the URL.
  - The matching logic is the same as `useSelectedWebsite` in `onpage/hooks.ts`.
- `fixes/FixCenterPage` (`/fix-center`) already read `?websiteId`. It now drops the value once the filter options load if it is not one of the user's websites, so the default "All websites" applies.
  - The drop uses `replace` and keeps the other params (`auditId`, `source`, filters).
  - If the filter options fail to load, the URL value is kept.
- `onpage/lib.ts` `moduleLinks()`: **Weekly Reports** now links to `/reports?websiteId=…`.

## Assumptions (approved plan)
- "Doesn't exist or no access" means the ID is not in the org-scoped website list. There is no extra API call.
- Each page keeps its own default: the first website for Reports and History, "All websites" for Fix Center.
- Fix Center may send one request with the URL value before the filter options load. Access is still enforced by the org-scoped backend.

## Known gaps
- No On-Page tab links to `/history`. The page honours `?websiteId`, but no link was added.
- `/seo` still ignores `?websiteId`.
- The Technical SEO "View in Fix Center" link (`technical/DataTabs.tsx`) opens the rule page without `websiteId`.

## Tests
- `ReportsPage.test.tsx` and `MonitoringHistoryPage.test.tsx`: `?websiteId=<second website>` loads that website's data and makes no request for the first.
- `FixCenterPage.test.tsx`: an unknown `?websiteId` falls back to "All websites" and other filters are kept.
