# DG-OFF-005 / FE-OFF-005: Backlink Quality Scoring Engine UI

## Status
Implemented against an **assumed** BE-OFF-005 contract. No backend contract exists yet in `../SpocOrbit.Platform` (searched for `BE-OFF-005`, `BacklinkQuality`, `QualityScoring`, scoring rules/runs). Types in `src/types/backlinkQuality.ts` and calls in `src/api/backlinkQualityApi.ts` must be reconciled with the real contract together with the backend, as was done for DG-OFF-003/004.

## Assumed contract (all under `/v1/websites/{websiteId}/off-page/quality`)
| UI | Call |
|---|---|
| Dashboard (KPIs, bands, distribution, trend, model, setup progress, `capabilities`) | `GET /dashboard` |
| Score list (search, grade, risk, relevance, state, from/to, sort, page, pageSize) | `GET /scores` |
| Score detail (components, evidence, coverage, warnings) | `GET /scores/{scoreId}` |
| Rescore one backlink | `POST /scores/{backlinkId}/recalculate` (Idempotency-Key) |
| Scope preview (eligible / excluded / stale / missing evidence) | `POST /runs/preview` |
| Start scoring | `POST /runs` (Idempotency-Key) |
| Execution status | `GET /runs/{runId}` |
| Rules list / detail | `GET /rules`, `GET /rules/{ruleId}` |
| Create custom rule / new version | `POST /rules`, `POST /rules/{ruleId}/versions` (Idempotency-Key) |
| Enable / disable | `PUT /rules/{ruleId}/status` `{ enabled }` |
| History / change with snapshots | `GET /history`, `GET /history/{changeId}` |

Capabilities the UI reads from `dashboard.capabilities`: `run_scoring`, `rescore`, `rules_manage`, `filtered_scope`, `relevance_filter`. A control whose capability is missing is not rendered. Per-rule `allowedActions` (`version`, `enable`, `disable`) gate the rule row actions. `canEdit` comes from the Off-Page access decision, never from the browser.

## Decisions
- Own shell `features/offpage/quality/QualityShell` at `/off-page-seo/quality` (declared before `/off-page-seo`); a "Backlink Quality" tab was added to the Off-Page tab bar. `navLinks.ts`, the logo, header and sidebar are untouched.
- Tabs: Overview, Backlink Scores, Scoring Rules, History. "Score Explanation" is the details drawer (`/scores/:scoreId`, rendered over the list so refresh and back/forward work and filters are kept). Rule details/create/new-version is a drawer over the rules list (`/rules/new`, `/rules/:ruleId`, `?edit=1`). Execution details is `/executions/:executionId`.
- Missing is never zero: nullable API fields render "Unavailable"; component state `unavailable` / `not_applicable` renders as such with "Not calculable" contribution; evidence `unknown` is never shown as a pass. Averages and percentages exclude unscored and ineligible backlinks, which are listed separately.
- Spam & Risk (`kind: 'risk'`) is labelled "Risk signal · Higher score = greater risk", styled with the danger tone and its contribution reads "(risk)".
- Editing a rule calls the versions endpoint (new version); the form says so. Weight totals and normalization are validated by the server (422 text shown on the form), not duplicated in the browser.
- Wizard (3 steps, `Dialog`): one Idempotency-Key per dialog, single-flight submit, never claims completion. Execution page polls every 5 s only while queued/running, stops at a terminal status or on leaving the page.
- `DonutChart` / `EmptyBlock` are reused from `competitor/ui`; `useSingleFlight` from `competitor/hooks`. A new `Tabs`, `TrendChart`, badges and `InfoTip` live in `quality/ui.tsx`.
- Website/organization switches clear stale data (the Outlet is keyed `orgId:websiteId`). Rule changes and finished runs bump `version` so the dashboard and lists refetch.

## Open questions for BE-OFF-005
1. Real paths, field names and enum values (grade bands, run statuses, event types, component `kind`).
2. Is weight a percentage, and who validates the total (assumed server, 422)?
3. Does `filtered` run scope exist? (UI offers it only with `filtered_scope`.)
4. Are score history entries linked to a `scoreId` and do they carry component snapshots?
5. Does the rule `If-Match`/ETag apply to new versions (assumed no; a 409 shows a "changed by someone else" message)?

## Out of scope (noted only)
`DG-OFF-004-FE-NOTES.md` still says BE-OFF-004 is not implemented. `FORBIDDEN_EVENT` has no listener. `Pill` exists in three off-page modules.
