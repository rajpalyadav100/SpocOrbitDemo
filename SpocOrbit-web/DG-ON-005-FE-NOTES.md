# DG-ON-005-FE — Metadata & Heading Analysis UI

## Routes
- `/on-page-seo/metadata-headings` — dashboard (cards, issues by type, heading structure, key insights, four tabs). State in the URL: `websiteId`, `auditId`, `tab`, `q`, filters, `rule`, `sort`, `page`, `size`.
- `/on-page-seo/metadata-headings/issues/:issueId` — Action Detail (`websiteId`, `auditId`, `from` = dashboard query string for Back, `dtab`).
- Nav: "Metadata & Headings" tab added to `OnPageHeader` after Technical SEO. No sidebar change (DG-ON-004 precedent).

## API (`src/api/metadataAnalysisApi.ts`, `src/types/metadataAnalysis.ts`)
Mirrors the real BE-ON-005 `MetadataAnalysisController` / `MetadataAnalysisModels.cs`:
`GET summary | pages | issues | issues/{id} | issues/{id}/pages | recommendations | export`, `POST run` (202).

## Backend limits the UI follows (not invented around)
- **Recommendations** are not paged and carry no issue id. The tab loads them plus one issues request and matches by `ruleCode`; search, priority filter and paging are applied in the browser (at most 15 rules). They cannot be exported.
- **Export** supports `scope=pages` and `scope=issues` only, with the same filters as the lists. The Export button is disabled on the Recommendations tab.
- **Affected pages** support search, indexability and paging only: no status filter, sorting or CSV export.
- **Summary** gives title / meta-description / headings percentages (in `keyInsights`) but none for H1, so the Pages with H1 card shows no percentage. Insight sentences are built from those numbers; the backend `guidanceNote` is shown under them.
- **Filter options** the summary does not list (rule categories, content types, indexability classes) are constants in `metadata/lib.ts`, taken from the backend rule definitions and validators. Update them if rules are added.
- **Quick Actions** Mark as Fixed and Ignore (This Run) have no backend endpoint for metadata findings, so they are shown **disabled** with an explanation (GAP-24). Create Fix Task links to the Fix Center rule page since GAP-23 (see `GAP-23-NOTES.md`).
- Run Analysis needs no `Idempotency-Key` (the backend de-duplicates and returns `alreadyInProgress`); 409 means the audit is not completed or has no extracted page facts.

## Other decisions
- No chart library exists: the heading chart is an inline SVG donut (reuses the `so-tech__donut` styles) with an `aria-label` and a text legend.
- Stale responses: `useRequest` sequence guard (latest request wins). The API functions also accept an optional `AbortSignal`, but the pages do not pass one yet.
- The same `filtersFromUrl` feeds the table and the CSV export, so the export always matches the active filters.
- `ChangePill` in `technical/TechnicalSummary.tsx` is now exported and reused; `Tag`, `ArrowLeft`, `Copy` icons added to `icons.tsx`.

## Open items
- Compare the built UI with the approved Figma screenshots and check the responsive widths (not done).
- Quick actions need a backend workflow.
