# GAP-07 — CSV export for Structured Data (FE)

## What changed
- `api/structuredDataApi.ts`: `exportStructuredData(websiteId, auditId, params)` calls `GET /v1/websites/{id}/audits/{auditId}/structured-data/export`.
  - Sends `responseType: 'blob'`, the list filters and `scope`.
  - Takes the filename from `Content-Disposition`. The fallback name is `structured-data-<scope>.csv`.
- `types/structuredData.ts`: adds `SdExportScope` (`issues | entities`), `SdExportParams` and `SdExportResult`.
- `structuredData/lib.ts`:
  - `exportParamsFromUrl(tab, params, schemaTypes)` reuses `filtersFromUrl`, so the CSV uses the table's filters.
    - Issues → `issues`.
    - Schema Entities → `entities`.
    - Affected Pages, Schema Types and Validation History → `null`.
  - `sdExportErrorMessage` maps 402/403/404/409/429 (with Retry-After). Anything else uses `toErrorMessage`. The backend checks no plan feature, so 402 is mapped only for consistency with GAP-05/06.
- `StructuredDataPage`: the placeholder Export CSV button is now enabled. It copies GAP-05/06:
  - Single-flight: a double click sends one request. The label reads "Preparing…" while the export runs.
  - Saves the file with the shared `saveBlob`, and shows the result in its own `Alert`. That message is cleared when the audit changes.
  - Disabled until results are ready, and on tabs without an export. A `title` explains why.

## Assumptions (approved plan)
- No sort is sent: the structured data tables send none either.
- No role gating: any member can export.
- With a blob response, error bodies cannot be read, so messages are mapped from the status code.
- Affected Pages is not exported: the story lists only `issues` and `entities`, and the backend has no `pages` scope.
- `pageUrl` (an issues filter) is not sent: the dashboard never sets it.

## Backend (SpocOrbit.Platform)
- Already implemented:
  - `StructuredDataController.Export`: `GET .../structured-data/export`, the `expensive` rate limit, and a `CsvStreamResult` response.
  - `Queries/ExportStructuredData/` (Request, Handler and Validator). A bad scope or filter gets a 422.
  - `StructuredDataService.PrepareExportAsync`:
    - `issues` returns 409 when there is no analysis.
    - `entities` streams in batches of 500.
    - Formula cells are neutralised, and every export writes a header row.
    - The file name is `structured-data-<scope>-<yyyyMMdd>.csv`.
- **Open:** `StructuredDataServiceTests` has no `Export_*` tests yet, unlike GAP-05/06. Backend tests are out of scope for this FE pass.

## Follow-up (not done)
- The export state block (state, in-flight ref, `requestExport`, button, `Alert`) is now copied in `TechnicalSeoPage`, `SitemapsPage` and `StructuredDataPage`. A shared `useCsvExport` hook would remove the copies, but it touches the other two pages, so it is out of scope here.

## Verification (not run in this pass)
- `npx vitest run src/api/structuredDataApi.test.ts src/features/onpage/StructuredDataPage.test.tsx`, then `npm test`, `npm run typecheck` and `npm run lint`.
- Manual check:
  - On Issues and Schema Entities, apply filters and export, then compare the CSV rows with the table total.
  - Check that the button is disabled on the other tabs and while an analysis is running.
