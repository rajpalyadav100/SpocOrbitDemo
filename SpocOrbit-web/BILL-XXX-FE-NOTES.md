# BILL-XXX-FE — Billing Cancellation & Plan Access Experience

## Proposed contract for BILL-XXX-BE (FE builds against this; types are hand-copied in `src/types/billing.ts`)

`GET /v1/plans/current` — new **optional** fields (missing = `false`/`null`, so the page looks as it does today):

| Field | Type | Meaning |
|---|---|---|
| `cancelAtPeriodEnd` | bool | Cancellation is scheduled |
| `cancellationEffectiveAt` | date \| null | When the cancellation takes effect |
| `accessThroughAt` | date \| null | Paid features available until |
| `canManageBilling` | bool | Caller may manage billing (Owner today; backend decides) |
| `canCancel` | bool | Paid, active, not scheduled, and caller may cancel |
| `canReactivate` | bool | Scheduled, provider supports reversal, and caller may do it |
| `lastEndedSubscription` | `{ planName, endedAt, fallbackPlanName }` \| null | Set after a paid subscription ended |

| Endpoint | Headers | Payload |
|---|---|---|
| `POST /v1/billing/subscription/cancel/preview` | — | `{ planName, status, timing: 'EndOfPeriod'\|'Immediate', effectiveAt, accessThroughAt, fallbackPlanName }` |
| `POST /v1/billing/subscription/cancel` | `Idempotency-Key` | `{ status, cancelAtPeriodEnd, effectiveAt, accessThroughAt }` — only after the provider confirms |
| `POST /v1/billing/subscription/reactivate` | `Idempotency-Key` | same shape |

`UsageItem.overLimit?: bool` (FE falls back to `used > limit`, display only).

Error codes (in `errors.code`): `BILLING.NOT_CANCELLABLE`, `BILLING.CANCELLATION_ALREADY_SCHEDULED`, `BILLING.ALREADY_CANCELLED`, `BILLING.REACTIVATION_NOT_ALLOWED` (all four make the page refresh), plus existing `BILLING.OWNER_REQUIRED`, `BILLING.PROVIDER_*`.

## Changed
- `src/types/billing.ts`, `src/api/plansApi.ts` — contract above (`previewCancellation`, `cancelSubscription`, `reactivateSubscription`).
- `src/features/billing/billingSlice.ts` — `currentError` / `usageError` (refresh failures were silent).
- `src/features/billing/billingLib.ts` — new error messages, `STALE_SUBSCRIPTION_CODES`, `offpage_seo` label/order, `dateText`, `usageView`.
- `src/features/billing/BillingPage.tsx` — banner actions (Cancel / Resume), scheduled pill + dates, non-owner note, fallback-plan Alert, refresh-error Alert with Retry, over-limit usage, Off-Page icon, refetch on workspace switch and when the tab becomes visible, focus to the plan status after a change, toasts.
- New: `CancelPlanDialog.tsx`, `ReactivatePlanDialog.tsx`, `useSubscriptionChange.ts` (shared busy/idempotency/error logic; separate file for the react-refresh lint rule).
- `src/styles/layout.scss` — `BILL-XXX-FE` additions inside `.so-bill` and `.so-bill__dialog`.
- Tests: `BillingPage.test.tsx` (new describe), `src/api/plansApi.test.ts`.

## Decisions
- Visibility comes only from backend flags; no role or plan-code check decides Cancel/Resume.
- Dates are always backend values; `currentPeriodEnd` is never used as the access-through date.
- No history module exists on the page, so none was added (FE-10): feedback is toasts + banner/Alert states.
- New elements reuse existing components and `.so-bill` tokens (no design for them in the screenshot). With today's API response the page renders exactly as before.
- Dialog close (Esc / Keep my plan) is ignored while the request is in flight.
- "Not included" replaces `∞` only for a disabled feature with no limit; other usage text is unchanged.

## FE-09 audit (402 handling elsewhere) — not changed
All features handle 402 locally and show an upgrade message; none shows `limit`/`used` from the 402 body:
`offpage/lib.ts`, `offpage/campaigns/lib.ts`, `offpage/content/{EditorPage,GenerateDialog,GenerationPage,WizardPage}.tsx`,
`offpage/backlinks/ExtractBacklinksPage.tsx`, `offpage/discovery/NewDiscoveryRunPage.tsx`, `offpage/opportunities/WizardPage.tsx`,
`offpage/roi/lib.ts`, `offpage/strategy/lib.ts`, `dashboard/useDashboardData.ts`, `api/cmsApi.ts`.
`onpage/auditSchedule/lib.ts` includes the server text. Adding `limit`/`used` needs a shared helper across ~13 features — follow-up story.

## Pre-existing (not fixed)
- Feature-code drift: backend `integration_github`, `integration_azuredevops` have no FE labels; FE `monthly_scans`, `api_access` are not in `FeatureCodes.cs`.
- `FE-UI-015-BILLING-NOTES.md` says the accent is cyan; the scss uses purple (FE-UI-018).
