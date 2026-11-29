# DG-OFF-003 / FE-OFF-003 — Backlinks UI (frontend notes)

## What was built
- **Dashboard** `/off-page-seo/backlinks`: a tab of the Off-Page shell (`OffPageSeoPage` TABS, between Discovery & Crawl and Configuration). Intro, Quick Setup, Module Status (monitoring switch, plan, capabilities, Manage Plan), 6 KPI cards, Recent Backlink Checks, inline-SVG trend chart.
- **Other screens** use a new `BacklinksShell` (pathless layout route in `routes/AppRoutes.tsx`, own header + breadcrumbs, same 402/403/error gating as the Discovery shell):
  `extract` (4-step wizard) · `extractions/:extractionId` (polling) · `list` · `monitoring` · `checks` · `:backlinkId` (Overview / Verification Checks / History tabs) · `:backlinkId/checks` · `:backlinkId/history`.
- Code: `src/features/offpage/backlinks/`, API `src/api/backlinksApi.ts`, DTOs `src/types/backlinks.ts`, styles = the `.so-bl__*` block at the end of `layout.scss`. Generic hooks/filters/states are reused from `offpage/discovery` (`useAsync`, `useFilterParams`, `Filters`, `ListState`, `LoadErrorState`); `OffPagePager`, `RowMenu`, `Dialog`, `Toast` are reused as-is.

## Backend contract is ASSUMED (BE-OFF-003 is not implemented)
Only the V058 SQL schema exists. `types/backlinks.ts` and `api/backlinksApi.ts` follow that schema and the story's routes under `/v1/websites/{websiteId}/off-page/backlinks`. Reconcile before release (DTO names, enum casing, pagination caps, 200 vs 202). Facts the UI relies on:
- `GET overview` returns counts (distinct backlinks), `recentChecks` as **batches** (Total/Active/Lost/Broken/Status + display code), `trend` + `trendDays`, `monitoring`, `plan`, `capabilities`, `setupProgress` (`select_source` | `extract_verify` | `monitor`), `lastCheckedAt`.
- `GET extraction-sources` returns eligible discovery runs with `eligiblePages`. The discovered-page picker reuses DG-OFF-002 `listDiscoveredPages` (status `crawled`).
- `POST extractions` and `POST {id}/checks` accept `Idempotency-Key` and return the queued record. `GET/PUT monitoring` supplies `frequencyOptions` (no frequency is hardcoded).
- Sort values: `sourceUrl`, `anchorText`, `status`, `firstSeenAt`, `lastCheckedAt`, prefixed `-` for descending.

## Decisions (from the approved plan)
- Quick Setup follows the design (3 steps). No dashboard sub-tab bar. Trend title uses the API's `trendDays`.
- The shared shell's "Last sync: —" is untouched; the dashboard shows "Last checked …" only when the API returns it.
- Disabling monitoring asks first (existing `Dialog`); records and history are kept. Enabling saves immediately.
- A transient check failure (`error`) reads "Unavailable", `blocked` reads "Blocked"; neither is worded as the link being lost. A queued extraction/check is never shown as complete.

## Not built (no backend contract in the story)
Exclude/include, bulk verify (so no row checkboxes), export, extraction cancel/retry/resume, include/exclude patterns in extraction settings, a selectable trend range.

## Not changed
Logo/brand, sidebar (`navLinks.ts`), global header, `api/client.ts`, auth, DG-OFF-002 files, other modules.

## Pre-existing items noted, not touched
Off-Page overview marketing copy and "Last sync: —" placeholder.
