# DG-ON-014 Flow 1 — On-Page Reporting: configuration, aggregation, generation

## Decisions
- **Dapper, not EF Core** (story text is wrong). One new table `onpage_reports` (V049): the weekly-report tables (`weekly_reports`, `report_deliveries`) have no type, config, status, file or idempotency key. They and `ReportsController` are untouched.
- **Routes** follow the story: `/api/v1/on-page-seo/reports/*` (`types`, `configuration`, `validate`, create, list, `{id}`, `{id}/status`, `{id}/preview`, `{id}/sections/{key}`). Create returns 202 + Location and honours `Idempotency-Key`.
- **Audit run id = audit history (snapshot) id.** The crawl job id is derived from it, so every section is pinned to that audit and historical (no website-wide current findings).
- **Report types** are a code catalog (`Seo/Reports/OnPageReportCatalog`), not a table. Formats: Pdf, Csv.
- **Generation** is asynchronous: `OnPageReportWorker` -> `IOnPageReportService.ProcessPendingAsync` (atomic `UPDLOCK, READPAST` claim with lease, max 3 attempts). One data model feeds CSV (`CsvCell`) and HTML->PDF (`IReportPdfRenderer`, Playwright via `IBrowserPageRenderer.RenderPdfAsync`, JS off, all requests aborted).
- **File storage** is varbinary in `onpage_reports` (cap 10 MB), 30-day retention; expired bytes are cleared by the worker.
- **Entitlement** `onpage_reports_per_month` (monthly): checked before queueing, recorded after, reversed (-1) when generation fails. V049 seeds assumed limits 5/50/250/1000 (confirm with product, DG-ON-016).

## Behaviour to know
- Sections are Available / Partial (cut at 500 rows, or noted) / Unavailable (analysis not run, no data, or read failure). Missing metrics are null and print as "Unavailable", never 0.
- Overall/category scores are unavailable (snapshots have none). Critical severity is always 0. Technical Issues come from snapshot issues (title = rule code; evidence and recommended action not stored per issue).
- Performance uses the performance audit run for the crawl job; FCP, TTFB and Speed Index are not in the page list and are reported unavailable.
- Report cancel: `POST /on-page-seo/reports/{reportId}/cancel` (OrgMember) cancels a Queued/Processing/Finalizing report with a compare-and-set, reverses the usage once and is idempotent; a finished report returns 409. `GET /on-page-seo/reports/overview?websiteId&from&to` returns the Report Center cards (total, completed, in progress, failed, cancelled, export downloads).
- Technical Issues rows now take the rule title, evidence, recommended action and status from the technical evaluation of the same crawl job (joined by rule code); when that analysis was not run the rows keep the rule code as title and the section is flagged Partial with the reason.
- Metadata pages add meta description, H1 count and "missing metadata" (title / meta description / H1; "None" when complete, unavailable when page facts were not extracted); Content pages add the H1 count. Duplicate metadata is reported through the duplicate-title/description issues (with affected pages).
- The report's date range (`dateFrom`/`dateTo`) now filters the performance measurements by measurement time; the other sections are pinned to the audit and are not date-filtered.
- A missing overall score is listed under the summary's limitations and no longer marks the summary (or the report) as partial.
- Worker defaults: `OnPageReports:Worker` (Enabled=true, poll 10 s, lease 300 s, batch 3); no appsettings change was needed.
- Playwright browsers must be installed on the worker host for PDF; a failure marks the report Failed and reverses the usage.

## Follow-ups (out of Flow 1)
- Frontend types/api (`devgrowth-web`/`SpocOrbit-web`) are not added by either flow.
- Stale `SqlServerMigrationScriptsTests` (asserts 23 scripts) was not touched.

---

# Flow 2 — PDF/CSV export jobs, secure download, retention

