# SpocOrbit Platform — Web

React + TypeScript (Vite) + Bootstrap 5, with **Redux Toolkit** as the centralised store
and the SpocOrbit theme. Organised to match the house project conventions.

```bash
cp .env.example .env
npm install
npm run dev        # http://localhost:5173
npm run build      # type-check + production bundle
npm run typecheck
npm run lint
```

The dev server proxies `/api` to the API on `http://localhost:5080` (see `vite.config.ts`);
override with `VITE_API_BASE_URL` in `.env`.

## Structure

```
src/
├── api/              axios instance (client.ts) + one file per domain (authApi, pingApi)
├── app/              Redux store.ts + typed hooks.ts (useAppDispatch/useAppSelector)
├── auth/             ProtectedRoute (reads the auth slice)
├── brand/            brand.ts (SpocOrbit names/colours/storage keys) + palette.ts + theme.ts
├── components/       flat shared UI: AppShell, SidebarNav, Topbar, Logo, Button, Field,
│                     Card, StatCard, navLinks.ts
├── features/
│   ├── auth/         authSlice.ts (Redux) + LoginPage.tsx
│   └── dashboard/    dashboardSlice.ts (Redux) + DashboardPage.tsx
├── hooks/            useSessionExpiry.ts
├── routes/           AppRoutes.tsx, NotFoundPage, PlaceholderPage
├── styles/           _tokens.scss, _neumorphic.scss, theme.scss, layout.scss, index.scss
├── types/            common.ts (ApiResponse, PagedResult, roles), auth.ts, index.ts
├── App.tsx           BrowserRouter + session-expiry wiring
└── main.tsx          Redux <Provider> + StrictMode
```

## Redux Toolkit (centralised store)

All shared application state lives in one store (`src/app/store.ts`). Each feature owns a
slice registered there:

| Slice | State | Thunks |
|---|---|---|
| `auth` | user, token, status, error | `login` (calls `/v1/auth/login`), plus `devSignIn`/`signOut` actions |
| `dashboard` | apiStatus, apiMessage, serverTimeUtc | `checkApi` (calls `/v1/ping`) |

Components read state with the typed `useAppSelector` and dispatch with `useAppDispatch`
(`src/app/hooks.ts`). The token is persisted by the api client and rehydrated into the auth
slice on load, so a refresh keeps the session.

> `login` targets the real endpoint delivered in **DG-AUTH-001**. Until then the sign-in
> screen dispatches `devSignIn` to seed a placeholder session so the shell is navigable.

## Design system

Clean, flat admin UI (plain sidebar + top navbar with search and user menu), SpocOrbit palette in
`src/styles/_tokens.scss`: cyan `#159FD8`, navy `#133551`, light surface `#F4F6FA`. Icons via
`lucide-react`. Typography: Poppins (display) + Inter (body).
