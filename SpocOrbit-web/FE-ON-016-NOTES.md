# FE-ON-016 — SEO Issues – Findings

## Data contract
- List, summary and paging: `GET /v1/problems?source=Seo` via `getProblemDashboard` (no new API functions).
- Detail and per-crawl history: `GET /v1/problems/Seo/{id}` via `getProblemDetail`.
- Status change: existing `PATCH /v1/websites/{id}/seo/findings/{id}/status` (`Open` / `Ignored` only; `Resolved` needs a verification).

## Decisions
- `/seo` now renders the new page; the previous page stays at `/seo/classic`.
- Filters apply immediately (repo pattern); there is no separate Apply button.
- Categories are the backend `SeoCategory` values, not the story's wording.
- Status filter uses the problem lifecycle (New, Confirmed, Regressed, Resolved, Ignored).
- Summary comes in the same response as the page, so a failed list also hides the summary (no independent partial state).
- Bulk status = one PATCH per finding with a confirmation and a per-run result (partial failures reported). Rows reload from the API afterwards.
- Role gate (Owner/Admin) is a UX convenience; the backend is the security boundary.

## Not implemented (no backend support)
- Export (CSV/Excel) of findings, a bulk-status endpoint, `crawlJobId` filter, a recommendation field, "Mark as reviewed" (`PATCH …/issues/{id}/review-status`).
- Nav label is still "SEO issues" (`navLinks.ts`); renaming it needs `navLinks.test.ts` updated.
