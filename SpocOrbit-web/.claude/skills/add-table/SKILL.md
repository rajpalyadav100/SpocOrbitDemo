---
name: add-table
description: Add a data table/list to spoc-orbit-web — so-table markup, scroll wrapper, status/severity badges, filters, pagination nav, and the empty/loading/error states used by existing pages.
---

# add-table

Reference: `features/websites/WebsitesPage.tsx`, `features/organization/MembersPage.tsx`, `features/problems/ProblemDashboardPage.tsx` (filters, debounced search, pagination), `features/seo/SeoPage.tsx` (expandable rows).

## Steps
1. Wrap: `<div className="so-table-scroll"><table className="so-table" aria-label="…">`. Header cells `<th scope="col">`; an actions column header is empty with `aria-label="Actions"`.
2. Rows keyed by id. Row actions are buttons (`Button` or `btn so-btn*`) with accessible labels.
3. Status/severity: render `<span className="so-badge so-badge--<lowercased value>">`, `so-sev--*`, `so-status--*`. Existing pages define small `sevClass`/`statusClass`/`badgeClass` helpers per file — check for an existing one first; reuse the same CSS class names.
4. Filters: inline `<select>`/`<input type="search">` wrapped in `so-field-inline` labels. Debounce search like `useDebounced` in `ProblemDashboardPage.tsx` (currently defined in that file only).
5. Pagination (server-paged lists): `<nav className="so-pagination" aria-label="…">` with Previous/Next buttons, disabled at bounds (see `ProblemDashboardPage`; backend page size default 25, max 200, offset capped at 10,000 for problems).
6. States: loading → plain text; error → `<Alert variant="error">`; empty → `<div className="so-empty"><div className="so-empty__title">…</div><div className="so-text-muted">…</div></div>`.
7. Expandable/detail rows: keep an `expanded` id (or per-row state map) in the page; no modal exists.
8. Styles go in `styles/layout.scss` under a ticket-commented block.

## Pitfalls
- No table/grid component, sorting component or virtualization exists — it's plain markup.
- Inline role/owner gating only (`MembersPage`).
- Destructive row actions run immediately in the current repo; don't add a modal unless the story asks.
