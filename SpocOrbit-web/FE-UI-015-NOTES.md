# FE-UI-015 — Members Page UI Redesign (visual only)

## Changed
- `src/features/organization/MembersPage.tsx` — markup/classes only (`.so-mbr` wrapper, crumbs, icon header, avatar, icons, `so-table-scroll`, `scope="col"`, table `aria-label`). Handlers, dispatches, `ROLES`, role gating and state are unchanged.
- `src/styles/layout.scss` — new `.so-mbr` block (FE-UI-015). The shared `.so-table` is not edited.
- `src/components/icons.tsx` — added `Trash2`.
- `src/features/organization/MembersPage.test.tsx` — new minimal tests.

## Decisions
- Accent uses the brand cyan (`$so-cyan-deep`), as FE-UI-013/014 do, not the Figma purple.
- Breadcrumb: house icon + Dashboard → Account (plain text, no page) → Members.
- Mobile: the team table scrolls horizontally; role and Remove stay reachable.
- Email icon is a CSS background on `#email`; `Field` is unchanged.

## Unchanged by design
No confirm on Remove, no toasts, no empty state, no client-side email validation (none existed).

## Added (no behaviour change)
Per-row `aria-label`s on the role select (`Role for <name>`) and Remove button (`Remove <name>`).

## Not verified
Tests, lint, typecheck, build and the responsive screenshots have not been run yet.
