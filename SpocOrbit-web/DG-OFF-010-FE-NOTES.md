# DG-OFF-010 / FE-OFF-010 — Campaign Management & Human Approval (frontend notes)

**Status:** built against an **assumed** BE-OFF-010 contract. No controller or contract document existed when this was written (only the database
schema scripts). Types are in `src/types/campaigns.ts`, calls in `src/api/campaignsApi.ts`; update both together when the real contract lands.

## Where it lives
- Module: `src/features/offpage/campaigns/` (shell, dashboard, list, wizard, details + tab panels, items, item details, approval queue/details, settings).
- Entry: a **Campaigns** tab in `OffPageSeoPage.tsx`. The sidebar (`navLinks.ts`) is unchanged.
- Routes (`AppRoutes.tsx`, titles in `routeTitles.ts`): `/off-page-seo/campaigns[/list|/new|/settings|/:id[/edit|/items[/:itemId]|/approvals|/outreach|/content|/backlinks|/performance|/activities]]`,
  `/off-page-seo/campaign-approvals[/:approvalId]`.
- Styles: one `.so-camp` block at the end of `layout.scss` (nothing global changed).

## Assumed API (base `/v1/websites/{id}/off-page/campaigns`)
`GET dashboard`, `GET meta`, `GET settings`, `GET ""` (paged list), `POST ""` (body carries `mode`: `draft|create|create_and_submit`), `GET/PUT {id}` (If-Match),
`POST {id}/{submit|start|pause|resume|cancel|complete|archive}`, `POST approval-requirements`, `GET source-candidates`, `GET/POST {id}/items`,
`GET/PATCH/DELETE {id}/items/{itemId}`, `POST {id}/items/{itemId}/submit-approval`, `GET/PUT {id}/budget`, `POST {id}/budget/request-approval`,
`GET {id}/outreach|content|backlinks|performance|activities`, `GET approvals`, `GET approvals/{id}`, `POST approvals/{id}/{approve|reject|request-changes|withdraw}`.
Writes send `Idempotency-Key`; updates and decisions send `If-Match` (eTag). Success is HTTP 200 with the `ApiResponse<T>` envelope.

Capabilities the UI looks for (`dashboard.capabilities` / `meta.capabilities` / `campaign.capabilities`): `campaigns`, `approvals`, `settings`, `performance`,
`activities`, `outreach`, `content`, `backlinks`, `campaign_create`, `campaign_update`, `campaign_draft`, `campaign_submit_create`, `items_add`,
`custom_items`, `budget_edit`, `budget_request`. Row/record actions come from `allowedActions`.

## Dependency register (not shown as working actions until the backend supports them)
| Story item | UI behaviour now |
|---|---|
| Bulk assign / bulk status on lists | Not rendered (no safe bulk API listed); bulk **add** items shows per-item results |
| Reviewer selection in the wizard | Not rendered (no contract); the server assigns reviewers |
| Save Draft / Create & Submit | Rendered only with `campaign_draft` / `campaign_submit_create` |
| Module-level Performance / Activities tabs | Only per-campaign (routes in the story are per-campaign) |
| Export from Performance | Not rendered; export must go through Reports once supported |
| Referral leads / ROI | Not rendered (needs analytics/CRM data) |
| Add notes on an item | Notes are shown when present; no editor |
| Add existing content asset from the Content tab | Not rendered (`canAddExisting` is in the type, no UI yet) |
| Item edit/status from the list sends no eTag | Item details page sends one; confirm whether the server needs it on PATCH |

## Behaviour decisions
- `null` from the API renders as **Unavailable**, never 0. The success-rate KPI is hidden unless the API returns a value **and** its definition.
- "Published" cannot be chosen when changing an item's status; publication and backlink state are shown only from the DG-OFF-009 / DG-OFF-003 blocks.
- Unsaved-exit: `beforeunload` plus a confirm on Cancel. In-app navigation through the sidebar is not guarded (the app uses `BrowserRouter`, so `useBlocker` is not available).
- Unrelated issue noted, not fixed: the global 403 event (`FORBIDDEN_EVENT`) still has no listener; campaign pages handle 403 locally.
- `types/campaigns.ts` is imported directly (not re-exported from `types/index.ts`) because names like `Priority` would clash.
