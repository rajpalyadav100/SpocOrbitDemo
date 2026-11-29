# FE-DASH-001 — Main Application Dashboard (notes)

## What changed
`/` (`features/dashboard/DashboardPage.tsx`) now renders the approved dashboard instead of the foundation stub. The route, shell, header, sidebar and logo are unchanged.

## Data sources (no BE-DASH-001 contract in the repo)
There is no aggregate dashboard endpoint yet, so `api/dashboardApi.ts` composes existing module APIs. Each section loads and fails on its own (`useDashboardData`).

| Section | Source |
|---|---|
| Websites monitored, Website Overview | `listWebsites` (Active websites counted) |
| Open problems, per-website open issues | `getProblemOverview` (`currentProblemCount`, `topWebsites`) |
| Current plan | `currentPlan` |
| Weekly scans, Recent Activity | `listCrawlJobs` per website (requests in the last 7 days; newest finished/failed scans) |
| SEO Health Score, last scan, score | `listAuditHistory` per website (latest `overallScore`) |
| Issues Trend | `getAuditMonitoringOverview` per website, `totalIssues` summed per date |
| Campaign Performance | `getWebsiteCampaignPerformance` per website; a metric the module marks unavailable stays "—" |

## Assumptions to confirm
- Per-website sections are skipped (shown as unavailable, never partial) when the organization has more than 10 websites (`MAX_DASHBOARD_WEBSITES`).
- Date ranges offered: 7, 30 and 90 days (the existing application pattern).
- Quick Actions navigate to existing flows (`/websites`, `/off-page-seo/discovery/new`, `/off-page-seo/campaigns/new`). Plan limits and permissions are enforced by those pages and the API. The dashboard only disables actions that need a website.
- The header organization/website selectors are untouched. There is no global selected-website state, so the dashboard aggregates all active websites.
- Campaign metrics are matched by key (`campaign`, `referral`, `lead`, `conversion`); confirm against the real campaigns metric keys.

## Leftovers
`features/dashboard/dashboardSlice.ts` (`checkApi` ping) is no longer used by the page. It is left in place because it is registered in the store; remove it in a follow-up if nothing else needs it.
