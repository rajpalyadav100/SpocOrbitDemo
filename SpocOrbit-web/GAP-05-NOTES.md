# GAP-05 — CSV export for Technical SEO (FE)

## What changed
- `api/technicalSeoApi.ts`: `exportTechnicalSeo(websiteId, auditId, params)` calls `GET /v1/websites/{id}/audits/{auditId}/technical-seo/export`.
  - Sends `responseType: 'blob'`, the list filters, `scope`, and the Rule Results sort.
  - Takes the filename from `Content-Disposition`. The fallback name is `technical-seo-<scope>.csv`.
- `types/technicalSeo.ts`: adds `TechExportScope` (`findings | indexability | canonicals | redirects`), `TechExportParams` and `TechExportResult`.
- `technical/lib.ts`: adds the following.
  - `techTabFilters(tab, categories)`: each tab's filters and allowed values, now shared by the tables (`DataTabs.tsx`) and the export, so the CSV uses the same filters as the table.
  - `exportParamsFromUrl(tab, params, categories)`: returns `null` for Robots and Response & Headers.
  - `technicalExportErrorMessage`: maps 402, 403, 404, 409 and 429.
- `TechnicalSeoPage`: adds an **Export CSV** button after **Rules**, copied from `MetadataHeadingPage`.
  - Single-flight: a double click sends one request. The label reads "Preparing…" while the export runs.
  - Saves the file with the shared `saveBlob`. The result shows in the existing success and error alerts.
  - Disabled when there is no audit, the evaluation is not `Completed`, or the tab has no export. A `title` explains the last case.

## Assumptions (approved plan)
- Route: `audits/{auditId}/technical-seo/export`, matching the controller's existing audit routes. The task text says `technical-seo/audits/{auditId}/export`.
- Robots and Response & Headers have no export scope.
- The Rule Results sort is sent. The backend may ignore it.
- With a blob response, error bodies cannot be read, so the messages are mapped from the status code (same as Metadata).
- No role gating: any member can export.

## Backend (SpocOrbit.Platform)
- Route: `TechnicalSeoController.Export` serves `GET /api/v1/websites/{websiteId}/audits/{auditId}/technical-seo/export`.
  - Rate-limited with the `expensive` policy.
  - Returns `CsvStreamResult`: `text/csv`, `Content-Disposition` and `no-store`.
- Query: `Queries/ExportTechnicalSeo/`, the Request, Handler and Validator. Its validation rules are copied from the findings and analysis list validators.
  - `scope` must be `findings`, `indexability`, `canonicals` or `redirects`; anything else gets a 422.
  - `status` and `sortBy` are validated per scope.
- Service: `TechnicalSeoService.PrepareExportAsync`. The list and export share `FilterFindings` and `BuildAnalysisRowsAsync`, so the CSV rows and order match the table.
  - Formula cells are neutralised, as in the Metadata export.
  - The file name is `technical-<scope>-<yyyyMMdd>.csv`.
  - An empty result still writes the header row.
- Errors:
  - 404: another org's website or audit.
  - 409: `findings` when the audit has no evaluation.
  - The analysis scopes compute from stored facts, capped at 10,000 pages, the same as the lists.
- No migration, plan feature code, or config change.
- Tests: `TechnicalSeoServiceTests` (`Export_*`).

## Verification (not run in this pass)
- `npx vitest run src/api/technicalSeoApi.test.ts src/features/onpage/TechnicalSeoPage.test.tsx`, then `npm test`, `npm run typecheck`, `npm run lint`.
- Manual check: on each exportable tab, apply filters and export, then compare the CSV rows with the table total. Check that the button is disabled on Robots and Headers, and that the toolbar wraps at 375px.
