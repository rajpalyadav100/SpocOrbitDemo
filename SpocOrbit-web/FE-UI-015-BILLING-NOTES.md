# FE-UI-015 — Plans & Billing redesign (visual only)

Note: `FE-UI-015-NOTES.md` belongs to the earlier Members-page ticket that shares this id; this file covers Plans & Billing.

## Changed
- `src/features/billing/BillingPage.tsx` — markup/classes only: breadcrumb + header icon, status pill, plan/usage in a responsive grid, decorative row icons, row/cell highlight for the current plan, `role="progressbar"` on usage bars. Dialog moved after the grid (it is a fixed overlay).
- `src/features/billing/billingLib.ts` — display labels and order for the remaining catalogue feature codes (`FeatureCodes.cs`). Values still come from the API.
- `src/components/icons.tsx` — added Zap, CodeXml, Database, Calendar, Cpu, Repeat, ChartColumn for the comparison-row icons.
- `src/styles/layout.scss` — new `.so-bill` block (FE-UI-015 banner at the end).
- `src/features/billing/BillingPage.test.tsx` — one structure test.

## Unchanged
API modules, types, slice, `UpgradeButton`/`UpgradeDialog`/`CheckoutReturnBanner`, checkout/razorpay/stripe, routes, nav, Navbar/Sidebar/UserMenu/WorkspaceSelector, global tokens.

## Decisions
- Accent follows the application brand colour (`$so-bill-accent: $so-cyan-deep`, scoped to `.so-bill`), as in the other redesigned pages; the Figma purple is not used. Breadcrumb bottom margin is reset on this page so it does not overlap the title.
- Header and sidebar left as they are (global components; would change every page). Remaining difference vs the design: purple sidebar active pill and taller search field.
- Title text kept as "Plans & billing" (as in the current page and the screenshot).
- Limit-reached link stays an in-page `#plans` anchor.

## Pre-existing (not fixed)
- `fetchCurrentPlan` / `fetchUsage` failures are silent (no error state).
- Usage cell text format (`used / limit · N left`) is unchanged.
