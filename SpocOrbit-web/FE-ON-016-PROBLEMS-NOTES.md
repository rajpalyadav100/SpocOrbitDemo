# FE-ON-016 (Problems page redesign) — notes

(`FE-ON-016-NOTES.md` already belongs to the SEO findings story, so this file has a suffix.)

Visual redesign only. No API, type, hook, Redux or backend change.

## Changed
- `ProblemDashboardPage.tsx` — breadcrumb (Dashboard › Monitoring › Problems), eyebrow pill removed, filter panel header with Clear All (existing `onClearAll`), "Findings (N)" heading.
- `ProblemSummaryCards.tsx` — icon headers, Top Websites pills, scan info bar.
- `ProblemFilters.tsx` — Workflow status / Rule / Review type are collapsible `<details>`; search icon. Review type is still shown only when Accessibility is selected.
- `ProblemTable.tsx` — Actions column (eye link to the same detail route as the title link), pagination with first/last page and ellipsis, chevron prev/next (aria-labels unchanged).
- `layout.scss` — new FE-ON-016 block.

## Design-parity pass
- Page-scoped accent `$so-prob-accent` in the FE-ON-016 block of `layout.scss` is `rgb(17, 131, 180)` (= `$so-cyan-deep`); tint is `rgba(17, 131, 180, 0.12)`. Change those two variables to retheme the page.
- `PageHeader` gained an optional `icon` prop (backwards compatible).
- New `Funnel` icon in `icons.tsx`.
- Severity filter is now checkboxes (same `toggle` logic); the Page cell is an external link (new tab) with the same truncation and `title`.

## Structural parity pass (checkboxes, Bulk Actions, Export, ⋮ menu)
No backend change; all of it reuses existing APIs or data already on screen:
- Row checkboxes + select-all (selection clears when filters/page/sort change).
- Bulk Actions (admins only, as in SEO Issues - Findings): Ignore / Reopen via the existing per-finding PATCH (`updateSeoFindingStatus`, `updateA11yFindingStatus`), one request per problem, confirm dialog, partial-failure alert.
- Export: client-side CSV of the current page or selected rows (`lib/problemCsv.ts`, formula-safe). There is no server export for problems.
- Row ⋮ menu: View details, Open page, Copy page URL, plus Ignore/Reopen for admins.
- Occurrences and First seen no longer have their own columns (Figma shows 7 columns). They appear under the problem name; the header sort buttons for them are gone, but `?sort=occurrences|firstSeen` still works. The "Automated" review chip is hidden (only "Needs review" shows).

## Still kept beyond the Figma
The conditional "Verified fixed" card.

## Preserved behaviour checklist (verify manually)
Website search/select, category, severity, change, show resolved, workflow status, rule, review type, search (debounce, 2-char min), sorting, row open + back-restore, pagination, page size, refresh/poll, workspace switch, empty/error/loading states.
