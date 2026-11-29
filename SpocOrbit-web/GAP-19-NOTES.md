# GAP-19 — Fix the frontend build (FE)

`npm run typecheck` reported 6 errors, so `npm run build` failed. All six are fixed at the type level, and runtime behaviour is unchanged.

| File | Error | Fix |
|---|---|---|
| `features/billing/BillingPage.tsx` | `checkout` widened to `string` inside the state object. | Added the local guard `isCheckoutResult(v): v is 'success' \| 'cancelled'`. It runs the same check as before. |
| `features/onpage/linksImages/lib.ts` | `LiTabKey` was imported but not exported. | `export type { LiTabKey }`. |
| `features/offpage/campaigns/DashboardPage.tsx` | `canEdit` was never read. | Removed it from the destructure. The dashboard gates on `can` only. `useCampaigns()` still exposes `canEdit`. |
| `features/offpage/growthmanager/AgentsPage.tsx` | `GmAgent` was never read. | Removed the import. |
| `features/onpage/ContentQualityIssueDetailPage.test.tsx` | The status mock returned a `CqIssue`. | It now returns a `CqStatusResult` literal. The page ignores the value. |
| `features/auth/LoginPage.test.tsx` | `react-router-dom` doesn't export `InitialEntry`. | Added a local `type InitialEntry = NonNullable<MemoryRouterProps['initialEntries']>[number]`. |

## Unrelated (not fixed)
- `api/contentQualityApi.test.ts:39`: the untyped payload mock has no `ruleCode`.
