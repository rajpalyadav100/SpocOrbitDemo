# DG-OFF-007 / FE-OFF-007: AI Backlink Opportunity Discovery UI

## Status
Implemented against an **assumed** BE-OFF-007 contract. No backend contract exists in `../SpocOrbit.Platform` (it has notes only up to DG-OFF-005). Types in `src/types/opportunities.ts` and calls in `src/api/opportunitiesApi.ts` must be reconciled with the real contract together with the backend, as was done for DG-OFF-003/004. Builds and tests were **not run** as part of this change.

## Assumed contract (all under `/v1/websites/{websiteId}/off-page/opportunities`)
| UI | Call |
|---|---|
| Dashboard (KPIs, bands, by-type, trend, sources, setup, recent runs, `capabilities`) | `GET /dashboard` |
| Wizard configuration (context, types + support, target pages, competitors, limits, supports, warnings, usage) | `GET /configuration` |
| Start / list / details / cancel / retry run | `POST /runs` (Idempotency-Key), `GET /runs`, `GET /runs/{id}`, `POST /runs/{id}/cancel`, `POST /runs/{id}/retry` |
| Opportunity list / details / revise | `GET /items`, `GET /items/{id}`, `PUT /items/{id}` |
| Accept / reject | `POST /items/{id}/decision` `{ decision, reason? }` (Idempotency-Key) |
| Assign + priority, owners | `PUT /items/{id}/assignment`, `GET /owners` |
| Outreach queue (status pills + counts) | `GET /outreach` → paged rows + `counts` `{ all, pending, sent, replied, converted }` |
| Outreach handoff / remove | `POST` / `DELETE /items/{id}/outreach` |
| Notes (list / add) | `GET /items/{id}/notes`, `POST /items/{id}/notes` `{ text }` (capability `notes`; adding needs edit access) |
| Rescore, score breakdown | `POST /items/{id}/rescore`, `GET /items/{id}/score` |
| Evidence (one / all) | `GET /items/{id}/evidence`, `GET /evidence` |
| Duplicates tab (one row per primary: count, match %) | `GET /duplicates` |
| Duplicate group with its pairs | `GET /duplicates/{groupId}` |
| Pairs (details drawer), resolve a pair | `GET /duplicates/pairs`, `POST /duplicates/pairs/{pairId}/resolve` `{ resolution }` |
| History tab (runs: date, opportunities = `candidates`, status, duration from start/completion) | `GET /runs` |
| History (one / all) | `GET /items/{id}/history`, `GET /history` |
| Settings | `GET` / `PUT /settings` |

Capabilities read from `dashboard.capabilities`: `start_discovery`, `cancel_run`, `retry_run`, `decide`, `revise`, `assign`, `outreach`, `rescore`, `resolve_duplicates`, `merge_duplicates`, `history`, `settings`, `settings_edit`. A control whose capability is missing is not rendered. Per-row `allowedActions` (`accept`, `reject`, `revise`, `assign`, `outreach`, `remove_outreach`, `rescore`) and per-pair `allowedResolutions` gate row actions. `canEdit` comes from the Off-Page access decision.

## Decisions
- Own shell `features/offpage/opportunities/OpportunityShell` at `/off-page-seo/opportunities` (declared before `/off-page-seo`); an "Opportunity Discovery" tab was added to the Off-Page tab bar. `navLinks.ts`, the logo, header and sidebar are untouched.
- Tabs: Overview, Opportunities, Evidence, Duplicates, Outreach, History, and Settings only with the `settings` capability. Details open as a drawer over the list (`/:opportunityId`, so filters, refresh and back/forward are kept); `/:id/evidence` and `/:id/score` are full pages sharing `EvidencePanel` / `ScorePanel` with the drawer tabs.
- Missing is never zero: nullable fields render "Unavailable"; score dimensions in state `unavailable` render as such; evidence is never inferred.
- "Opportunity Score" is always labelled as such and never mixed with the DG-OFF-005 backlink quality score. "Verified backlink" appears only for lifecycle `converted` / a returned `conversion` linking to the DG-OFF-003 record. There is no manual "acquired" action.
- Mark for outreach is described as a status/handoff only; no copy implies an email or campaign.
- Wizard (full page, 5 steps): one Idempotency-Key per wizard, single-flight submit, then run ID and a link to details; completion is never claimed. Run page polls every 5 s only while queued/running, stops at a terminal status or on leaving.
- Reused, not copied: `Pill`, `InfoTip`, `Tabs`, `KpiCard`, `ExternalUrl`, `RunStatusBadge`, `Unavailable` (quality/ui); `DonutChart`, `EmptyBlock`, `useSingleFlight` (competitor); `Filters`, `ListState`, `LoadErrorState`, `useAsync`, `useFilterParams` (discovery); `OffPagePager`, `RowMenu`.
- Website/organization switches clear stale data (the Outlet is keyed `orgId:websiteId`). Mutations bump `version` so dashboard, list, detail, evidence and score refetch.

