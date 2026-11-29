# BILL-XXX-BE — Subscription Cancellation & Plan-Based Entitlement Sync

> Replace `BILL-XXX` (here and in code comments) with the assigned story id.

## Decisions (approved)
- **Cancellation is local and end-of-period only.** Razorpay is integrated through one-time Orders, so there is no
  provider subscription to cancel. `POST /api/v1/billing/subscription/cancel` sets `cancel_at_period_end`; the paid plan
  stays effective until `current_period_end`, then the subscription moves to **Free** (existing fallback policy).
  Stripe (disabled) keeps its `customer.subscription.deleted` webhook path.
- **Resume** (`POST /api/v1/billing/subscription/resume`) is allowed only while the period is running. After it ends
  a new checkout is required (409 `BILLING.SUBSCRIPTION_ENDED`).
- **Owner only.** There is no billing-admin role; `BillingService.EnsureOwner` returns 403 `BILLING.OWNER_REQUIRED`.
- **Tenant** comes from the JWT; the request body takes no organization id.
- **Duplicate cancel** → 409 `BILLING.CANCEL_ALREADY_SCHEDULED` (conditional UPDATE; races change nothing).
- **Scheduled scans count** against `monthly_scans`; over quota the scheduler skips the occurrence and advances.

## Effective plan (one rule)
`SubscriptionLifecycle.HasEnded` is used by `PlanService.GetCurrentPlanAsync` (and so by every `EntitlementService`
check) and by `BillingService.GetCurrentAsync`. A subscription no longer grants its plan when:
1. status is `Canceled` / `Expired` (previously `PlanService` ignored status — fixed), or
2. it is cancelled and `now >= current_period_end`, or
3. lapsed-expiry is enforced and `now >= current_period_end + grace` (see rollout below).

The check is time-based, so access ends on time even if the worker runs late. `GET /api/v1/plans/current` gains
additive fields: `cancelAtPeriodEnd`, `cancelAt`, `accessUntil`, `cancelRequestedAt`, `canCancel`, `canResume`.
`GET /api/v1/usage` items gain `overLimit` (used > limit).

## Expiry pass
`BillingReconciliationWorker` (existing, `Billing:Reconciliation:Enabled`) now also calls
`IBillingService.ExpireDueSubscriptionsAsync` each tick. Rows are moved with a guarded UPDATE
(`plan_id` + `current_period_end` must still match) → idempotent and safe against a concurrent upgrade. The Free row
gets period `[now, now]` (same shape as the Stripe cancellation path) and `canceled_at = now`.
Usage counters, usage history, websites, members, crawl data and reports are **not** touched.

## Rollout of lapsed (not cancelled) expiry — `Billing:Subscription`
| Setting | Default | Meaning |
|---|---|---|
| `ExpireLapsedEnabled` | `false` | Expire paid plans whose period passed without a cancellation |
| `ExpireLapsedDryRun` | `true` | Only log `Billing.Subscription.ExpiryDryRun lapsed={Count}`; no access change |
| `LapsedGraceHours` | `24` | Grace after period end (0–720) |

Cancelled subscriptions always expire regardless of these flags. **Enabling lapsed expiry will move every paid org
whose `current_period_end` (purchase + 1 month; Orders never renew) has passed to Free.** Before switching it on:
run with `ExpireLapsedEnabled=true` + dry run, review the count, agree customer comms / a renewal story with the PO.

## Webhook ordering
`InvoicePaid` / `SubscriptionActive` (subscription branch) are ignored when the subscription is terminal, already on
Free, or the event's period end is not newer than the stored one. A new checkout completion clears a scheduled
cancellation (`ApplyPlanAsync`).

## Audit (usage_events, delta 0)
`billing.cancel_scheduled`, `billing.cancel_resumed`, `billing.subscription_expired` (note `cancelled` / `lapsed` /
`provider`), plus the existing `billing.plan_changed` (`PRO->FREE`).

## Schema
`V082__subscription_cancellation.sql`: `subscriptions.cancel_at_period_end`, `cancel_requested_at`,
`cancel_requested_by`, `canceled_at`, filtered index `ix_subscriptions_period_end_due`. Additive, idempotent.
(Migrations are keyed by full script name, so the duplicate V035/V036/V065/V076 numbers do not collide.)

## Known limitations / follow-ups
- `api_access` has no surface to gate (no API keys / public API). The future API-key story must check
  `FeatureCodes.ApiAccess`.
- No renewal / dunning for Razorpay Orders.
- `onpage_cms_changes_per_month` is not in `EntitlementService.MonthlyFeatures` (counts as a stock counter) —
  pre-existing, out of scope.
- CLAUDE.md names the frontend `devgrowth-web/`; the app is `GrowthOrbit/SpocOrbit-web`.
- FE (BILL-XXX-FE): `src/types/billing.ts` (`CurrentPlan`, `UsageItem`), `src/api/plansApi.ts`
  (`cancelSubscription`, `resumeSubscription`), `BillingPage.tsx`, `billingLib.ts` (new error codes).
