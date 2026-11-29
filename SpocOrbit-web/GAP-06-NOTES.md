# GAP-06 — CSV export for Sitemaps (FE)

## What changed
- `api/sitemapApi.ts`: `exportSitemaps(websiteId, auditId, params)` calls `GET /v1/websites/{id}/audits/{auditId}/sitemaps/export`.
  - Sends `responseType: 'blob'`, the list filters, `scope`, and `sitemapId` for `urls`.
  - Takes the filename from `Content-Disposition`. The fallback name is `sitemaps-<scope>.csv`.
- `types/sitemap.ts`: adds `SmExportScope` (`issues | urls`), `SmExportParams` and `SmExportResult`.
- `sitemap/lib.ts`: `exportParamsFromUrl(tab, params, sitemaps)` reuses `filtersFromUrl` and `chosenSitemap`, so the CSV uses the table's filters and the table's file.
  - Issues → `issues`.
  - Sitemap URLs and Indexability → `urls` with the chosen file's `sitemapId`.
  - Sitemaps → `null`.
- `SitemapsPage`: the placeholder Export CSV button is now enabled. It copies GAP-05:
  - Single-flight: a double click sends one request. The label reads "Preparing…" while the export runs.
  - Saves the file with the shared `saveBlob`, and shows the result in its own `Alert`. That message is cleared when the audit changes.
  - Errors use `sitemapExportErrorMessage` (in `sitemap/lib.ts`), which maps 402, 403, 404, 409 and 429. A 409 means "not validated yet". The Metadata wording ("no extracted page facts") was wrong for this export.
  - Disabled until results are ready and sitemaps exist, and on the Sitemaps tab. A `title` explains the Sitemaps-tab case.

## Assumptions (approved plan)
- The backend `urls` export accepts `sitemapId` and the URL-list filters, including `foundInCrawl`.
- The Indexability tab exports the backend's URL columns.
- The Sitemaps (file list) tab is not exported.
- No sort is sent: the sitemap tables send none either.
- No role gating: any member can export.
- With a blob response, error bodies cannot be read, so messages are mapped from the status code.

## Backend (SpocOrbit.Platform)
- Route: `SitemapsController.Export` serves `GET /api/v1/websites/{websiteId}/audits/{crawlJobId}/sitemaps/export`.
  - Rate-limited with the `expensive` policy.
  - Returns `CsvStreamResult`: `text/csv`, `Content-Disposition` and `no-store`.
- Query: `Queries/ExportSitemaps/`, the Request, Handler and Validator.
  - `scope` must be `issues` or `urls`; anything else gets a 422.
  - Per-scope rules are copied from the issue and URL list validators.
  - `urls` requires `sitemapId`.
- Service: `SitemapAuditService.PrepareExportAsync`.
  - `issues` reuses `FilterAndSort` over the run snapshot, so the rows and order match the list.
  - `urls` streams the URL list query in batches of 500. The batches cannot overlap because the query's order ends in `u.id`, and the whole set is never held in memory.
  - Formula cells are neutralised and every export writes a header row.
  - File names: `sitemap-issues-<yyyyMMdd>.csv` and `sitemap-urls-<yyyyMMdd>.csv`.
- Errors:
  - 404: another org's website or audit, or an unknown sitemap.
  - 409: `issues` before a completed validation run.
- No migration, plan feature code, or config change.
- Tests: `SitemapAuditServiceTests` (`Export_*`).

## Verification (not run in this pass)
- `npx vitest run src/api/sitemapApi.test.ts src/features/onpage/SitemapsPage.test.tsx`, then `npm test`, `npm run typecheck`, `npm run lint`.
- Manual check:
  - On Issues, Sitemap URLs (switch the file) and Indexability, apply filters and export, then compare the CSV rows with the table total.
  - Check that an empty result gives a header-only CSV.
  - Check that the button is disabled on the Sitemaps tab.
