# FE-UI-016 — Notification settings UI redesign (visual only)

**Scope:** `/settings/notifications` presentation only. Same pattern as FE-UI-014/015. (Story text called this FE-UI-014; renumbered because FE-UI-014 is the Reports page.)

## Changed
- `src/features/monitoring/NotificationSettingsPage.tsx` — markup/classNames only: `.so-ntf` wrapper, breadcrumb (Home › Account › Notification settings), bell icon in header, Mail/Bell icon tiles per row. The "Account" eyebrow pill is replaced by the breadcrumb.
- `src/styles/layout.scss` — new `FE-UI-016` block scoped under `.so-ntf`.
- `src/components/icons.tsx` — added plain `Bell` icon.
- `src/features/monitoring/NotificationSettingsPage.test.tsx` — new (load, toggle + save payload, error).

## Unchanged
State, effects, `handleToggle`, `handleSave`, "Saving…/Saved!" label, error alert, loading text, `api/reportsApi.ts`, `types/reports.ts`, routes, nav, copy.

## Decisions
- Accent uses brand cyan (`$so-cyan-deep`), not Figma purple, consistent with FE-UI-013/014/015.
- "Account" crumb is plain text (no `/account` route).
- Shared `.so-toggle-row` / `.so-fix__actions` rules untouched; overrides are scoped to `.so-ntf`.

## Pre-existing (not fixed)
"Saved!" is not in an aria-live region; no role guard on the page.