## Decisions
- **New table `onpage_report_exports` (V050)**: one row per export job (a report can have a PDF and several CSV datasets). Flow 1 file generation is unchanged; the report's own file is now downloadable through `GET /on-page-seo/reports/{reportId}/download`. `onpage_report_cleanup_runs` records the daily export-file cleanup (the audit cleanup table has audit-specific columns).
- **Endpoints**: `POST /on-page-seo/reports/{reportId}/exports` (202, `Idempotency-Key`, `expensive` rate limit), `GET /on-page-seo/exports`, `GET .../exports/history` (same filters, also lists archived), `GET .../{id}`, `GET .../{id}/status`, `GET .../{id}/download`, `POST .../{id}/retry`, `POST .../{id}/cancel`, `DELETE .../{id}` (OrgAdmin; archives: the file is removed, the record kept).
- **Request rules**: PDF = executive summary of the report's selected sections. CSV needs one dataset (`technicalIssues`, `metadata`, `content`, `links`, `sitemap`, `performance`, `pageData`) that the report selected; `pageData` needs metadata or content. An active export of the same report/format/dataset is returned instead of a new one; a repeated idempotency key returns the existing export. A completed export is only regenerated by a new explicit request.
- **Processing** runs in the existing `OnPageReportWorker` (same `OnPageReports:Worker:Enabled` flag): atomic claim with lease, max 3 attempts. Transient failures (timeouts, IO, deadlocks/transient SQL, browser timeouts/crashes) go back to Queued with a backoff; permanent ones (domain/validation errors, no source data, oversize/invalid file, missing Playwright browser, anything unrecognised) fail at once. A failed or cancelled export reverses its usage.
- **Download** (`FileBytesResult`): token organization must own the website, report and export; status must be Completed; file reference, bytes and checksum must be intact; `expires_at` must not have passed. Not found / other tenant = 404; not completed, expired, removed or corrupt = 409 with a stable message. Headers: `no-store`, `nosniff`, attachment. No storage path or permanent URL is ever returned.
- **Retention**: expiry = min(`OnPageReports:Exports:RetentionDays` (30), the org's `audit_retention_days` limit). Cleanup runs from `AuditMaintenanceWorker` (only when `Audit:Maintenance:CleanupEnabled` is on, default off), once per organization and day, and only NULLs `file_bytes`. Export rows, reports and audit snapshots are never deleted. Downloads are blocked at `expires_at` even before cleanup runs.
- **Quota**: `onpage_report_exports_per_month` (V050 seed 20/200/1000/5000 by plan code; assumption to confirm with product, DG-ON-016).
- Section services return at most ~100 rows per call; the data service now pages through them (Flow 1 sections too) up to the row cap (Flow 1: 500, exports: 5000 per CSV dataset, 10 per table in the PDF) and flags truncation as Partial.

## Configuration (all optional, non-secret; defaults in `OnPageReportExportOptions`)
`OnPageReports:Exports:RetentionDays`, `MaxFileBytes`, `MaxRows`, `ExecutiveSummaryRows`, `MaxAttempts`, `RetryBackoffSeconds`, `CleanupBatchSize`. No storage credentials exist (files live in the database), so nothing belongs in Key Vault for this flow.

## Staging validation checklist
1. Install the Playwright browser on the worker host (`playwright.ps1 install chromium`).
2. Create a report, request a PDF and each CSV dataset; follow `/status` through Queued, Processing, Finalizing, Completed; open the files.
3. Repeat the POST while active (same job returned); repeat with the same `Idempotency-Key` after completion (same job returned).
4. Stop the worker mid-job: the lease expires and the job is reclaimed (or fails after 3 attempts).
5. Cancel a queued export; retry a failed one; delete a completed one (record stays, file gone).
6. Force expiry: download returns 409; with cleanup enabled the bytes are cleared and the rows, reports and snapshots remain.
7. Another tenant's token gets 404 for every export route. Check logs for `On-Page export` events and the worker's processed counts.

## Rollback
V050 is additive and forward-only. Roll back by disabling `OnPageReports:Worker:Enabled` (no exports are generated) and deploying the previous build (the new routes disappear); the tables and any stored files stay and are harmless. Do not drop `onpage_report_exports` while exports must be retained.

## Known limits / follow-ups
- DB varbinary storage (10 MB cap per file); a blob provider would sit behind `IOnPageReportExportRepository`.
- Branding is a neutral SpocOrbit header; no branded template exists yet.
- CSV cells print "Unavailable" for missing values (consistent with Flow 1); confirm if empty cells are preferred.
- No SQL Server test harness exists: DB behaviour (unique indexes, claim, cleanup SQL) is covered by script checks and service tests with fakes, and must be validated in staging.

---

# Gap closure (scores, Critical, links, performance, branding, notifications, share, tests)

## Behaviour added
- **Scores** are derived at report time by `Seo/Reports/OnPageScoring` (method `weighted-severity-density-v1`, documented in the class): overall = 100 - 10 x weighted issues per page (Critical 10, High 5, Medium 2, Low 0.5); section scores come from each analysis' own summary; an element without data scores null ("Unavailable"). The summary also carries the previous completed audit's score and the change in points. Nothing is stored; snapshots stay immutable. **The weights are an assumption: confirm with product.**
- **Critical** = a High finding in the Indexability category (the audit itself reports Critical and High together). Counts, issue labels and the Critical severity filter use it; totals are unchanged.
- **Links**: orphan page candidates are listed; external links are now validated by the links worker (bounded by `Analysis:LinksImages:MaxExternalValidationsPerRun`, default 200, same SSRF-guarded rate-limited validator) and the report lists broken external links and how many were not checked.
- **Performance**: FCP, TTFB and Speed Index per page (first 100 pages; others stay unavailable), metric summary, mobile/desktop averages and the score trend.
- **PDF** has product branding (navy/cyan, "SO" mark) and a footer with page numbers. A CSV with no dataset is the detailed "issues and page data" file (`issuesAndPages`).
- **Notify me when ready** (reports and exports, success and failure) and **Share** (`POST reports/{id}/share`, members of the organization only, completed reports only, one per sender/recipient/report/day) use `IEmailSender` and `report_deliveries`; links use `OnPageReports:Exports:FrontendUrl` (default `Auth:FrontendUrl`). Delivery types `OnPageReport*`/`OnPageExport*` are additive.
- Estimated time (report and export status) and estimated export size (average of recent similar exports).
- Export lists accept `websiteId`; export `sizeBytes` replaces `fileSizeBytes`.

## Frontend (SpocOrbit-web)
Types and API client now match the real contract (the F2 "assumed" contract is gone); summary shows score change and section scores; report page has Cancel and Share; export queue has Retry and Cancel; history page shows the Report Center cards.

## Tests
- Live SQL Server and HTTP tests (opt-in): set `SPOCORBIT_TEST_SQLSERVER` to a server connection string (the fixture creates and drops its own `spocorbit_it_*` database); `SPOCORBIT_TEST_BROWSER=1` additionally runs the real-browser PDF test. Without the variables they are reported as skipped.
- Last run: all On-Page report, export, scoring, notifier, live SQL (8) and live HTTP (4 + PDF) tests pass. The full backend suite has 14 failures that were there before this work (crawl execution, migration-script and URL tests) and are not touched.

## Still outside this ticket
Staging/cloud validation (Key Vault, deployed worker, real mail provider), and the 14 pre-existing failing backend tests and ~20 pre-existing frontend type errors in other features.
