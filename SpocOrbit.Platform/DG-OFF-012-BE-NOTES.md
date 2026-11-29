# DG-OFF-012 — SEO-to-Lead Intelligence & ROI (backend slice 1)

## Delivered
- **V076__roi_reconcile.sql** (V074 untouched): FKs to campaigns/items, unique live cost reference, `Paid` needs `paid_at`, value needs currency, organic search can never be Attributed/Assisted.
- **Costs**: `/api/v1/websites/{websiteId}/off-page/roi/costs` list/get/create/update (If-Match) and actions `approve`, `reject`, `commit`, `mark-invoiced`, `mark-paid`, `cancel`. `commit` is an addition to the story's routes (otherwise `Committed` is unreachable).
- **ROI reads**: `dashboard`, `analysis`, `campaigns/{id}/analysis`, `campaign-performance`, `snapshots`, `snapshots/{id}`, `metric-definitions`; **write**: `recalculate` (stores a new versioned snapshot, history kept).
- Single pure calculator `RoiCalculator` (version `roi-1.0`).
- Added for the SPA: `GET status` (permissions by role + what this release supports), `GET referral-traffic` (referral-channel events only; unavailable, not zero, without events), `GET costs/summary` (per status and currency, never merged), cost `search` filter, campaign name/status on costs, snapshot `version` and campaign name.

## Decisions
- Cost lines are the source of truth for actuals; the DG-OFF-010 campaign budget stays a cap and is never added to them.
- Eligible-cost basis: `actual` (Paid, default) or `committed` (Committed + Invoiced + Paid). Stored with each snapshot.
- Placement/Partnership costs cannot be approved, committed, invoiced or paid until the DG-OFF-010 campaign is approved/running/completed (read-only check; no competing approval flow).
- Only `Attributed` + `Referral` events count as leads/qualified/conversions/revenue. Revenue comes only from `RevenueRecorded` events with value + currency. No events => counts are NULL with a reason, never 0.
- Several currencies and no currency filter => money metrics blocked (no exchange-rate source exists).
- Dates are inclusive UTC days (no organization reporting timezone yet). Entitlement: `offpage_seo` (unmetered, like all OFF-* tickets).
- Prospect/backlink FKs not added (keys not re-verified); consistency is service-level.

## Added in slice 2
- **V078** (`off_page_roi_settings`, `off_page_roi_reports`): per-website attribution model and stored CSV report files.
- `GET leads` (events by tab/status/channel; lead and contact ids returned **masked only**), `GET|PUT attribution/settings` (If-Match; only the model is editable, the window, referral inclusion, verified-evidence rule and organic exclusion are fixed policy), `GET reports/columns`, `GET reports`, `GET reports/{id}`, `POST reports` (CSV, Idempotency-Key, formula-injection safe, unavailable values written as "Not available"), `GET reports/{id}/download`.
- The saved attribution model is the default model whose events count in ROI analysis, dashboard and snapshots (a request can override it).
- `integrations` (list), `integrations/{provider}/connect`, `integrations/{id}/validate|sync|disconnect`, `sync-runs` (list/get/retry): the contract exists but **no provider connector exists**, so the list is empty, connect is refused as an unsupported provider and every id is 404. A real GA4/HubSpot connection needs provider credentials/OAuth apps, a credential store, a sync worker and a run table.

## Still not built
Real provider connectors and sync, attribution event ingestion, time-series and per-source breakdowns for the dashboard charts, PDF/XLSX export, notifications, replacing the `referral_leads_roi` placeholder in `CampaignService.BuildMetrics`.
