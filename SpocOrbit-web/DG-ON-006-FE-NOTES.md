# DG-ON-006-FE — Content Quality & Page Relevance Signals

## Backend contract
Mirrors the real BE-ON-006 (`SpocOrbit.Platform.WebApi/Controllers/v1/ContentAnalysisController.cs`,
`Application/Models/Content/ContentAnalysisModels.cs`). The backend omits null fields, so nullable values are optional in
`src/types/contentQuality.ts`. A first draft of the types assumed fields the backend does not send; the dashboard crashed
(`undefined.toFixed`) on a KPI with no `percent`. Fixed by treating missing and null alike and by aligning every shape to the DTOs.

Routes, all under `/v1/websites/{websiteId}/audits/{auditId}/content-quality`:
`GET summary`, `POST run`, `GET issues`, `GET pages`, `GET similarity`, `GET issues/{id}`, `GET issues/{id}/pages`,
`GET issues/{id}/evidence`, `GET issues/{id}/history`, `PUT issues/{id}/status`, `GET export?scope=pages|issues`.

## Screens
- `/on-page-seo/content-quality` — `ContentQualityPage` (new tab in `OnPageHeader`, no sidebar change).
- `/on-page-seo/content-quality/issues/:issueId` — `ContentQualityIssueDetailPage` ("Action Detail").
- Website, audit, tab, filters, sort and page live in the URL. Back from the detail page restores them through `from`.

## Where the story and the backend differ (the UI follows the backend)
- **Ignore is website-wide.** `PUT …/status` accepts `Open` or `Ignored` and updates the rule's findings for the whole website
  (`SetRuleStatusAsync`), so it also holds in later audits. There is no "this run" ignore. The button is **Ignore Rule** with a visible note,
  and **Reopen** undoes it. Nothing is ignored silently.
- **Mark as Fixed is disabled.** The backend rejects `Resolved`; it is set only after a passed verification.
- **Create Fix Task** links to the Fix Center rule page since GAP-23 (see `GAP-23-NOTES.md`); it was disabled here before GAP-02/GAP-04.
- **No In Review / Accepted / Fixed statuses.** Statuses are Open, Ignored, Resolved. There is no `permittedActions`; `OrgMember` (every role)
  may change status and a 403 shows the shared permission message.
- **No Recommendations endpoint.** The tab is built from the issues list (rules with affected pages), with search, priority and paging applied in the
  browser (a handful of rules). The tab count is the backend's `tabCounts.recommendations`.
- **Similarity** rows have a score (ratio 0-1, shown as %), match kind (Identical/Near) and URLs only: no content type, word count or status, and no
  issue id. A row opens the issue of its kind's rule (`SIMILARITY_RULE`: Near = CONTENT-002, Identical = CONTENT-009), found in the issues list by rule code.
- **Pages**: filters are Status, Content Type (page type) and Issues; there is no quality filter and no per-page similarity score or quality label
  (the Content Quality column shows the backend score out of 100; Similarity marks pages in a similarity group).
- **Affected pages**: search only (no status or indexability filter, no indexability column, no export). **Export CSV** works for Issues and Pages.
- **Rule Details** shows what the backend sends (description, kind, version, guidance flag, recommended action). Detection criteria, thresholds and known
  limitations are not provided, so they are not shown.
- **History** has one row per audit (evaluated time, status, affected pages). The backend keeps no previous/new status, changed-by or details.
- **Evidence** shows the backend's sample items, excerpts for similarity rules, and its note.

## Decisions
- **No frontend metrics.** KPIs, category totals, distribution and insight sentences come from `summary`; the UI only picks icons and colours.
  The Content Quality Score shows as `85.0%` because the shared `percentText` always shows one decimal.
- **Donut is inline SVG** like DG-ON-004/005; the app has no chart library.
- **Audit Run link** goes to the dashboard of that audit; there is no separate audit-run detail route.
- **Issue rows have a View icon only**: status changes are made on the detail page.
- `MdTable` gained an optional second type parameter (`P`, default = Metadata params) so this ticket reuses it instead of copying it.

## Not done
- No responsive or axe tests beyond the ARIA roles asserted in the page tests; layout was reused from DG-ON-005 styles.
