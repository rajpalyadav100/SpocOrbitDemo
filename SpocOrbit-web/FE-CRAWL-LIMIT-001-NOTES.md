# FE-CRAWL-LIMIT-001 — Crawl page counts & plan page limit (Task 2, frontend)

## Root cause (frontend view)
The frontend never summed crawl jobs. Every screen showed one job's `pagesCrawled` (the On-Page summary copies the same job's
value, `SeoService.cs`). The 49-vs-8 figure comes from the backend counting repeat visits; Task 1 fixes that. This story makes
every screen use one shared helper for the selected job's unique fetched count, the plan limit and the limit-reached state.

## Contract assumed (Task 1 backend — not in `SpocOrbit.Platform` yet)
All fields are **optional**; older payloads keep working and nothing missing is derived.

| Where | Fields |
|---|---|
| `CrawlJob`, `CrawlHistoryItem`, `SeoOverviewSummary` (`CrawlPageMetrics`) | `pagesFetched`, `uniqueEligible`, `duplicates`, `skippedByPlanLimit`, `pageLimit` (null = unlimited), `limitReached` |
| `CrawlJobDetail.counts` | `uniqueEligible`, `duplicates`, `skippedByPlanLimit` (`crawled` = fetched) |
| `CrawlJobDetail` | `pageLimit`, `limitReached` |
| `AmExecution` (audit snapshot) | `duplicates`, `skippedByPlanLimit`, `pageLimit` |
| `OprSummaryData` (report) | `pagesFetched`, `pageLimit` |
| `UsageItem` (billing) | `scope: 'perWebsite' \| 'monthly' \| 'stock'` |

If Task 1 ships different names, update `types/*` and `features/onpage/lib.ts#crawlPageView` only.

## Rules
- Fetched = `pagesFetched ?? pagesCrawled` of **one** job (`crawlPageView`). Never summed across jobs.
- Limit reached = backend `limitReached` flag only. The notice is shown for finished crawls only (not while queued/running).
- Skipped-by-limit count shown only when sent. Breakdown rows shown only when sent; the URL Status donut's derived
  "Other" slice is kept for older payloads only.
- Billing: `max_pages_per_website` (or `scope: 'perWebsite'`) is listed under **Plan allowances** ("25 pages per website"),
  never under "Usage this period" (the backend records no usage for it). Scans / month stays a period meter.
- Plan-limit links go to `/billing`; nothing starts checkout.

## Page-count displays (FE-01)
| Screen | Component | Now shows |
|---|---|---|
| Overview banner | `LatestCrawlPanel` | "Pages fetched in this crawl: 8 / 25 pages" + limit notice |
| Overview metric | `OnPageMetricCards` | "Pages fetched (latest completed crawl)" 8 / 25 |
| Overview / Crawl History table | `RecentCrawlHistory` | per-job "Pages Fetched" (+ "Skipped (plan limit)" column when sent) |
| Crawl & Discovery | `CrawlStatCards` (via page), `CurrentAuditPanel`, new `CrawlBreakdownPanel`, `CrawlConfigPanel` (Plan limit row), `RecentAuditRuns`, `AuditTrendChart`, `UrlStatusDonut` | per-job values |
| Websites | `CrawlStatusPanel` | fetched vs limit + notice |
| Audit schedule / history / snapshot | `AuditScheduleDetailPage`, `AuditHistoryPage`, `SnapshotTabs` | relabelled; snapshot "Total Pages" → "Pages Discovered" |
| Report | `ReportSummaryTab` | "Pages fetched (this audit)" |
| Billing | `BillingPage` | Plan allowances vs Usage this period |
| Dashboard | — | no page counts |

## Out of scope (noted)
Accessibility `pagesScanned`; Off-Page discovery/backlink page counts.
