# DG-ON-012 FE Flow 1 — Page Performance & Core Web Vitals

## Status
Implemented against an **assumed** BE-ON-012-F1 contract (the contract was not supplied). Not built, tested or linted in this pass (no build/test run requested).
Confirm the contract below, then adjust `src/types/performance.ts` and `src/api/performanceApi.ts` together (they are the only two files that know the shapes).

## Routes
- `/on-page-seo/performance` — tabs via `?tab=` (overview, pages, core-web-vitals, recommendations, reports, schedule, settings).
- `/on-page-seo/performance/pages/:pageId` — detail, tabs via `?tab=` (overview, metrics, issues, recommendations, history).
- Context lives in the URL: `websiteId`, `auditId`, `tab` and every filter (`q, device, source, type, status, metric, sort, dir, page, size, range, view, series`).
  Changing tab clears the previous tab's filters; website and audit are kept. The detail URL carries website and audit, and "Back to Pages" returns to them.

## Assumed API (`/v1/websites/{websiteId}/performance/...`)
| Operation | Call |
|---|---|
| Overview | GET `overview?auditId&range` |
| Audits | GET `audits`, GET `audits/{id}`, POST `audits` (`Idempotency-Key`; body `{device?, pageId?}`) |
| Pages | GET `pages` (auditId, search, device, source, measurementType, status, metric, sort, direction, pageNumber, pageSize), GET `pages/export` (CSV blob), GET `pages/{id}` |
| Page tabs | GET `pages/{id}/metrics`, `pages/{id}/history`, `pages/{id}/issues` |
| Core Web Vitals | GET `core-web-vitals` (auditId, pageId, device, measurementType, from) |
| Recommendations | GET `recommendations`, POST `recommendations/generate`, POST `recommendations/{id}/explain` (AI guidance) |
| Settings / schedule | GET/PUT `settings`, GET/PUT `schedule` |
| Reports | GET `reports` (items + reportTypes + formats + canGenerate/canDownload), POST `reports`, GET `reports/{id}/download` |

Assumptions that matter: the **rating is server-side** (never recomputed here); `auditId` is a **performance audit run** (own list and status), not a crawl job id;
settings/schedule/report responses carry the plan limits and permission flags (`crawlLimitMax`, `allowedFrequencies`, `maxRecipients`, `canEdit`, `canGenerate`, `canDownload`).

## Decisions
- No Redux slice; page-local `useRequest` / `useWebsiteData` (CLAUDE.md).
- Missing metric = `Unavailable` + the provider's reason, never 0 (`metricValueText`, `MetricCard`, `MetricCell`).
- Lab and Field are never merged: separate tables on the overview; one trend line per device + measurement + source (Lab solid, Field dashed) in `PerfTrendChart`.
- Rating, priority and Lab/Field are text with a glyph or border style, not colour alone. Charts have `role="img"` + a long label + a hidden data table.
- Audit start: one at a time (button disabled while starting or running), `Idempotency-Key` reused on retry, progress polled every 3 s from the server's `progressPercent`.
- Settings and Schedule use the `recommendations/SettingsTab` pattern (draft/saved, `validate()`, dirty guard); plan limits come from the server and are validated before save.
- Reports are built into the Reports tab with the performance report types. **There is no Report Center in this repo** (only `monitoring/ReportsPage`, a weekly-report viewer), so this tab calls performance-scoped report endpoints. Re-point it if a shared Report Center API is confirmed.

## Not built (needs a decision)
- **Fix Plan** (Create / Add to Fix Plan, Fix & Implement, Implementation tracking, Before/After in the designs): the story gives no contract. `PerfOverview.fixPlanSupported` is typed but unused.
- Sidebar entry: none needed (in-module tab). Report Center and scheduler reuse: see above.
- Unauthorized states rely on 403 text (`perfErrorMessage`) and the server permission flags; there are no route guards.

## Reuse
`OnPageHeader`, `WebsiteGate`, `WebsiteSelector`, `RecTabs`, `useRequest`, `FactsPagination` / `FilterSelect` / `SearchBox`, `recommendations/formControls`,
`useUnsavedGuard`, `saveBlob`, `copyText`, `newIdempotencyKey`, `Dialog`, `ProgressBar`, `ChipInput`, `.so-skeleton`, `.so-table`, `.so-crawl__svg`. New styles are scoped under `.so-pp` in `layout.scss`.