## Contract additions from the approved designs
- List rows carry `source` (how it was found) and `evidenceUpdatedAt`; the list accepts `evidence=available`. Used by the Evidence tab (one row per opportunity with its evidence count).
- `GET /duplicates` returns groups (`primary`, `duplicateCount`, `matchPercent`, `status`); the side-by-side review is its own page at `/opportunities/duplicates/:groupId`.
- The Duplicates action reads "View & Merge" only with the `merge_duplicates` capability, otherwise "View & Resolve".

- `OutreachState` gains `status` (`pending|sent|replied|converted`), `lastActionAt` and `nextStep`. `sent`/`replied` must come from an outreach/campaign integration and `converted` only from a DG-OFF-003 verified backlink; the UI never derives them.

- `GET /configuration` may also return `topics` (options for the Industry / Topic dropdown; free text when absent) and `estimatedDuration` (shown as "Estimated time" only when provided). Type names follow the designs: Guest Post, Resource Page, Directory Listing, Broken Link, Competitor Gap, Unlinked Mention, Partnership.
- The wizard has four steps (Website, Types, Filters, Review). Target pages, competitors, language, lookback, max results and "include dismissed" sit under "More options" in step 3. "Minimum Quality Score" maps to `filters.minRelevance`.

## Contract additions from designs 9-16
| UI | Call / capability |
|---|---|
| Edit Opportunity (status field) | `PUT /items/{id}` accepts `lifecycle` (`new`\|`in_review` only); shown with `change_status` |
| Mark for Outreach (template, contact email, message) | `GET /outreach/options`; `POST /items/{id}/outreach` accepts `templateId`, `contactEmail`, `message`. Capability `outreach_details`. Stored with the handoff; never sent |
| Bulk Actions | `POST /items/bulk` `{ ids, action: accept\|reject\|outreach\|priority\|status, priority?, lifecycle?, reason? }` → `{ succeeded, failed[{id,reason}] }`. Capability `bulk` (row checkboxes appear only with it) |
| Merge Duplicates | `POST /duplicates/{groupId}/merge` `{ pairIds }`. Capability `merge_duplicates`; pair must allow `merge` |
| Settings popup | `GET/PUT /settings` may include `schedule`, `scheduleOptions`, `autoRemoveDuplicates`, `autoScore`, `notifyOnCompletion`; each control appears only when present. `settings_edit` to save |
| Toasts | Shared `showToast` gained an optional variant (success / info / warning / error); existing callers are unchanged |

Delete Opportunity (design 14): `DELETE /items/{id}`, shown only with capability `delete` and `allowedActions` containing `delete`. This conflicts with the story's rule to preserve dismissed records, evidence and history, so it is hidden unless the backend deliberately offers it; the dialog points users to Reject instead.

Not built: **Add Opportunity** (manual creation). Design 9 is titled "Add / Edit" but only the Edit form is drawn, no Add button appears in any frame, and the story has no manual create. The "You'll be notified" wording was dropped from the Discovery-started toast because nothing confirms a notification is sent.

## Dependencies recorded (controls omitted until BE-OFF-007 supports them)
- **Notes field in Revise**: not in the contract. The Notes tab exists (design 7) but appears only with the `notes` capability.
- **Bulk actions / row checkboxes**: no bulk endpoint assumed, so none are shown.
- **Discovery-source list filter**: no source options endpoint; omitted. Country/language filters use the same static lists as FE-OFF-001.
- **Manual seed domains/URLs**, **handoff destination/campaign picker**, **reset to defaults**: not in the contract; omitted.
- Merge is offered only when a pair's `allowedResolutions` includes it and `merge_duplicates` is granted.

## Open questions for BE-OFF-007
1. Real paths, field names and enum values (lifecycle, qualification, run statuses, evidence modules/roles, score dimensions).
2. Score band definitions (the dashboard returns them as text in `bands`; the UI shows "Band not documented" when absent).
3. Is `GET /evidence` (website-wide) supported? The Evidence tab needs it.
4. Is Settings in R1 (`settings`, `settings_edit` capabilities)?
5. Does retry create a new run id (assumed yes)?

## Touched outside the module
`routes/AppRoutes.tsx`, `routes/routeTitles.ts` (+ test rows), `features/offpage/OffPageSeoPage.tsx` (tab) and `styles/layout.scss` (one scoped block). `OffPageSeoPage.test.tsx` expected tab count raised to 11 (it was already stale after FE-OFF-006 added a tab).

## Out of scope (noted only)
`FORBIDDEN_EVENT` has no listener. `Pill` still exists in three off-page modules; this module reuses the quality one. The mockup's "Complete Flow" footer strip and its sample numbers are not built (no data source; decorative).
