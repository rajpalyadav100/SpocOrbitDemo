# DG-ON-011 / FE-ON-011 — Page Optimization Recommendations & AI Assistance (frontend notes)

## Status
UI, API module, types and minimum tests are in place. **Not run:** typecheck, lint, build, tests (not requested for this pass). **Contract is ASSUMED**: the BE-ON-011/012 routes and DTOs were not available, so everything below is a guess to be reconciled; change only `src/types/recommendations.ts` and `src/api/recommendationsApi.ts`.

## Routes (flat repo convention: tabs via `?tab=`, context via `?websiteId=&auditId=`)
| Route | Page |
|---|---|
| `/on-page-seo/recommendations?tab=overview\|list\|assistant\|versions\|usage\|settings` | `RecommendationsPage` (6 module tabs) |
| `/on-page-seo/recommendations/:recommendationId?tab=details\|ai\|evidence\|issues\|versions` | `RecommendationDetailPage` |
| `/on-page-seo/recommendations/new`, `/:recommendationId/edit` | `RecommendationFormPage` (6 form tabs) |
The story's `/list`, `/ai-assistant`, … sub-paths were not used (repo convention: see Keyword Mapping).

## Assumed API (`/v1/websites/{websiteId}/recommendations`)
`GET overview?auditId`, `GET ?pageNumber&pageSize&auditId&search&type&priority&status&source&dateFrom&dateTo`, `POST`, `GET/PUT {id}`, `POST generate-rules`, `POST {id}/approve|dismiss|review|complete|copy`, `POST bulk-actions` (per-record `results[]`), `GET evidence?pageUrl` and `{id}/evidence`, `GET {id}/related-issues`, `GET {id}/versions[/{versionId}]`, `POST {id}/versions/compare`, `POST {id}/versions/{versionId}/restore`, `GET {id}/activity`, `POST ai/generate`, `POST {id}/ai/explain`, `GET ai/usage`, `GET ai/usage/history`, `GET|PUT settings`, `GET export` (CSV).
Per-record permissions arrive as `allowedActions`; allowed next statuses as `allowedStatuses`; the UI never decides either.

## Decisions to confirm
- Idempotency-Key on create, bulk, generate-rules, AI generate, restore; no If-Match (no ETag in the assumed DTOs).
- Field limits assumed: recommendation 500, notes 1000, AI context 4000 (`recommendations/lib.ts`).
- `source` is set by the server; the form shows it read-only (`Manual` added to the source enum for new records).
- "Save as Recommendation" in the AI Assistant opens the create form prefilled (router state), never creates an approved record.
- Create Fix Task is a link into Fix Center (no task-creation API), shown only when `allowedActions` has `createFixTask`.
- Unsaved-changes guard: `<BrowserRouter>` has no blocker, so `useUnsavedGuard` uses `beforeunload` + in-app link click capture + wrapped tab/cancel actions.
- Performance metrics render in the detail/form Evidence tab from `evidence.performanceMetrics` (Lab and Field panels, "Unavailable" when null).

## Not built / known gaps
- List column sorting (not in the FE-ON-011.2 column list; no sort contract assumed).
- Overview "Recommendations by Type" reuses the structured-data donut; no chart library.
- Settings "notifications / permissions" sections: not shown (no contract).
- Generic ARIA tabs component is new (`recommendations/RecTabs.tsx`); existing pages keep their own copies (out of scope).
- Responsive/a11y checked by structure only; no browser pass yet.

## Reuse
`OnPageHeader`, `WebsiteGate`, `useSelectedWebsite`, `AuditSelector`, `useRequest`, `Distribution`, `InsightList`, `ActionMenu`, `Chip`, `UrlCell`, `saveBlob`, `Dialog`, `showToast`, `ProgressBar`, `ChipInput`, `Field`, `listMembers`, `newIdempotencyKey`, `fixCenterPath`.
