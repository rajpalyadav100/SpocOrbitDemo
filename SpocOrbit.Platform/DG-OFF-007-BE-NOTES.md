# BE-OFF-007 - AI Backlink Opportunity Discovery (backend notes)

Nothing was built or run for this ticket (per instruction). Compile and test before merging.

## What was built
- **Schema**: V065 (`V065__Backlink_Opportunity_Discovery_Database_Schema.sql`) already created `off_page_opportunities`, `_evidence` and `_scores` and is not edited. New `V067__opportunity_runs_and_dedupe.sql` (V066 is taken by DG-OFF-008) adds `off_page_opportunity_runs` (execution record; unique active slot per website; unique idempotency key) and columns on `off_page_opportunities`: `dedupe_key`, `suggested_approach`, `target_match_rationale`, `target_match_confidence`, `outreach_status/_marked_at/_marked_by`. A filtered unique index on `(website_id, dedupe_key)` covers **active** rows only.
- **Domain**: `Domain/OffPage/OpportunityValues.cs` (persisted string vocabularies matching the V065 CHECK constraints).
- **Application**: `OpportunityService` (review lifecycle, write side), `OpportunityDiscoveryService` (queue/read/cancel runs), `OpportunityExecutionService` (worker body), `OpportunityUiService` (the web UI contract, facade over the first two; reads + actions in the UI vocabulary), pure `Opportunities/OpportunityEngine` (dedupe key, target matching, scoring policy v1), `Opportunities/OpportunityUiMapper` (persisted <-> UI vocabulary), `OpportunityOptions` (`OffPage:Opportunity`), 19 CQRS use cases.
- **Infrastructure**: Dapper `OpportunityRepositories.cs` (opportunity, run, read-only source repositories); DI in `BuilderExtensions.cs`.
- **WebApi**: `OffPageOpportunitiesController` and `OpportunityDiscoveryWorker` (`OffPage:Opportunity:Runner`, `Enabled`, scope per iteration, atomic claim, stale re-queue with 3 attempts).

## API (reconciled with the web app, SpocOrbit-web/src/api/opportunitiesApi.ts)
Routes are the story's `/api/websites/...` adapted to `/api/v1/websites/{websiteId}/off-page/opportunities/...` and to the web app's paths. Reads need `OrgMember`, writes `OrgAdmin`.

| Route | Notes |
|---|---|
| `GET dashboard`, `GET configuration`, `GET owners` | UI shape (kpis, bands, byType, trend, sources, setupProgress, recentRuns, capabilities) |
| `POST runs` (202, Idempotency-Key), `GET runs`, `GET runs/{id}`, `POST runs/{id}/cancel` | cancel only while queued |
| `GET items`, `GET items/{id}`, `PUT items/{id}` | server-side search/filter/sort/paging; revise (type change not supported) |
| `POST items/{id}/decision` | `accept` (qualify) / `reject` (dismiss, reason required) |
| `PUT items/{id}/assignment` | `{ ownerId, priority }` |
| `POST` / `DELETE items/{id}/outreach` | flag only, no email |
| `POST items/{id}/rescore`, `GET items/{id}/score` | rescore is synchronous (no run record); the response is a completed run-shaped acknowledgement |
| `GET items/{id}/evidence`, `GET evidence`, `GET duplicates` | paged; duplicates are read-only pairs |
| `POST items/{id}/verify-conversion` | not called by the UI yet |

**Advertised capabilities** (`dashboard.capabilities`): `start_discovery`, `cancel_run`, `decide`, `revise`, `assign`, `outreach`, `rescore`. **Not supported, so not routed or advertised** (the UI hides them): run retry, history (`/history`), settings (`/settings`), duplicate resolve/merge. Per-row `allowedActions` are empty for non-owner/admin callers.

## Vocabulary mapping (persisted -> UI)
`competitor_link_gap` -> `competitor_gap`; priority `critical` -> `high`; qualification `needs_validation` -> `pending`; lifecycle: discovered -> `new`, under_review -> `in_review`, qualified/in_progress -> `qualified`, any active prospect with the outreach flag -> `marked_for_outreach`, converted -> `converted`, dismissed/expired/unavailable -> `dismissed` (the latter two are never set yet). Run status `partial` -> `partially_completed`. Evidence module `discovery` -> `crawl`.

## Scope decisions
- **Only `competitor_link_gap` (UI `competitor_gap`) is discoverable.** It reads DG-OFF-004 `off_page_competitor_link_gaps` (read-only, nothing copied). Other types are accepted but reported in the run warnings as unavailable and in the configuration as `supported: false`; no candidates are fabricated.
- **AI gateway deferred** (classification is deterministic here; the metering feature code is an open question). **DG-OFF-006 strategy is not integrated** (reported `unavailable` in sources and run warnings).
- The run's selected target pages are ignored (the engine matches automatically); `competitorIds: "all"` means every eligible competitor. Competitor names, decision actors and backlink URLs are not resolved (null).
- Handoff statuses `handed_off` / `removed` are not tracked: only `pending` (marked) exists.
- The dedupe key is `SHA-256(type | normalized domain | normalized target URL)` set at discovery; revising the target later does not change it.

## Definitions
- **Active** = discovered, under_review, qualified, in_progress. Converted counts only rows with `acquired_backlink_id` (a verified DG-OFF-003 backlink). `kpis.total` is the active count.
- **Score bands** (active, scored): high >= 75, medium 50-74.99, low < 50; unscored have no overall score. Priority from score: critical >= 90, high >= 75, medium >= 50, low < 50 (unknown keeps `medium`).
- **Duplicate** = another active opportunity of the same website with the same normalized domain and type. Nothing is merged or deleted.
- **Scoring policy v1**: relevance (0.35), link-quality potential (0.25), target-page fit (0.20), evidence confidence (0.20), averaged over available dimensions with re-normalised weights (missing = NULL, never zero). Effort and risk are adverse (lower is better), stored NULL because no evidence supports them for link gaps. A score never implies a guaranteed backlink.
- **Conversion**: the backlink must be in the same organization and website (else 404), status `active`/`redirected` with a `last_checked_at`, the same referring domain, and the opportunity's target page when set (else 422).

## Assumptions / risks
- `off_page_backlinks.source_domain` is stored in the form produced by `DiscoveryPolicy.NormalizeDomain`.
- Competitor ids in a run request are not pre-validated; the gap query filters by organization and website, so foreign ids return no rows.
- Unknown relevance/quality cannot satisfy a minimum threshold, so such gaps are skipped (counted as skipped).
- Known pages for target matching come from the website's own DG-OFF-003 backlink targets; there is no page inventory source yet.
- The duplicates endpoint loads each pair's two rows individually (page size <= 100); fine for current volumes.
- The SQL (Dapper) was never run; the first dashboard run failed on an aggregate over a subquery, which is fixed. Expect to exercise each route once.
- Pre-existing, not changed: duplicate V065 file names (ordinal order is fine), strategy persistence unwired.
