---
name: create-tests
description: Generate the minimum vitest/testing-library tests needed for the current spoc-orbit-web story, following the two existing test patterns (API module mock, page with minimal store).
---

# create-tests

## Scope
Only code created or changed in the current story. Minimum tests that cover acceptance criteria — happy path, empty state, error path. No backfilling of untested old code, no coverage chasing.

## Setup facts
vitest + jsdom + globals; `src/setupTests.ts` loads jest-dom. Libraries available: `@testing-library/react`, `jest-dom`. NOT installed: user-event, MSW. Tests are co-located: `*.test.ts(x)`. Run: `npm test` (and `npx vitest run <file>`).

## Patterns
**API module** (`api/problemsApi.test.ts`):
```ts
vi.mock('./client', () => ({ api: { get: vi.fn() } }));
import { api } from './client';
beforeEach(() => vi.mocked(api.get).mockReset());
// mockResolvedValue({ data: { payload } }); assert URL, params, unwrapped payload
```
**Page** (`features/problems/ProblemDashboardPage.test.tsx`): `vi.mock` the `api/*Api` modules the page uses; minimal `configureStore({ reducer: { websites: websitesReducer } })` with only slices the page needs; render in `<Provider store><MemoryRouter>…`; use `waitFor` + `screen.getByText`/role queries; cases: data loads, empty state, API error (`Alert` text).
**Slice**: dispatch against a real `configureStore` with the API module mocked; assert `status`/`items`/`error`.
Use `fireEvent` for interactions (no user-event).

## Steps
1. List behaviours changed by the story; map each to one test.
2. Reuse the mock/store setup of the nearest existing test.
3. Assert user-visible output (text, roles, aria attributes), not implementation details.
4. Run the new tests, then `npm test`; report real results, including failures.

## Pitfalls
- Import the mocked module after `vi.mock`; reset mocks in `beforeEach`.
- Don't use the full app store when a minimal one suffices.
- Backend tests (xUnit, hand-written fakes, no mocking library) are out of scope here — follow `DevGrowth.Platform/CLAUDE.md` for those.
