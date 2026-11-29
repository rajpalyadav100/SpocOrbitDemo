# DG-ON-013 FE Flow 1 — Audit Monitoring, History, Comparison and Issue Lifecycle

## Status
Aligned with the real BE-ON-013-F1 contract (`AuditHistoryController`, `IssueLifecycleController`, `Models/AuditHistory/AuditHistoryModels.cs`). The first version was written against an assumed contract and crashed on the dashboard (`deltas` undefined); it was rewritten after the backend was found.
`typecheck` was run once: no errors in the DG-ON-013 source files (existing errors elsewhere are unrelated). **Tests were not run.** Lint and build were not run.
Contract changes: edit `src/types/auditMonitoring.ts` and `src/api/auditMonitoringApi.ts` together (the only two files that know the shapes).

## Routes (static imports in `AppRoutes.tsx`, titles in `routeTitles.ts`)
| Route | Screen |
|---|---|
| `/on-page-seo/audit-monitoring` | Dashboard (`?period=7|30|90`) |
| `/on-page-seo/audit-history` | Snapshots table; `?tab=comparisons` = comparison history (no duplicate page) |
| `/on-page-seo/audit-history/compare` | Compare form (`?previousId=&currentId=`) |
| `/on-page-seo/audit-history/comparisons/:comparisonId` | Comparison detail (`?tab=metrics|issues|pages`) |
| `/on-page-seo/audit-history/:snapshotId` | Snapshot detail (`?tab=summary|issues|recommendations|pages|log`) |
| `/on-page-seo/issues/lifecycle` | Lifecycle table (`?classification=`) |
| `/on-page-seo/issues/lifecycle/:issueId` | Lifecycle detail; `:issueId` is the **findingId** (`?snapshotId=` keeps the snapshot) |

## API (`/v1/websites/{websiteId}/...`)
| Operation | Call |
|---|---|
| Dashboard | GET `audit-monitoring/overview?from&to` (the period is "last N days" turned into from/to) |
| History | GET `audit-history` (`page,pageSize,search,status,type,from,to,sortBy,sortDirection`; sort: created, completed, status, type, totalIssues, pages, score) |
| Snapshot | GET `audit-history/{id}`, `/issues` (severity, category, search), `/pages` (search), `/recommendations` |
| Compare | POST `audit-history/compare` `{fromSnapshotId,toSnapshotId}` (pair stored once, so a repeat returns the same comparison; no Idempotency-Key) |
| Comparisons | GET `audit-history/comparisons` (page only), GET `.../{id}` |
| Lifecycle | GET `issues/lifecycle` (`classification,reviewStatus,search`), GET `issues/{findingId}/history` (array of events) |
| Review status | PATCH `issues/{findingId}/review-status` `{reviewStatus}`; `None`, `InReview`, `Accepted`, `Ignored`; policy `OrgMember` |

## What the backend does not provide (so the UI does not show it)
- Dashboard: no per-audit Persistent count in the trend (3 series drawn; Persistent is a total card) and no period comparison for Persistent.
- History: no CSV export; comparison list has no search or filters.
- Snapshot issues: no title, lifecycle classification or review status per row (rule code + description only); recommendations have no URL/category/priority/source/suggestion, so no Copy action; pages have no issue count or severity summary.
- Snapshot Log & Details: no execution-log endpoint; shows stored execution metrics, the stopped-early note and the lifecycle activity of the audit. Snapshot Download omitted.
- Comparison: the whole result comes in one response, so issue changes and page changes are filtered and paged in the browser. Dates of the two audits come from two extra snapshot reads. Page changes are a list of URL + change type (backend caps at 500).
- Lifecycle: no sorting, category, severity, date range filters, title or trend. Tab counts are one `pageSize=1` request per classification (`totalCount`).
- Issue detail: only transition events exist, so the facts come from the latest event; there is no issue title, severity or backend `canEdit`. The form is gated by `canChangeStatus(roles)`.

## Decisions
- No generic SEO issue detail page exists, so one lifecycle detail route serves the lifecycle table and the snapshot Issues tab. Comparison issues carry only a fingerprint, so they have no link.
- Rule-set difference: score and category differences read "Not comparable"; the backend's `warning` text is shown.
- Missing scores read "Unavailable", never 0. `dataState` Partial/Unavailable shows a notice.
- Classification, audit status and result are glyph + text; chart series also differ by dash pattern; every chart has a text description and hidden data table.
- Schedule button is disabled (Flow 2 route does not exist yet).
- Unrelated, noted only: the `OnPageHeader` tab bar is now 14+ tabs and overflows on small screens.
