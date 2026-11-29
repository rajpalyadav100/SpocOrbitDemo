# BE-OFF-006 — AI SEO Research and Strategy Agent (backend notes)

## What was built
Strategies, recommendations ("items") and generation runs on top of DG-OFF-002..005. A request only creates rows and returns 202; `StrategyRunnerWorker` claims the run and calls the existing AI client.
Routes: `api/v1/websites/{websiteId}/off-page/...` (`OffPageStrategiesController`). Schema: V064 (unchanged) + `V065__strategy_runner_and_decisions.sql`.

## Source-to-input mapping (strategy context, `StrategyContextAssembler`)
| Input | Source | Reference id | Class |
|---|---|---|---|
| Business description, industry, country, language | `off_page_website_settings` via `IWebsiteProfileRepository` | `profile:website` | verified (user supplied) |
| Competitor link gaps | `off_page_competitor_link_gaps` via `ICompetitorAnalysisRepository.ListGapsAsync` (open gaps only) | `gap:{id}` | inferred (candidate, never an acquired link) |
| Verified backlinks | `off_page_backlinks` (status active) via `IBacklinkRepository.ListAsync` | `backlink:{id}` | verified |
| Quality scores | `off_page_quality_scores` (completed) via `IQualityScoreRepository.ListAsync` | `quality:{id}` | verified |
| Existing / rejected recommendations | `off_page_strategy_items` of the same strategy | titles only | used to avoid repeats |
Each reference keeps its observation time. Missing or stale (> `StrategyOptions.StaleEvidenceDays`) sources become caveats. DG-OFF-002 discovery evidence is reached through the backlink and gap records that already cite it; no crawl data is copied.

## Decisions
- **Reject** = status `dismissed` + `decision='rejected'` + reason (V064 has no rejected status). **Accept** = `approved` (owner/admin) or `pending_approval` (member, approval-required item) + `decision='accepted'`. Neither performs any external action.
- **Revise** writes the editable columns and bumps `revision`; `ai_recommendation_json` (original AI output) is never updated.
- **Regenerate** adds a run and only inserts new `proposed` items (titles that already exist or were rejected are skipped); existing items and decisions are never touched. Strategy text is replaced only while the strategy is draft/pending approval. A failed run records its error only.
- **Cancel** works on queued runs only (409 once started; the executor has no cancel check).
- **Priority** is `StrategyPrioritizer` (`prio-1.0`), documented in its XML summary; the AI priority is stored only in the original AI JSON.
- **Evidence validation**: unknown, malformed or cross-tenant ids are removed; an item with none left is skipped; numeric forecasts/ranking promises are removed; paid-link, link-scheme and mass-outreach items are skipped. All recommendations are `approval_required = 1`.
- **Dashboard definitions**: totals exclude archived strategies and cancelled items; accepted/rejected count `decision`; pending review = proposed or pending_approval; estimated link growth is always `unavailable`.
- **Metering**: reuses `onpage_ai_credits` (cost `StrategyOptions.AiCreditCost`), checked before and recorded after a valid answer. Entitlement on writes: `offpage_seo`.
- **Roles**: reads = `OrgMember`; create/update draft, decide, revise, progress = `OrgMember`; generate, regenerate, cancel, status change, schedule/assign = `OrgAdmin`.
- **Prompt version** `off-strategy-prompt-1.0` is a code constant (no prompt registry exists); stored on every run and strategy.

## UI contract facade (`/off-page/strategy/...`)
SpocOrbit-web was built against an assumed contract (`offPageStrategyApi.ts`, `types/offPageStrategy.ts`). Following DG-OFF-005 (`BacklinkQualityUiService`), `StrategyUiService` + `OffPageStrategyUiController` serve exactly those routes and shapes over the same story services (use cases in `Queries|Commands/StrategyContract`). The story routes (`/off-page/strategies/...`, `OffPageStrategiesController`) stay unchanged.
- **Vocabulary**: item `to_review` = proposed/pending_approval; `accepted` = approved/blocked; `revised` = approved/blocked and edited; `rejected` = dismissed/cancelled. Strategy `generating` = queued/running run; `failed` = latest run failed and no items; draft/pending/approved all show `draft`. Priority `critical` shows `high` (filters expand `high` to high+critical).
- **allowedActions** (computed per record): strategies only for owner/admin (pause, resume, complete, archive, regenerate); items accept/reject/revise per state, accept of a pending-approval item and schedule only for owner/admin, nothing for an archived strategy.
- **Resume** of a draft/pending strategy approves then activates it (two validated, audited transitions).
- **Always null (no supported source)**: `kpis.estimatedGrowth`, `kpiRange`, `generation`, item `impactLevel`, strategy `createdBy`. Focus areas / plan are null when empty. Item `evidenceAvailable/Total` only in the detail read.
- **Accepted but ignored**: generate `modelId`, `periodEnd` (period derives from planningType + periodStart), regenerate `itemId`/`instructions`, list `sort`/`period`/`evidence`. Generate's `focusAreas` and `instructions` travel as short goal lines.
- **Revise** also applies priority and due date through the schedule rules (inside the plan period); fields the UI does not edit keep their values.
- Original plan dates/priority are stored in `ai_recommendation_json` (`plannedStartDate`, `plannedDueDate`, `finalPriority`) so the UI can show `originalPlannedStart/DueDate` and `original`; items generated before this change have no original dates.
- **Header tiles**: `GET /action-plan/summary[?strategyId]` counts accepted work only (approved = pending, in progress, blocked, completed; non-archived strategies; progress % = completed / total, null when total is 0). `GET /runs/summary` counts total, completed (incl. partially completed), in progress (incl. queued) and failed; `scheduled` is always null.
- Repository change: item reads now join the strategy (name, status); item and run lists accept a website-wide scope; status/priority filters accept comma-separated lists.

## V065 notes
Adds run lease/attempt/scope columns, item decision/revision/priority/focus/source-run columns, `plan_period_type`, one queued/running run per strategy (filtered unique index), and a composite FK so `latest_run_id` must be a run of the same strategy. No `GO`, no own transaction.

## Known issues / not done
- V064 itself still contains `GO` and its own transaction (not edited); the stale `SqlServerMigrationScriptsTests` problem noted in DG-OFF-003 is unchanged.
- Worker defaults to enabled in code (`OffPage:Strategy:Runner:Enabled`); no appsettings were changed. With `SeoAi` disabled, a run fails with `ai_disabled`.
- Dapper SQL (claim, OPENJSON insert, dashboard) is not covered by unit tests (no SQL Server harness for these tables).
- Strategy detail returns at most 200 items; the items endpoint is the paginated read.
- Frontend (`SpocOrbit-web`) types/api/pages are a separate story.
