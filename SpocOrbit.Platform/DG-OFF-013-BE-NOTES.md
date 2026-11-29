# DG-OFF-013 (BE-OFF-013) — AI SEO Growth Manager: slice 1 (agent registry and agent tasks)

## Delivered in this slice
- Registry of the ten agent capabilities, in code (`Application/Agents/AgentRegistry.cs`); read-only `GET .../off-page/agents[/{agentKey}]`.
- Agent tasks: create (idempotent by `Idempotency-Key`), list, get, approve, reject, cancel, and attempt history. Routes: `.../off-page/agent-tasks`.
- Tasks whose task type sends, publishes or commits spend wait in `AwaitingApproval`. Approve queues the task and reject cancels it.
- Referenced campaign, opportunity, prospect, content asset and backlink must belong to the same organization and website (404 otherwise).
- Input JSON is size-capped and rejected when a property name looks like a credential.
- Audit: `agent_task_created|approved|rejected|cancelled` in `off_page_audit_events` (event type and id only).

## Delivered in slice 2 (executor)
- `AgentTaskRunnerWorker` (`OffPage:Agents:Runner`, **off unless `Enabled` is set to true** because it spends AI credits): recovers interrupted attempts, then claims one due task atomically (`UPDLOCK, READPAST`; Queued or due RetryScheduled; approved when approval is required).
- `AgentExecutionService`: one `off_page_agent_executions` row per attempt (inserted Running, completed once, never rewritten; unique per task and number). It re-validates website/tenant, the Off-Page entitlement, the agent, the task type and the approval before running.
- Advisory task types call the existing AI client with the `onpage_ai_credits` meter (checked before, recorded after valid output) and the output contract in `AgentOutputContract` (output claiming an executed/sent/published action is rejected). Task data is passed as JSON between `TASK_DATA` markers and is untrusted.
- Task types that send, publish or commit spend (`send_outreach`, `publish_content`, `commit_partnership`) have no downstream executor yet, so an approved task ends **Skipped** (`DownstreamNotSupported`); nothing is sent, published or committed and no success is reported.
- Provider outage/timeout is retryable with backoff (30s doubling, max 1h) until the task's `max_attempts`, then Failed ("Retries are exhausted"). Everything else is final.
- `POST agent-tasks/{id}/retry` (OrgAdmin): Failed or RetryScheduled task, attempts left, last failure retryable. For RetryScheduled it skips the backoff.
- Not done: task update/run, token/cost values (the AI client returns none, so they stay null), context assembly beyond the task's own data, downstream verification, notifications for approvals/failures.

## Delivered in slice 3a (dashboard read side)
- `GET .../off-page/growth-manager/dashboard` (OrgMember) answers the web client's call (`SpocOrbit-web/src/api/growthManagerApi.ts`).
- Real data: task counts (open, awaiting approval, completed), agent cards from the registry plus per-agent open tasks and last run/success, the 5 most recent tasks, and the approval queue (tasks awaiting approval).
- Unavailable (null, never 0): strategy progress, recommendations, workflows, executions, AI cost/usage, performance. `capabilities` is empty, so the client offers no write controls from this contract. Nullable members are always serialized (`JsonIgnore(Never)`) because the API otherwise omits nulls and the client checks `=== null`.
- Agent keys are mapped to the client's snake_case form (`business_research`); the registry and the task rows keep kebab-case.
- Known contract gap: the web client's task/approval/agent routes live under `growth-manager/tasks|approvals|agents`, while the backend routes are `off-page/agent-tasks|agents` (the story's paths). Those client pages will still 404 until aliases or a client change reconcile them. Task rows therefore carry no `allowedActions`.

## Reuse
- Schema: the four tables come from the embedded `V076__AI_SEO_Growth_Manager_...sql`, which the migrator already applies. No new migration was needed for this slice.
- Reused as-is: `CampaignSupport.EnsureWritableAsync/EnsureWebsiteAsync`, `IOffPageSettingsRepository.AddAuditEventAsync`, `IEntitlementService`, the `OrgMember`/`OrgAdmin` policies and the idempotency-key pattern from DG-OFF-006.

## Not in this slice (deferred; no code exists yet)
- Executor and workers: nothing consumes `Queued` tasks, so no agent executes and no execution rows are written yet. `off_page_agent_executions` is read-only here.
- Task update, run and retry endpoints; workflows and workflow executions; growth plans; dashboard, recommendations and strategy progress; approvals inbox; autonomy settings and guard; usage and cost.
- Context assembly, AI gateway calls, schema validation of AI output and downstream verification.

## Open questions carried over from the plan
1. Whether V076 has already been applied somewhere (if so, later changes need a `V078` reconcile script).
2. Where plans and autonomy settings are persisted (the draft tables do not cover them).
3. AI token/cost metering (only `onpage_ai_credits` exists today).
4. Notification channel (email only).
5. Approver mapping (roles only: Owner/Admin/Member; any `OrgAdmin` can approve, including the requester).
