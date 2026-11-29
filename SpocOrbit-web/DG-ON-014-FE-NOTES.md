# DG-ON-014 FE Flow 1 — On-Page Reporting (configure, generate, status, preview, history)

## Status
Aligned with the real BE-ON-014-F1 contract (`OnPageReportsController`, `Models/OnPageReports/OnPageReportModels.cs`, `SpocOrbit.Platform/DG-ON-014-NOTES.md`).
The first version was written against an assumed contract (`{key,label}` report types and others). The type filter then logged a React duplicate-key warning
(every option value was `undefined`), the backend was found, and the types, API client, pages and tests were rewritten.
Typecheck, lint, tests and build were **not** run.
Contract changes: edit `src/types/onPageReport.ts` and `src/api/onPageReportApi.ts` together with the backend.

## Routes (`?websiteId=` in every link)
`/on-page-seo/reports` (history), `/on-page-seo/reports/new`, `/on-page-seo/reports/:reportId` (progress view, then the viewer with `?tab=`).
`OnPageHeader` gets a **Reports** tab; the old sub-nav link to the weekly page is relabelled **Weekly Reports** (`moduleLinks`). `/reports` is unchanged.

## API (all `ApiResponse<T>`, base `/v1/on-page-seo/reports`)
| Call | Use |
|---|---|
| GET `types`, GET `configuration` | report types `{type,name,description,sections,defaultSections,formats}`; `{entitled, sections[{key,name}], formats, severities, ...}` |
| POST `validate`, POST `` (202, header `Idempotency-Key`) | validate (an invalid configuration is a 4xx; a valid one returns `warnings`), then queue |
| GET `` (`websiteId`, `search`, `reportType`, `status`, `from`, `sortBy`, `sortDirection`, `page`, `pageSize`) | history (sort: requested, completed, name, status, type) |
| GET `{id}`, `{id}/status` (polled every 4 s while Queued/Processing/Finalizing), `{id}/preview` | viewer |
| GET `{id}/sections/{key}` | one section (client function exists; the viewer uses the preview) |
Audit run id sent = the audit history **snapshot id** (`AmHistoryItem.snapshotId`, completed audits from `listAuditHistory`).
Only the `Custom` report type lets the user pick sections; other types send their `defaultSections`. Severity and category are optional report filters applied by the server.

## Differences from the story / design
- **Sections are not paged or filtered by the backend** (up to 500 rows, `Partial` with the server's reason when cut). Section tables render the rows as given, with a "Showing N of M" line. This deviates from the repo's server-side table rule because there is nothing to page against. Severity / category are chosen when the report is created, not in the viewer.
- Scores are unavailable from the backend (overall score and category scores are null; Critical is always 0). They read "Unavailable", never 0. FCP, TTFB and Speed Index are not provided, so those columns are not shown.
- Status gives a percentage only: no estimated time is shown.
- No cancel endpoint, so no cancel action.

## Deliberately not built
- Overview stat cards (no totals endpoint; counts from one page would be wrong) and the "Downloads" figure.
- Export options, export queue, download authorization, download button (Flow 2). The report's `file` (name, size, expiry) is in the type for Flow 2.
- Score donut, issue-distribution donut and performance trend chart: the existing donuts use Error/Warning/Info and there is no trend data. The summary shows the counts as figures.
- Date-context input on the create form (no design element; the history has a date filter).

## Decisions
Page-local state; `MdTable` (history), `RecTabs`, `useRequest`, `useUrlState` reused. Status/availability are glyph + text. Failed → Retry creates a new request with the same configuration and a new key.
The history type filter drops any option without a value, so a bad payload cannot repeat a React key.
Noted, not fixed: `OnPageHeader` tab bar overflows on small screens (already noted in DG-ON-013).
