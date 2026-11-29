# FE-ON-008 — Sitemap & Indexability Validation UI (notes)

## Routes
- `/on-page-seo/sitemaps` — dashboard (`SitemapsPage`), tab "Sitemaps" in the On-Page SEO sub-nav (after Links & Images).
- `/on-page-seo/sitemaps/:sitemapId` — Sitemap Detail. `/on-page-seo/sitemaps/issues/:issueId` — Sitemap Issue Detail.
- Context is in the URL: `websiteId`, `auditId`, `tab`, filters, `sitemap` (file chosen in the URL tabs), `dtab` (detail tab), `from` (dashboard query, so Back restores the tab and filters).

## API (BE-ON-008, `SitemapsController`)
Base `/v1/websites/{websiteId}/audits/{auditId}/sitemaps`. Types in `types/sitemap.ts` copy `Models/Sitemap/SitemapModels.cs`.

| Call | Path |
| --- | --- |
| Summary / comparison | `GET /summary`, `GET /comparison` |
| Run Analysis / Revalidate | `POST /validate` (whole audit, 202) |
| Sitemaps, detail | `GET /`, `GET /{sitemapId}` |
| URLs of one sitemap | `GET /{sitemapId}/urls` |
| Issues, detail | `GET /issues`, `GET /issues/{issueId}` |

## Bug fixed after first delivery
The first version was written against a drafted contract. The real summary has `processingStatus` (no `status`), so the page waited for a ready status that never arrived
and rendered nothing under the toolbar. Types, API, helpers and screens now follow the real DTOs.

## What the backend does not provide (and what the UI does instead)
| Story item | Backend | UI |
| --- | --- | --- |
| Export CSV | added by GAP-06 (`issues`, `urls`) | enabled on Issues, Sitemap URLs and Indexability; disabled on Sitemaps (see `GAP-06-NOTES.md`) |
| Download sitemap, Source XML | no endpoint | Source XML tab says it is not available; no Download action |
| Per-sitemap Revalidate | `validate` re-runs the whole audit | "Revalidate Sitemap" calls it and says so |
| Mark as Fixed / Ignore (This Run) | no status API for sitemap issues | shown disabled with the reason |
| Audit-wide URL / Indexability grids | URLs exist only per sitemap | both tabs show a "Sitemap file" chooser (default: first URL set with URLs) |
| Indexability HTTP-status filter | not accepted | filters: Indexability, Canonical Match, Crawl Discovery |
| Issue status / category filters | only search, severity, rule | those two filters are offered |
| Affected-URLs paging, status filter, export | issue detail returns one array (`affectedUrls`, `totalAffected`) | paged and searched on that array, with a "first N of M" note |
| Sitemap history, nested sitemaps, rule-level validation list | not provided | History says so; nested sitemaps come from the audit's file list (`parentSitemapId`); Validation shows the file-level result, rule findings are on Issues |
| Page Facts link for a sitemap URL | no `crawlPageId` | the URL opens in a new tab |
| Key Insights, percentages, trend | not provided | sentences/percentages are computed only from the backend's own counts (`buildInsights`, `shareText`); a null count (no crawl data) is shown as Unavailable, never zero; no trend figures |
| Primary sitemap | not provided | first top-level file discovered via robots.txt, else first top-level file |

## Other decisions
- **Create Fix Task** opens the existing Fix Center (`source=sitemaps`); no new task workflow.
- **Permissions**: inline `canChangeStatus(roles)` from Links & Images gates Run Analysis, Revalidate and Create Fix Task; the backend's 403 is still shown via `mdErrorMessage`.
- States are worded apart: *Unavailable* (no crawl/canonical data), *Not yet processed*, *Not discovered in crawl*, *Not crawled*; invalid or failed sitemaps get an error alert; partial runs (`CompletedWithErrors`) an info alert.
- View in robots.txt: shown only when the discovery source is robots.txt; it links to `/robots.txt` of the sitemap's host.

## Out of scope
Keyword mapping, content briefs, AI suggestions (the "Target Keyword Mapping" panel in the design), backend parsing, a new crawler.
Responsive behaviour reuses the existing `so-md` grids (charts and side panels stack below 1100px). Not yet checked in a browser at tablet/phone widths.
