---
name: analyze-user-story
description: Analyze a user story for spoc-orbit-web before coding — map it to existing repo patterns, list files to touch, flag API/contract and a11y impacts, and decide which add-* skills apply. Use at the start of any story.
---

# analyze-user-story

Produce a short analysis; do not write code.

## Steps
1. Restate the story and acceptance criteria. List ambiguities as questions (do not guess product behaviour).
2. Classify the work (can be several):
   - new page/route → `add-page`
   - form or edit flow → `add-form`
   - list/table → `add-table`
   - new/changed endpoint call or type → `add-api-integration`
   - shared state (auth, org, billing, websites, ui, dashboard-style data) → `add-redux-state`
   - otherwise page-local `useState` fetch (the pattern for SEO, a11y, problems, reports).
3. Find the closest existing feature and name it (`WebsitesPage`, `MembersPage`, `ProblemDashboardPage`, `NotificationSettingsPage`, `SeoPage`). Read it before planning.
4. List files to create/modify with paths (`features/<name>/`, `api/<domain>Api.ts`, `types/<domain>.ts`, `routes/AppRoutes.tsx`, `components/navLinks.ts`, `app/store.ts`, `styles/layout.scss`).
5. Check the backend contract: does the endpoint exist in `../DevGrowth.Platform/.../Controllers/v1`? If it must change, flag it as a cross-repo breaking change (types are hand-copied).
6. Flag cross-cutting concerns present in this repo: plan-limit 402 handling, role gating (inline only), 412/428 headers, loading/empty/error states, a11y basics (labels, `aria-invalid`, `scope="col"`), responsive classes.
7. Flag patterns the story needs that do NOT exist (modal, confirm dialog, i18n, lazy loading, role route guard, form library) — ask the user rather than inventing.
8. Output: summary, classification, reference feature, file list, open questions, test plan (see `create-tests`), risks.

## Rules
- Only current-story scope. Note unrelated issues separately.
- Prefer existing patterns over new ones.
