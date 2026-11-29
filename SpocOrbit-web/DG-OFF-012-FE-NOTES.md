# DG-OFF-012 / FE-OFF-012 — SEO-to-Lead Intelligence & ROI (frontend notes)

## What was built
Module `src/features/offpage/roi/` with its own shell (`RoiShell`) at `/off-page-seo/roi/*`, reached from a new "SEO-to-Lead ROI" tab in the Off-Page SEO page. The sidebar, header, logo and menu order are untouched (the sidebar has a single flat Off-Page SEO item; `navLinks.test.ts` asserts its order).

Routes: overview, `campaign-performance`, `referral-traffic`, `leads-conversions`, `costs`, `analysis`, `attribution`, `snapshots`, `integrations`, `integrations/sync-history`, `reports`.

Global filters (date range / custom, campaign, currency) live in the URL (`range`, `from`, `to`, `campaignId`, `currency`) next to `websiteId`, are kept on in-module navigation, and are cleared when the website changes.

## Backend alignment (current)
The frontend is now aligned to the real BE-OFF-012 backend (`../SpocOrbit.Platform/DG-OFF-012-BE-NOTES.md`). `src/api/roiApi.ts` is the only place backend shapes (PascalCase statuses, flat nullable figures + `unavailableMetrics`) are mapped into the screen types, so a missing figure stays null with its reason.
Served by the backend: `status`, `dashboard`, `campaign-performance`, `referral-traffic`, `costs` (list, `summary`, create, update with If-Match, actions `approve|reject|commit|mark-invoiced|mark-paid|cancel`), `analysis`, `campaigns/{id}/analysis`, `snapshots` (+ `recalculate`).
Also served: `leads`, `attribution/settings` (only the model is editable), `reports` (CSV export + download), and `integrations` / `sync-runs`. Integrations and Sync History are empty because no provider connector exists yet (the backend refuses to connect); the dashboard charts that need a time series or per-source breakdown stay empty.
Behaviour notes: new costs always start as Estimated (the status field is not sent); cost activity is derived from the cost's own recorded dates; campaign-performance search/sort/paging runs client-side (the backend returns up to 50 campaigns); campaign item picker is removed from the cost form (no item picker/endpoint yet).

## Original assumed contract (superseded, kept for reference)
Base `/v1/websites/{websiteId}/off-page/roi`. Types are in `src/types/roi.ts`, calls in `src/api/roiApi.ts`.
`status`, `dashboard`, `integrations` (+ `{provider}/connect`, `{id}/validate|sync|disconnect`), `sync-runs` (+ retry), `campaign-performance`, `referral-traffic`, `leads`, `costs` (+ `{id}/actions`, `{id}/activity`), `attribution/settings`, `analysis`, `analysis/campaigns/{id}`, `snapshots` (+ `{id}/recalculate`), `reports` (+ `columns`, `{id}/download`).
The `status` response is the capability source: permissions, supported features, currencies, report formats, attribution models, allowed cost statuses and the campaign list. A control is hidden or disabled with a reason when the API does not support it.

## Dependency register (controls that depend on the backend)
- Currency filter: shown only when `supports.currencyFilter` and `currencies` is non-empty. No conversion is ever done client-side.
- Export / reports: disabled unless `supports.export`, `canExport` and at least one format.
- Snapshot recalculation: needs `supports.recalculation` and `canRecalculate`.
- Opportunities tab and country traffic: shown only when listed in `supportedTabs` / `supportedViews`.
- Sync schedule configuration: not built (`supports.syncSchedule` is reserved).
- Paid placement approval (DG-OFF-010): `CostEntry.placementApproval` must be supplied by the cost API. The UI hides approve / invoice / pay until it is `approved`; the server remains the enforcer.
- OAuth connect: `connect` is expected to return `authorizationUrl`; the browser is sent there. The callback/return flow is the existing provider flow.
- Campaign detail link goes to DG-OFF-010 (`/off-page-seo/campaigns/:id`).

## Decisions
- Page-local data (`useAsync`, URL filters, job polling); no Redux slice (per CLAUDE.md).
- Only active sync/report job ids are polled (`useJobPolling`), every 5 s, stopped at a terminal state or on unmount.
- `types/index.ts` was not changed: several new names (for example `SyncStatus`, `CostType`) could collide with existing re-exports, so the module imports `types/roi` directly (as the monitoring module does).
- Charts are inline SVG with axis labels, legend and a table alternative.

## Not covered
Visual pixel-matching of the reference image was not verified in a browser (no build/run was requested). Layout follows the reference structure (KPI row, three charts, tables, workflow strip) using existing tokens.

## Design sheet pass (pop-ups, states, tabs)
- Routes from the design sheet redirect (query kept) to the canonical pages: `overview`, `campaigns`, `referral`, `leads`, `insights`.
- Tabs follow the design (Overview, Campaign Performance, Referral Traffic, Leads & Conversions, Costs, ROI, Attribution, Integrations, Reports). Snapshots and Sync History are linked from the ROI and Integrations pages.
- Pop-ups built: Connect New Data Source, Add / Edit Cost, Attribution Settings (edit), Export Report, Run Attribution Now, Schedule Attribution. Costs have status tabs; Integrations has a Connected Sources table; ROI has "ROI by Campaign".
- **Run Attribution Now and Schedule Attribution have no backend endpoint**: the pop-ups are shown, their submit is disabled with the reason. Connect New Source cannot complete until a provider connector exists (the backend refuses it and the error is shown). Property ID, auto-sync, and the PDF/Excel/"include" options in the design are not offered (no backend support). Export is CSV only.
- No Delete Cost: the backend only cancels costs (Cancel dialog with reason).
- Per-page styles are in `src/styles/roi/` (`_base`, `_states`, `_dialogs`, one file per page), registered in `styles/index.scss`.
