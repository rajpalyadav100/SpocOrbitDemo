# DG-ON-012 FE Flow 2 — Page-wise Fix Plan, Implementation Tracking & Improvement

## Status
Implemented against an **assumed** BE-ON-012-F2 contract (not supplied; no matching controllers found in the sibling backend). **Not built, linted or tested in this pass** (no build/test run was requested).
Confirm the contract, then adjust `src/types/performanceFix.ts` and `src/api/performanceFixApi.ts` together (the only two files that know the shapes). Flow 1 (`DG-ON-012-FE-NOTES.md`) was also never built, so run `typecheck`, `lint`, `test` and `build` first.

## Routes (all under `/on-page-seo/performance`, static imports in `AppRoutes.tsx`, titles in `routeTitles.ts`)
| Route | Screen |
|---|---|
| `pages/:pageId/recommendations` | Page recommendations + select for fix plan (`?planId=` adds the selection to an existing plan as tasks) |
| `fix-plans` | Fix plans list (`q, status, pageId, page`) |
| `fix-plans/:planId` | Summary, progress, checklist, plan actions, add/edit task, edit plan |
| `fix-plans/:planId/items/:itemId` | Implementation guide, `?tab=guide|code|resources|before-after` |
| `fix-plans/:planId/history` | Implementation history (`status, user, rec, from, to, page`) |
| `pages/:pageId/comparison` | Before/after (`baselineAuditId, planId, comparisonId`) |
| `pages/:pageId/improvement-history` | Page timeline (`type, status, from, to, page`) |

`websiteId` and `auditId` travel in every link (helpers in `performance/fixplan/lib.ts`). No sidebar entry (in-module), so `navLinks.test.ts` is unchanged.

## Assumed API (`/v1/websites/{websiteId}/performance/...`)
| Operation | Call |
|---|---|
| Create plan | POST `fix-plans` (`Idempotency-Key`) |
| List / get / update plan | GET `fix-plans`, GET/PUT `fix-plans/{id}` |
| Progress | GET `fix-plans/{id}/progress` |
| Items | POST `fix-plans/{id}/items`, PUT `.../items/{itemId}` (`If-Match`), PATCH `.../items/{itemId}/status` (`If-Match`, body `{status, notes?}`) |
| Guide / history | GET `.../items/{itemId}/guide`, GET `fix-plans/{id}/history` |
| Re-audit | POST `pages/{pageId}/re-audit` (`Idempotency-Key`; polled with the existing `GET audits/{id}`) |
| Comparison | GET / POST `pages/{pageId}/comparisons` |
| Improvement history | GET `pages/{pageId}/improvement-history` |

Assumptions that matter: plan detail carries its items, the page's own recommendations, `assignmentSupported` + `assignableUsers`, and the `canEdit` / `canChangeStatus` flags; `eTag` is a body field (same as Fix Center review marks); progress is server-calculated; status transitions are validated server-side (all five statuses are offered); the comparison carries a `compatible` verdict plus both sides' device / source / measurement type.

## Decisions
- Page-local `useRequest` (no Redux). Writes go through `usePerfAction` (one at a time); lists and progress are re-read from the backend after every write (`version` bump). `usePerfAction` gained an optional error mapper (`fixErrorMessage`: 412/428 conflict text); `useAuditRun` an optional `starter` (page re-audit endpoint, same poller).
- Cross-page safety: the recommendation list is fetched with `pageId`; the toggle and the create form both reject a recommendation of another page; item "Related Recommendation" is limited to the plan's own recommendations.
- Comparison: shown only when page, device, measurement type and (when both name one) provider match; Lab vs Field is never compared. Differences/results are calculated in `fixplan/lib.ts#compareRow` (lower is better except Score); a percentage is shown only when the baseline is above 0; a missing side is "Unavailable".
- Guide is read-only: code is shown (`tokenizeCode` colours it as React text, no HTML string, no library) and copyable; nothing is executed or deployed. Illustrative examples are labelled "not a measurement of this page".
- Re-audit always confirms first (`ReauditControl`); the baseline audit is only referenced. Failure shows the reason and a Retry.
- Status/result use text + glyph, not colour alone; checklist and tables use `so-a11y-table` (cards on mobile); charts are inline SVG with `role="img"` and a data table (`PerfTrendChart`).
- Reused Fix Center only at component level (`copyText`); it has no plan model, so `fixesApi` / `types/fixes` are untouched.

## Known limitations
- Contract unverified; Flow 1 unverified.
- **Re-audit timeout**: polling has no client-side timeout (relies on the server ending the audit as Failed/Partial).
- **Add to Fix Plan inside the guide page** is omitted: the item already belongs to a plan. Adding recommendations to an existing plan is done from the recommendations page (`?planId=`), one task per recommendation, sequentially (a mid-way failure leaves earlier tasks created).
- "Add Notes" lives in the Edit Task form and on the guide page (Save Notes); there is no separate notes dialog.
- Bulk status change applies sequentially; a failure stops at the failing item and the checklist is reloaded.
- `Dialog`'s focus trap ignores `textarea` (existing gap, not changed).
- Improvement timeline chart reuses `trends.Score` from the comparison; "improvement history" events are a list, not a chart.
- Not done: screenshots, targeted test run, lint/build (see PR checklist in the story).
