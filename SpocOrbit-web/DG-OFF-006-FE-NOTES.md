# DG-OFF-006 / FE-OFF-006 — AI SEO Research & Strategy Agent UI

## Status
UI implemented against an **assumed BE-OFF-006 contract**: no backend contract exists yet in `../SpocOrbit.Platform`. Types are in `src/types/offPageStrategy.ts`; every route below is under `/v1/websites/{websiteId}/off-page/strategy`. Reconcile when BE-OFF-006 lands.

## Assumed contract
| Call | Route |
|---|---|
| Dashboard (KPIs, evidence sources, setup progress, plan preview, capabilities, generation options) | `GET /dashboard` |
| Strategy list / details | `GET /strategies`, `GET /strategies/{id}` |
| Strategy lifecycle | `PUT /strategies/{id}/status` `{action: pause\|resume\|complete\|archive}` |
| Strategy evidence | `GET /strategies/{id}/evidence` |
| Generate / regenerate (Idempotency-Key) | `POST /strategies/generate`, `POST /strategies/{id}/regenerate` |
| Items list / details / evidence | `GET /items`, `GET /items/{id}`, `GET /items/{id}/evidence` |
| Decision (Idempotency-Key) / revise / schedule | `POST /items/{id}/decision`, `PUT /items/{id}`, `PUT /items/{id}/schedule` |
| Runs list / details / cancel | `GET /runs`, `GET /runs/{id}`, `POST /runs/{id}/cancel` |
| Header tiles | `GET /action-plan/summary?strategyId=` (total, inProgress, completed, pending, blocked, progressPercent), `GET /runs/summary` (total, completed, inProgress, failed, scheduled) |

Permissions: `access.canEdit` from the Off-Page overview, `dashboard.capabilities` (`generate`, `cancel_run`, `evidence_filter`), and per-record `allowedActions`. A control is rendered only when all apply.

## Design source
Built to the approved five-page design (Overview, Strategies, Action Plan, Recommendations, Runs & History): each page has its own title, description and header action. The earlier single-page mock (right-hand Strategy Details panel, recommendations table on the Overview) was superseded and removed.

## Decisions
- Design wins over the story where they differ in layout; items dropped from the visible table columns stay available in the details drawer/page (evidence coverage, due date and owner on recommendations; priority, period and recommendation count on strategies are filters or sub-text).
- Action plan is a flat table (no month grouping) with List / Timeline (Gantt) sub-tabs; undated items read "Not scheduled".
- Item status adds `not_started`, `pending`, `blocked` for the action plan.
- Entry point is a tab in the Off-Page SEO tab bar (`OffPageSeoPage.TABS`); `navLinks.ts` (sidebar) is untouched.
- Details: strategy details is a full page (tabs are routes); recommendation details is a URL-driven right-side drawer over the recommendations list (`/strategy-items/:itemId[/evidence]`).
- Wizard is a routed page (`/strategy/generate`), not a dialog, because the story lists it as a route.
- No Settings tab (not in assumed R1 scope). No bulk actions or row checkboxes (no bulk API).
- Review queue (`/strategy/review`) is reached from the To Review KPI and Quick Setup, not a tab.
- Cancel run has no confirm dialog (CLAUDE.md: do not invent a modal pattern for destructive actions).

## Not rendered (no assumed backend support)
Edit strategy metadata, assign owner, reorder priority, mark progress/completed, Add Action, Created By and Assignee filters, bulk actions and row checkboxes, run retry, model filter on runs, Settings tab. Add each once BE-OFF-006 confirms it.

## Open questions
1. Is business context (industry, audience, goals, target pages) available from an API? Step 1 shows only description, country and language from `getOffPageSettings`.
2. Does reject require a reason (422)? The reason is optional in the UI and a 422 message is shown.
3. Final enum values (statuses, focus-area codes, source codes) and the Quick Setup step codes (`review_inputs`, `configure_strategy`, `generate_strategy`, `review_actions`).
4. Is `period` / `from` / `to` filtering on items supported server-side?
