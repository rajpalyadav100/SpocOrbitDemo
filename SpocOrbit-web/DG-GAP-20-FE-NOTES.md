# GAP-20 — Fix the frontend lint errors (frontend notes)

## Decision
`.eslintrc.cjs` sets `@typescript-eslint/no-unused-vars` to `['error', { argsIgnorePattern: '^_', varsIgnorePattern: '^_' }]`.
A leading `_` now marks a name that is unused on purpose. No source files changed.

## Why not remove the names
- `growthManagerApi.ts` `updateTask(_websiteId, _id, _input, _eTag)`: `TaskCreatePage.tsx` calls it with 4 arguments, so removing them breaks `tsc -b` (and CI's build).
- `plansApi.ts` `cancelSubscription` / `reactivateSubscription(_idempotencyKey)`: `useSubscriptionChange` passes a key, and `BillingPage.test.tsx` checks that a retry reuses it.
- `campaignsApi.ts` `submitNow: _s` is a destructured **variable**, used to strip `submitNow` from the POST body. That is why `varsIgnorePattern` is needed as well as `argsIgnorePattern`.

## Scope
- Clears the 7 `_`-prefixed errors. The other 2 (`canEdit`, `GmAgent`) are fixed by GAP-19, and lint reaches 0 errors only once both are merged.
- The 44 warnings are left for a separate ticket.
- No tests: the change is lint configuration only, with no runtime behaviour.
