---
name: add-page
description: Add a new page/feature to spoc-orbit-web — feature folder, page component, route in AppRoutes, nav entry, PageHeader/Card composition, and loading/empty/error states following existing pages.
---

# add-page

Reference pages: `features/websites/WebsitesPage.tsx`, `features/problems/ProblemDashboardPage.tsx`, `features/monitoring/ReportsPage.tsx`.

## Steps
1. Create `src/features/<feature>/<Thing>Page.tsx` (lowercase folder, named export `<Thing>Page`).
2. Compose inside the shell: `<> <PageHeader title eyebrow description actions/> <Card>…</Card> </>`. Use `eyebrow` = the nav group name. Layout helpers: `so-grid--stats`, `so-grid--split`, `so-summary-cards`, `so-card__head`; `StatCard` for metrics.
3. Data: shared app state → `add-redux-state`; otherwise page-local `useState` data/loading/error + `useEffect` calling `api/<domain>Api.ts`, errors via `toErrorMessage`. If the page needs the website list, dispatch `fetchWebsites` from `features/websites/websitesSlice` (existing precedent).
4. States: loading = plain text ("Loading …"); error = `<Alert variant="error">`; empty = `div.so-empty` with `.so-empty__title` and `.so-text-muted`.
5. Route: add `<Route path=… element={<Thing/>}/>` inside the `ProtectedRoute` > `AppShell` layout route in `src/routes/AppRoutes.tsx` (static import). Public pages go outside it and may use `features/auth/AuthShell`.
6. Nav: add an item to the right group in `NAV_GROUPS` (`src/components/navLinks.ts`: Overview, Monitoring, Account). Placeholder pages use `routes/PlaceholderPage`.
7. Styles: add a commented (ticket id) `so-<block>` section to `src/styles/layout.scss`; use tokens from `_tokens.scss`. Bootstrap utilities are fine.
8. Forms/tables inside the page → `add-form`, `add-table`. API → `add-api-integration`.
9. Run `npm run typecheck && npm run lint && npm test`.

## Pitfalls
- Don't assume lazy loading, role route guards, modals or i18n exist.
- Role checks are inline (see `isOwner`/`canManage` in `MembersPage`); there is no shared guard.
- Don't copy `Topbar.tsx` or `_neumorphic.scss`.
- Add `aria-label`s to icon-only buttons; keep `htmlFor` on labels for filter selects.
