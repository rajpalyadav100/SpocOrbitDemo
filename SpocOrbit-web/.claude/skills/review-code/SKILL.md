---
name: review-code
description: Review only the files created or modified for the current story in spoc-orbit-web against repo conventions (structure, state, API, forms, tables, a11y, tests). Read-only; reports findings.
---

# review-code

## Scope
Run `git status` / `git diff` and review ONLY files changed for the current story. Do not review untouched code or fix unrelated issues (list them under "Noted, out of scope" at most).

## Checklist
**Structure** — files in the right place (`features/<name>/`, `api/`, `types/`); imports relative; dependency direction `api` ← slices ← pages; no component importing a slice unless precedent exists.
**Routing/nav** — route inside `ProtectedRoute` > `AppShell` in `AppRoutes.tsx`; `navLinks.ts` updated if navigable.
**State** — shared state uses the slice template (status/error/items, `rejectWithValue(toErrorMessage)`, registered in `store.ts`); page data uses `useState` + `useEffect`; effects have correct deps and handle unmount (`active` flag) where relevant.
**API** — uses shared `api` instance, unwraps `data.payload!`, types updated in `types/*`, headers (`If-Match`, `Idempotency-Key`) handled when needed; matches backend contract.
**Forms** — `noValidate`, local `validate()`, `Field` with unique names, `aria-invalid`/`describedby` intact, errors in `Alert`, buttons disabled while pending.
**Tables/lists** — `so-table` in `so-table-scroll`, `scope="col"`, `aria-label`, empty/loading/error states present.
**Styling** — `so-` BEM classes, tokens, no new global overrides, no dead neumorphic code.
**A11y** — labels, icon-button `aria-label`, keyboard operability, no new `div` buttons.
**Don't-assume list** — no invented modal, i18n, lazy loading, role guard, Context, form lib.
**Tests** — new logic covered (see `create-tests`); `npm run typecheck`, `lint`, `test` results stated honestly.
**Hygiene** — ticket-id comments like neighbours, no console logs/secrets, no leftover mocks, no unrelated edits.

## Output
Findings ordered by severity, each with file:line, issue, and concrete fix. State what was checked and what was not run.
