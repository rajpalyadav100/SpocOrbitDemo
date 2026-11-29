---
name: add-web-feature
description: Add a page or feature to the React SPA (types, api file, Redux slice, page, route, nav) following devgrowth-web conventions. Use when the story has a UI part.
---

# Add Web Feature

Scope: only the UI the story needs. Working dir `devgrowth-web/src`. Reference: `features/websites/` (`WebsitesPage.tsx`, `websitesSlice.ts`), `api/websitesApi.ts`.

## Steps
1. Types: `types/<x>.ts` (camelCase fields, PascalCase string-union enums, ISO date strings); re-export from `types/index.ts`. Mirror the backend payload exactly.
2. API: `api/<x>Api.ts` with plain async functions: `const { data } = await api.get<ApiResponse<T>>('/v1/...'); return data.payload!` using the shared client in `api/client.ts` (cookies, refresh interceptor already handled). Paths always start `/v1/`.
3. Slice: `features/<x>/<x>Slice.ts` with `createAsyncThunk<Return, Arg, { rejectValue: string }>` that `try/catch`es and `rejectWithValue(toErrorMessage(e))`; state `{ items, status: 'idle'|'loading'|'ready'|'error', error }`; register in `app/store.ts`. Use `useAppDispatch/useAppSelector`.
4. Page: `features/<x>/<X>Page.tsx` using `PageHeader`, `Card`, `Field`, `Button`, `Alert`; dispatch fetch in `useEffect`; render loading/error/empty/table states; handle rejection with `.unwrap()` in try/catch. Client validation mirrors the server rules (`noValidate` forms, `errors` map).
5. Route: add inside the `ProtectedRoute`/`AppShell` block in `routes/AppRoutes.tsx`; nav entry in `components/navLinks.ts`.
6. Styles: reuse `dg-*` classes; add new ones to `styles/layout.scss` or `theme.scss` only if needed.
7. Verify: `npm run lint` and `npm run build`.

## Checklist
- No tokens in JS state/localStorage (HttpOnly cookies).
- Plan-limit 402 errors surface via the error message; do not swallow rejections.
- No new dependencies unless the story requires it.
