# CLAUDE.md — spoc-orbit-web

React 18 + TypeScript + Vite SPA for the SpocOrbit Platform. Backend lives in `../SpocOrbit.Platform` (has its own `CLAUDE.md`; read it for any API-side change). Its routes are nested, e.g. `/v1/websites/{id}/crawl/jobs`.

## Commands
`npm run dev` (port 5173, `/api` proxied to `localhost:5080`) · `npm run build` (`tsc -b && vite build`) · `npm run typecheck` · `npm run lint` · `npm test` (vitest run).
CI runs lint + build only; run `typecheck` and `test` yourself.

## Stack
React 18, Redux Toolkit + react-redux, react-router v6, axios, Bootstrap 5 + SCSS, vitest + @testing-library/react (jsdom). Strict TS (`noUnusedLocals/Parameters`). Relative imports only (no path aliases).

## Structure (`src/`)
- `api/` — axios `client.ts` + one `<domain>Api.ts` per domain. Imports only `client` and `types`.
- `app/` — `store.ts`, typed `hooks.ts` (`useAppDispatch`, `useAppSelector`).
- `auth/ProtectedRoute.tsx`, `hooks/useSessionExpiry.ts`, `brand/`.
- `components/` — flat shared UI: `AppShell`, `Navbar`, `SidebarNav`, `PageHeader`, `Card`, `Button`, `Alert`, `StatCard`, `Field`, `ErrorBoundary`, `icons.tsx`, `navLinks.ts`.
- `features/<name>/` — pages, panels, optional `<name>Slice.ts`.
- `routes/` — `AppRoutes.tsx` (single route table), `NotFoundPage`, `PlaceholderPage`.
- `styles/` — `_tokens.scss`, `theme.scss`, `layout.scss`.
- `types/` — one file per domain, re-exported from `types/index.ts`; hand-copied from backend contracts.

Dependency direction: `api` <- slices <- pages. Pages may import `components/`, `app/hooks`, `api/*`, `types/*`, and another feature's slice (existing precedent: `fetchWebsites`).

## Conventions
- Pages: `<Thing>Page.tsx`, named export, lowercase feature folder. Composition is `<> <PageHeader/> <Card>…</Card> </>` inside `AppShell`.
- Routing: add `<Route>` in `routes/AppRoutes.tsx` under the `ProtectedRoute` > `AppShell` layout route; add nav entries to `NAV_GROUPS` in `components/navLinks.ts`. Static imports (no lazy loading).
- Redux slice template: `createAsyncThunk<Return, Arg, {rejectValue: string}>` with `try/catch -> rejectWithValue(toErrorMessage(err))`; state `{ items, status: 'idle'|'loading'|'ready'|'error', error }`; action types `'<slice>/<verb>'`; register in `app/store.ts`. Redux holds auth, org, billing, websites, ui, dashboard only.
- Page-local fetch (SEO, a11y, problems, reports, notifications, fixes, verification): `useState` data/loading/error + `useEffect` + `toErrorMessage`.
- API functions: `const { data } = await api.get<ApiResponse<T>>(url); return data.payload!`; verb names `listX/getX/createX/updateX/deleteX`.
- Forms: local `useState`, local `validate(): Errors` (helpers in `features/auth/validation.ts`), `noValidate` + `onSubmit` with `preventDefault`, `Field` for text inputs, form-level `<Alert variant="error">`, `dispatch(thunk).unwrap()` in try/catch, buttons disabled with "Saving…" labels.
- Tables: `<table className="so-table">` inside `so-table-scroll`, `scope="col"`, table `aria-label`; badges `so-badge--<value>`; pagination `<nav className="so-pagination" aria-label>`; empty state `div.so-empty` > `.so-empty__title` + `.so-text-muted`; loading is plain text.
- Edit mode: in-place (row loaded into the add-form above the table) or inline `Card` panel with `onClose` — see `WebsitesPage`.
- Styling: `so-block__element--modifier` classes in `layout.scss` (comment blocks by ticket id), colours from `_tokens.scss`, Bootstrap utilities allowed.
- Comments reference ticket ids (`DG-<AREA>-NNN`). Each ticket gets a root `DG-*-NOTES.md`.

## HTTP / auth behaviour
HttpOnly cookie auth (`withCredentials`); no tokens in JS. `client.ts` adds `X-Organization-Id`, single-flight refresh on 401, then session-expired event. Backend error codes the UI may meet: 402 (entitlement: `upgradeRequired, feature, limit, used`), 409 (`FIX.VERIFICATION_REQUIRED`), 412/428 (If-Match / Idempotency-Key), 422 (validation), 429. Success is always HTTP 200 with the `ApiResponse<T>` envelope. Server field errors are flattened into one string.

## Does NOT exist — do not assume
i18n, dark mode, lazy loading/code splitting, role-based route guards (role checks are inline in `MembersPage`), React Context, RTK Query, form library, a chart library (`onpage` draws its donut as inline SVG), skip link / `<main>` landmark, a listener for the forbidden event, `jsx-a11y` lint. (`Dialog`, `Drawer`, `Toast`, `.so-skeleton` and `aria-live` regions DO exist.)

## Do not copy (dead / stale)
`components/Topbar.tsx`, `styles/_neumorphic.scss`, `api/authMock.ts`; `README.md` claims about `lucide-react`, `devSignIn` and localStorage tokens are stale. Icons are in `components/icons.tsx`.

## Testing
About 25 test files exist; the two original patterns are: `api/problemsApi.test.ts` (`vi.mock('./client')`) and `features/problems/ProblemDashboardPage.test.tsx` (mock API modules, minimal `configureStore`, `Provider` + `MemoryRouter`, `waitFor`). Co-locate `*.test.ts(x)` with source.

## Mistakes to avoid
- Changing an API shape without updating `types/*` and `api/*Api.ts` together with the backend.
- Two `Field`s with the same `name` on a page (id collision); using `Field` for select/textarea/checkbox (unsupported).
- Duplicating badge/class helper functions again when a shared one would do — check the existing page first.
- Destructive actions currently have no confirm; do not invent a modal pattern unless the story requires it.
- Importing `signOut` from `authSlice` (not exported).

## Scope
Work only on the current story. Note unrelated problems; do not fix them.

## Rename note (FE-REN-001)
Product is now **SpocOrbit**. CSS prefix is `so-` (`--so-*`, `.so-*`, `$so-*`); legacy names live only in `src/compat/legacyBrand.ts`; `src/compat/migrateStorageKeys.ts` moves old `dg.*`/`devgrowth.*` storage keys to `spocorbit.*` at startup; page titles come from `src/routes/routeTitles.ts`. The `../DevGrowth.Platform` backend path stays until BE-REN-001 renames that folder.
