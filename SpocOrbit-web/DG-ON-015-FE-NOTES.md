# DG-ON-015 (FE-ON-015) — CMS / website change application

## Status
UI implemented against an **assumed** BE-ON-015 contract (none existed in `../SpocOrbit.Platform` when this was written). Lint, typecheck, tests and build have **not been run** (not requested). Confirm the contract before merging.

## Routes (`/on-page-seo/cms`, tab "Website changes")
`/cms` overview · `/cms/connect` · `/cms/connections` · `/cms/connections/:connectionId` · `/cms/recommendations` · `/cms/preview/:previewId` · `/cms/changes/:changeId/{approval,progress,results,rollback}` · `/cms/audit-logs`

## API (`src/api/cmsApi.ts`, `src/types/cms.ts`)
All 19 calls from the story under `/v1/on-page-seo/cms/*`. Not website-nested, so `websiteId` is a query param / body field. `Idempotency-Key` on create-connection, preview, approve, apply, rollback.

## Assumptions to confirm with the backend
1. `GET providers` also returns `access` (enabled, canConnect, canManage, canApprove, canPublish, canViewAudit, canRollback). This is the feature-disabled and permission signal.
2. `GET changes` returns a page plus an optional `summary` (the overview counts). Without it the cards show "—".
3. The route `previewId` is the change id: preview creation returns `changeId` and `GET changes/{changeId}/preview` loads it. The preview carries `version`, `validUntil`, `stale`, `conflict`.
4. Creating a connection stores it unconnected until tested; "Test" creates then tests, "Save" confirms. A failed test deletes the new connection. Secrets are cleared from state right after the create call.
5. Approve then apply are two calls from one explicit click; a retry after a failed apply only repeats apply.
6. Change detail (`GET changes/{id}`) carries items and a `rollback` block (supported, permitted, conflict, values, result).
7. Audit action/status filter values (`AUDIT_ACTIONS`, `AUDIT_STATUSES` in `cms/lib.ts`) are hardcoded guesses.

## Differences from the story
- The "Website changes" tab is always listed. Hiding it when disabled would need a request inside the shared `OnPageHeader` on every On-Page page; instead each CMS page shows "CMS integration is not available" (feature gate) and requests nothing else.
- No Enable action: the contract only has `disable`.
- Search covers user, page URL and application id (the shared table has one search box); separate User and Page URL filters are not built.
- "View Publishing History" and "View Audit Logs" both open the audit log.
- Overview "Partially Applied" and results counts are derived from the returned items only.

## Deliberately not built
No retry/publish action beyond the backend's apply; no credential display; no audit edit/delete; no polling websocket (4 s poll to a terminal status).

## Tests
`api/cmsApi.test.ts`, and under `features/onpage/cms/`: `CmsOverviewPage`, `ConnectCmsPage`, `CmsPreviewPage`, `CmsApprovalPage`, `CmsResultsPage` tests (+ `cms.fixtures.ts`), and three rows in `routes/routeTitles.test.ts`.

## Remaining backend dependencies
BE-ON-015 contract and permission/flag exposure (assumptions 1–7); enable endpoint if wanted; a structured 422 for per-field messages.
