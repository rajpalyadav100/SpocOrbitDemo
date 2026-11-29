# FE-UI-013 — Baseline & Regression History (UI redesign)

Visual redesign of `src/features/monitoring/MonitoringHistoryPage.tsx`. No change to `src/api`, `src/types`, routes, nav, store or backend.

## Scope deviation (approved)
The story assumed paging, rows-per-page, Date sort, "Total: N items" and search already existed. They did not, and the API has no paging/sort/search params. They were added **client-side only** over the already-fetched arrays (history ≤ 20 rows; detail = full list). Needs product-owner sign-off.

## Control map (original → redesigned)
| Original | Redesigned |
| --- | --- |
| `PageHeader` with eyebrow | `PageHeader` with `icon`, breadcrumb Dashboard › Monitoring › History |
| Website `<select>` | Same `<select>`/state, label above, full width |
| Summary cards (New/Regressed/Resolved/Unchanged, baseline card) | Same data/classes, icon + value + label layout |
| History table, "View details/View baseline" | Same columns/handler; header style, date icon, Eye icon on button |
| — | Date sort toggle (default = API order), `FixPager` (5/10/25/50), noun "history records" |
| Classification select, Comparison table | Same; dot + text, header style |
| — | Search (rule, source, classification), "Total: N items", independent `FixPager` |

## Intentionally NOT added
Server-side paging/search/sort, new metrics, API or type changes, debounce (arrays are small), shared `Pager` extraction (`FixPager` imported from `features/fixes` to avoid touching Fix Center).

## Decisions / assumptions
- Accent (`$so-hist-accent`, `$so-hist-tint`) uses the application brand colour (`$so-cyan-deep`) instead of the Figma purple, per review feedback. Spacing was taken from the screenshot only.
- Website selector: native `<select>` made invisible over a styled box (globe, name, live `verificationStatus` pill, one chevron).
- Page resets: History page → 1 on website change; Comparison page → 1 on website/comparison/classification/search change.
- Classification dot is decorative; the text label remains.

## Pre-existing issues (documented, not fixed)
No retry on history error; plain-text loading; `.so-status--unchanged` has no dedicated colour (the badge is now plain bold text inside `.so-hist`); no role guard on the page (relies on `ProtectedRoute`).

## Preserved-behaviour checklist (manual)
Website change refetches · cards show API values · baseline card · View details loads that comparison · classification filter still calls the API with the same argument · both pagers independent · loading/empty/error states · desktop/tablet/mobile.
