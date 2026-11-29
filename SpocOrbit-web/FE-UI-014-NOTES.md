# FE-UI-014 — Reports page UI redesign (visual only)

**Scope:** `/reports` presentation only. Same pattern as FE-UI-013 (`.so-hist`).

## Changed
- `src/features/monitoring/ReportsPage.tsx` — markup/classNames only: breadcrumb, icon header, compact website selector (native `<select>` kept as the real control, overlaid with icon, name, verification pill, chevron), section icons, numeric column classes, "report information" block, error text class. The "Monitoring" eyebrow pill is replaced by the breadcrumb.
- `src/styles/layout.scss` — new `FE-UI-014` block scoped under `.so-rpt`.
- `src/features/monitoring/ReportsPage.test.tsx` — one new test (load, verified pill, View).

## Unchanged
State, effects, handlers, `api/reportsApi.ts`, `types/reports.ts`, routes, nav, permissions, columns, delivery table, loading/empty/error states.

## Notes
- The pill shows the existing `verificationStatus` (Verified/Pending/Failed), not "Active" from the mockup.
- Baseline delivery table and other mockup-only items were intentionally not added.
- Screenshots (desktop/mobile) still to be captured manually; build/tests not run per instruction.
