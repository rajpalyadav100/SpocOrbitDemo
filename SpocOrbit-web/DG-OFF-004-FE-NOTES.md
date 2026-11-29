# DG-OFF-004 / FE-OFF-004 — Competitor Intelligence UI (frontend notes)

## What was built
- **Entry:** `Competitor Intelligence` tab in the Off-Page tab bar (`OffPageSeoPage` TABS, after Backlinks). It opens its own shell, like Discovery.
- **Shell** `CompetitorShell` at `/off-page-seo/competitor-intelligence` (own header, breadcrumbs, website selector, 402/403/error gating, tab bar, Run Analysis, Last Analysis only when the API returns it). The Outlet is keyed by org + website so nothing stale survives a switch.
- **Routes** (static before `:param`): `` (overview) · `competitors` · `competitors/new` · `competitors/:id/edit` · `competitors/:id` · `comparison` · `link-gaps` · `link-gaps/:gapId` · `analysis-history` · `analyses/:analysisId` · `settings`.
  `new` and `:id/edit` render the list with the Add/Edit **drawer** open, so direct URL and refresh work.
- Code: `src/features/offpage/competitor/`, API `src/api/competitorApi.ts`, DTOs `src/types/competitor.ts`, styles = the `.so-ci__*` block at the end of `layout.scss`. Hooks/filters/states reused from `offpage/discovery`; `OffPagePager`, `RowMenu`, `Drawer`, `Dialog`, `Toast`, `ChipInput`, `Field` reused as-is. Badge/KPI/table classes reused from `.so-bl__*`/`.so-opseo__*`.

## Backend contract is ASSUMED (BE-OFF-004 is not implemented)
Base `/v1/websites/{websiteId}/off-page/competitor-intelligence`: `overview`, `profile/analyze`, `competitors` (+`/{id}`, `/{id}/status`, `/{id}/backlinks`), `common-domains`, `suggestions` (+`/{id}/dismiss`), `analyses` (+`/{id}`, `/{id}/refresh`), `comparison`, `link-gaps` (+`/{id}`, `/{id}/status`), `settings`. Reconcile DTO names, enum casing, sort keys and 200-vs-202 before release. Facts the UI relies on:
- Every metric is `number | null`; null renders "N/A" (read as "Not available"), never zero.
- `overview.capabilities` lists supported actions (`run_analysis`, `suggestions`, `archive`, `profile_analysis`, `refresh_analysis`, `settings`). **A control is rendered only when its capability is listed**; the Settings tab is hidden unless `settings` is listed.
- `overview.setupProgress` codes: `manage_competitors`, `run_analysis`, `view_comparison`, `explore_link_gaps`.
- Link-gap `allowedTransitions` drives Qualify / Mark In Progress / Dismiss. `acquired` is never sent by the UI; it is shown as Acquired only when `verifiedBacklinkId` (DG-OFF-003) is present, otherwise as "Awaiting verification".
- `POST analyses` / `refresh` / `profile/analyze` / `competitors` accept `Idempotency-Key` and return the queued record.

## Decisions
- **No "Acquire Link" button** (design shows one; no backend workflow). Rows have "View Gap Details" and the allowed status actions.
- Industry/Category is a free-text field (no reference-data API for a dropdown).
- Comparison has no Run/Refresh button: the API reads stored analysis results. Chart metric (referring domains vs backlinks) is a client-side switch over values the API already returns.
- Archive asks first with the existing `Dialog` (CLAUDE.md says destructive actions have no confirm; DG-OFF-003 already confirmed disabling monitoring, so the precedent exists). Deactivate/activate do not ask.
- Analysis details poll every 5 s while queued/running and stop at a terminal status or on leaving the page.
- Charts are inline SVG with an `aria-label` summary and a visually hidden data table; status is icon + text.
- Quality column and Quality filter exist, but the Quality column shows only when at least one returned gap has a score.

## Not built (no backend contract in the story)
Comparison pagination (rows are bounded by the selection), outreach hand-off from a gap, bulk actions, export, analysis cancel.

## Not changed
Logo/brand, sidebar (`navLinks.ts`), global header, `api/client.ts`, auth, DG-OFF-001/002/003 files, other modules. One existing assertion was updated: `OffPageSeoPage.test.tsx` expects 8 tab links instead of 7.

## Pre-existing items noted, not touched
Off-Page overview "Last sync: —" placeholder.

## Not verified
Typecheck, lint, build and tests were not run in this change (requested). Run `npm run typecheck`, `npm run lint`, `npm test` before merging.
