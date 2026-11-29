# Phase 1 On-Page design gaps 1–7 (BE + FE)

These close the gaps between the Phase 1 On-Page screens and the mockups in `GrowthOrbit/Screen`. Built and tested locally on 2026-11-27: `dotnet test` gave 1613 passed, 0 failed. The frontend typecheck, lint (0 errors) and build pass. The only failing frontend tests are the 10 non-Phase-1 files already listed in GAP-26.

| # | Gap | Change |
|---|---|---|
| 1 | Crawl & Discovery: Indexability Summary was always "not available" | **FE only.** The panel uses the Technical SEO summary of the newest completed audit. The design shows four groups (Indexable, Noindex, Nofollow, Other), so robots-blocked, canonical-conflict and redirected pages count as Other. If the latest audit isn't evaluated yet, the panel says so instead of showing zeros. |
| 2 | Audit IDs showed the first 8 characters of the job id | **BE + FE.** Crawl history items have a new optional field, `auditCode` (for example `AUD-20261112-001`): the UTC request date plus the job's position among that website's jobs on that day. SQL works it out on read; there's no new column. It's shown in Recent Audit Runs and in every audit-run selector. When the backend doesn't send it, the old browser-side number is used. |
| 3 | 16 On-Page tabs wrapped onto a second row | **FE only.** Tabs stay in one row. `OnPageHeader` measures the tabs on resize and moves the ones that don't fit into a **More** menu. When the current page is in that menu, the More button shows its name and is highlighted. |
| 4 | Report Summary: no score ring, issue-distribution donut, section score cards or trend chart | **FE only.** Adds a score ring (with the change vs the previous audit), Key Metrics, an issue-distribution donut and section score cards, plus a performance trend chart in the Performance section. The chart uses `performance.trend`, which the backend already sends. |
| 5 | Links & Images issue detail: no anchor text, alt text or last-crawled data | **BE + FE.** Each stored occurrence now also has `anchorText`, `altText` and `lastCrawledAt`, looked up from the audit's own link, image and page rows. The fields are optional. Audits analysed before this change have none, and the UI shows "—". Indexability of the referring page is **not** added: the Links & Images analysis doesn't load it. |
| 6 | Audit Monitoring: no history export, no snapshot download, few lifecycle filters | **BE + FE.** New `GET websites/{id}/audit-history/export` (CSV of the filtered list) and `GET websites/{id}/audit-history/{snapshotId}/export` (CSV of the snapshot's issues). Both use the `expensive` rate-limit policy, are capped at 50,000 rows, and neutralise spreadsheet formulas. `GET issues/lifecycle` now also takes `severity`, `category`, `from`/`to` (last detected) and `sortBy`/`sortDirection` (whitelisted), and returns `severity` and `category` for each issue. Severity and category come from the issue's current `seo_findings` row (same organization). |
| 7 | Sitemap Source XML / Download was "not available" | **BE + FE.** The sitemap worker stores the downloaded text of each sitemap file, including invalid XML, cut at `Analysis:Sitemap:MaxStoredSourceChars` (default 1,000,000; 0 = off). It's read through the new `GET .../sitemaps/{sitemapId}/source`. The Source XML tab shows it as text and offers a Download button, marked "(partial)" when the file was cut. Storing the source is best-effort and never fails the run. |

## Contracts (all additive)
- **Migration:** `V101__sitemap_sources.sql` adds the new table `dbo.seo_sitemap_sources` (FK to `seo_sitemap_audits` with `ON DELETE CASCADE`, unique on `sitemap_audit_id`). No existing table is changed.
- **New routes:** the three above.
- **New optional fields:** `auditCode`; `anchorText`, `altText`, `lastCrawledAt`; `severity`, `category`.
- **Interfaces:** `ISitemapAuditRepository` (`SaveSourceAsync`, `GetSourceAsync`), `ISitemapAuditService` (`GetSitemapSourceAsync`) and `IAuditHistoryService` (`ExportHistoryAsync`, `ExportSnapshotAsync`) gained members. `LifecycleFilter`, `LinksImagesAffected(PageDto)`, `CrawlHistoryItemDto` and `IssueLifecycleItemDto` gained optional parameters.

## Not verified here
- The SQL in gaps 2, 6 and 7 hasn't been run against a real SQL Server. Check it on staging (add to GAP-17): Recent Audit Runs numbers, the lifecycle filters and sorting, both CSV downloads, and Source XML after a sitemap re-run.
- The one-row tab bar hasn't been checked in a browser at 375, 768 and 1280 px.
- Old audits keep the old behaviour until they're analysed again: no anchor or alt text, and no stored sitemap source.
