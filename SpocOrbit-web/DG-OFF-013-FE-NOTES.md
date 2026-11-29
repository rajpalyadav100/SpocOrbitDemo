# DG-OFF-013 / FE-OFF-013 — AI SEO Growth Manager and Autonomous Workflows UI

## What was built
- Module `src/features/offpage/growthmanager/` with its own shell (`GrowthManagerShell`): header, breadcrumbs (Home → Off-Page SEO → AI SEO Growth Manager → page), website selector, date range, entitlement gating (402/403/error + Retry), capability-gated tabs, keyed `<Outlet>` so nothing survives an org/website switch.
- Screens: Overview, Strategy & growth plan flow, Agent directory/detail, Tasks list/create/edit/detail, Workflows list/builder (7 steps)/detail, Executions list/detail (polling), Approval queue/detail, Autonomy settings, Usage & Cost, Activity & Audit.
- Navigation: new "AI & Automation" group (AI Growth Manager, Workflows, Agent Tasks, Executions) and an "AI Growth Manager" tab in `OffPageSeoPage`. Monitoring/Account items and order are unchanged.
- Routes (all under `/off-page-seo/growth-manager`): `` · `strategy` · `agents` · `agents/:agentKey` · `tasks` · `tasks/create` · `tasks/:taskId` · `tasks/:taskId/edit` · `workflows` · `workflows/create` · `workflows/:workflowId` · `workflows/:workflowId/edit` · `executions` · `executions/:executionId` · `approvals` · `approvals/:approvalId` · `usage` · `settings` · `audit`. Titles in `routeTitles.ts`.
- Styles: one scoped `.so-gm` block at the end of `layout.scss`.

## Assumed BE-OFF-013 contract (the backend does not exist yet)
Types: `types/growthManager.ts`. API: `api/growthManagerApi.ts`, base `/v1/websites/{id}/off-page/growth-manager/…` (dashboard, plans, agents, tasks, workflows, executions, approvals, settings, usage, activity). Mutations send `Idempotency-Key`; updates and actions send `If-Match` from the record's `eTag`. **Must be reconciled with BE-OFF-013 before merge.**

## Dependency register (control hidden unless the backend lists the capability in `dashboard.capabilities`)
| Capability key | Effect when absent |
|---|---|
| `agents`, `tasks`, `workflows`, `executions`, `approvals`, `strategy`, `usage`, `settings`, `audit` | Tab / link hidden |
| `workflow_create` | Create Workflow button and builder hidden |
| `workflow_publish` | Publish hidden in the builder |
| `plan_generate` | Run Growth Plan hidden |
| `task_create`, `task_edit` | Create / edit task unavailable |
Per-record actions (approve, reject, run, retry, cancel, pause, publish, escalate…) are rendered only when the record's server-provided `allowedActions` lists them.

## Decisions
- Redux unchanged; page-local `useAsync`; filters and page in URL query params.
- Polling only for a non-terminal execution or plan job (`hooks.ts`, StrategyPage); stops at a terminal status, on error and on unmount.
- A completed / partially completed execution whose `downstreamVerified` is not `true` shows "downstream actions are not verified" rather than success. If BE-OFF-013 sends `null` for runs without downstream actions, adjust this rule.
- AI cost is labelled as AI model cost and kept apart from campaign spend (link to ROI costs).
- Campaign approvals stay in DG-OFF-010; the Growth Manager queue links to them.
- Workflow graph is not drawn; the ordered step list is the (accessible) representation. Sequential steps only.
- The ticket id in the design's title ("(DG-OFF-013)") is a task reference, not user-facing text, so the title and breadcrumb read "AI SEO Growth Manager" (`GM_TITLE` in `growthmanager/lib.ts`). Sample values from the design are never rendered; all data is from the API.
- Overview follows the design's layout: 6 KPI tiles, 3-column dashboard (agents | strategy + tasks | workflow + approvals), 4-panel row. The design's bottom "Complete AI SEO Growth Flow" strip is a user-journey explanation, not product UI, so it is not built. The design's "This Month" and "Last 30 Days" dropdowns are not rendered because the page-level date range already drives the data and a second, non-functional control would break the "every control works" rule.
- Added optional contract fields for the design: `currentWorkflow.estCompletionAt/executedBy/stepIndex/stepCount` and `performance.trends`.
- On the "pixel-to-pixel" request: layout, hierarchy and components follow the approved image using existing tokens; exact pixel parity needs a design spec or screenshot diff.

## Backend reality (checked against `SpocOrbit.Platform/DG-OFF-013-BE-NOTES.md`)
- Only `GET .../off-page/growth-manager/dashboard` exists on the growth-manager route, and it returns `capabilities: []` on purpose, plus null (unavailable) for strategy, recommendations, workflows, executions, usage and performance.
- Every tab is a real link. **Agents** and **Tasks** are live: `growthManagerApi.ts` now calls `off-page/agents` and `off-page/agent-tasks` and adapts the backend DTOs (`taskName`, integer priority, PascalCase status, no per-row actions/eTag) to the page shapes. `READY_CAPABILITIES` in `lib.ts` marks these as available because the dashboard's `capabilities` list is empty by design.
- Any other section opens a "Not available yet" page (shell, `sectionBlocked`) until the backend lists its capability. Create Workflow / Run Growth Plan stay disabled with a reason.
- Task actions offered (approve, reject, cancel, retry) are derived from the task's status because the backend sends no `allowedActions`; they show only to users who can edit, and the backend still authorizes each call. Task edit and run are not offered (no backend endpoint). Task filters are limited to agent and status (what the backend supports); the summary counts come from one-row page totals.

## Not done / follow-ups
- No visual graph, no bounded-parallel/branch editor (needs engine capability info), no per-step input mapping UI, no bulk actions.
- Builds and tests were not run in this change (per instruction).
