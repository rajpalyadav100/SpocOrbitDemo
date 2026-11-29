---
name: add-redux-state
description: Add a Redux Toolkit slice to spoc-orbit-web using the repo's async-thunk template (status/error/items), register it in the store, and consume it with typed hooks. Use only for shared state; page-local data uses useState.
---

# add-redux-state

Reference: `features/websites/websitesSlice.ts` (canonical), `features/billing/billingSlice.ts`, `features/organization/organizationSlice.ts` (chained thunks), `app/store.ts`, `app/hooks.ts`.

## When
Only for state shared across pages/shell (currently auth, dashboard, ui, organization, billing, websites). Per-page data (SEO, a11y, problems, reports) stays in component `useState`.

## Steps
1. Create `features/<feature>/<feature>Slice.ts`.
2. State: `{ items: T[]; status: 'idle'|'loading'|'ready'|'error'; error: string | null }` (`initialState` const).
3. Thunks:
   ```ts
   export const fetchX = createAsyncThunk<X[], void, { rejectValue: string }>('x/fetch', async (_, { rejectWithValue }) => {
     try { return await listX(); } catch (err) { return rejectWithValue(toErrorMessage(err)); }
   });
   ```
   Action types `'<slice>/<verb>'`; suffix a thunk with `Thunk` only on a name clash (`archiveWebsiteThunk`). Import `toErrorMessage` from `api/client`, API calls from `api/<domain>Api`.
4. `extraReducers`: pending → `status='loading'`; fulfilled → set items, `status='ready'`; rejected → `status='error'`, `error = action.payload ?? 'fallback'`. Mutations update/remove items locally.
5. Register the reducer in `app/store.ts`. Use `useAppDispatch`/`useAppSelector` only.
6. Page usage: `useEffect(() => { void dispatch(fetchX()); }, [dispatch])`; submit handlers `await dispatch(thunk(arg)).unwrap()` in try/catch.
7. Tests: build a minimal store `configureStore({ reducer: { x: xReducer } })` with `Provider` + `MemoryRouter` (see `ProblemDashboardPage.test.tsx`).

## Pitfalls
- No RTK Query, Context, `createSelector` or persistence in this repo.
- `authSlice` has a different status union and a side effect (`setActiveOrganization`) — don't copy it for ordinary slices.
- Slices must not import from components.
