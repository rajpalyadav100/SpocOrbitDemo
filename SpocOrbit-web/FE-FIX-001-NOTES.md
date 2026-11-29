# FE-FIX-001 — Fix Center redesign (notes)

Visual-only. No change to `api/`, `types/`, routes, nav, hooks or URL parameters. The existing app is the functional source of truth.

## Screen → component mapping
| Screen / component | File | Action taken |
|---|---|---|
| Fix Center page | `features/fixes/FixCenterPage.tsx` | Redesigned (breadcrumbs, header icon, two-column layout, tabs with counts, retry, loading) |
| Summary dashboard | `FixSummaryCards` | Redesigned as 4 cards; every metric is still a `<button>` with the same handler |
| Filter panel | `FixGroupFilters` | Redesigned as a side panel; same 8 controls, same ids/handlers |
| Fix groups listing | `FixGroupList` | Redesigned; adds an eye link to the existing rule route |
| Review listing | `ReviewMarksTable` | Unchanged markup; inherits card layout |
| Confidence / review badges | `ConfidenceChip`, `ReviewChip` | Unchanged (already text + icon) |
| Pagination | `FixPager` | Restyled text only: adds "Showing a–b of N" from existing page data; Prev/Next unchanged |
| `FixGroupPage`, `GuidedFixPage`, `ReviewMark` | — | Preserved, not modified |

## Original → redesigned control map
Search rules (300 ms, ≥2 chars) · Website · Category · Typical confidence · Fix type · Review · Sort by (5 options) · Clear filters — all kept. Tabs Fix groups / Marked for review — kept (`?tab=review`). Assigned to me / All toggle — kept. Summary clicks (confidence, manual review, marked, assigned to me, fix type, total) — kept.

## Intentionally NOT added (no existing function or data)
Export, 3-dot row menu, row selection/bulk actions, rows-per-page, numbered page buttons, "last scan / updated" line.
Tab counts use already-loaded data: groups = `groups.totalCount`, review = `summary.markedForReview`.
Desktop rows use 4 columns (group · chips · counts · view) instead of the 7 in the screenshot so the table fits next to the filter panel without overflow.

## Pre-existing issues (documented, not fixed)
- Search input does not resync on browser back/forward (`qInput` initialised once).
- "Problems with suggested fixes" card does not clear other filters.
- Main page has no 402/403-specific states (generic error + Retry now offered).
- Summary counts ignore all filters except website.
- `path()` helper duplicated 3×; `.so-prob-search` defined twice; `isRuleCode` rejects hyphenated rule codes; `recordFixAction` unused.
