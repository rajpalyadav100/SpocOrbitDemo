import { api } from './client';
import type { ApiResponse } from '../types';
import type {
  Plan, CurrentPlan, UsageSnapshot, UpgradePreview, CheckoutSession, VerifyPaymentRequest, CancellationPreview, SubscriptionChangeResult,
  SubscriptionCancellationResponse,
} from '../types/billing';

/** BILL-XXX: the plan an organization moves to when a paid plan ends (backend product policy). */
const FALLBACK_PLAN_NAME = 'Free';

export async function listPlans(): Promise<Plan[]> {
  const { data } = await api.get<ApiResponse<Plan[]>>('/v1/plans');
  return data.payload ?? [];
}

export async function currentPlan(): Promise<CurrentPlan> {
  const { data } = await api.get<ApiResponse<CurrentPlan>>('/v1/plans/current');
  return toCurrentPlan(data.payload!);
}

/** BILL-XXX: fills the Billing UI's view fields from the backend's cancellation fields. */
function toCurrentPlan(p: CurrentPlan): CurrentPlan {
  return {
    ...p,
    cancellationEffectiveAt: p.cancelAt ?? null,
    accessThroughAt: p.accessUntil ?? null,
    canReactivate: p.canResume ?? false,
  };
}

function toChangeResult(r: SubscriptionCancellationResponse): SubscriptionChangeResult {
  return {
    status: r.status,
    cancelAtPeriodEnd: r.status === 'cancellation_scheduled',
    effectiveAt: r.cancelAt,
    accessThroughAt: r.accessUntil,
  };
}

export async function getUsage(): Promise<UsageSnapshot> {
  const { data } = await api.get<ApiResponse<UsageSnapshot>>('/v1/usage');
  return data.payload!;
}

/** FE-FIX-BILL-001 API 1: the exact price and limit changes for an upgrade. The client sends only the plan code and interval. */
export async function previewUpgrade(planCode: string, interval: string): Promise<UpgradePreview> {
  const { data } = await api.post<ApiResponse<UpgradePreview>>('/v1/billing/upgrade/preview', { planCode, interval });
  return data.payload!;
}

/** API 2: starts a provider checkout. The same `Idempotency-Key` returns the original session, so a retry is safe. */
export async function createCheckoutSession(planCode: string, interval: string, idempotencyKey: string): Promise<CheckoutSession> {
  const { data } = await api.post<ApiResponse<CheckoutSession>>(
    '/v1/billing/checkout-sessions',
    { planCode, interval },
    { headers: { 'Idempotency-Key': idempotencyKey } },
  );
  return data.payload!;
}

/** FE-BILL-002 API 3: sends Razorpay's payment response to the server, which checks the signature. The plan is not changed by this call's success alone. */
export async function verifyPayment(sessionId: string, request: VerifyPaymentRequest): Promise<void> {
  await api.post(`/v1/billing/checkout-sessions/${encodeURIComponent(sessionId)}/verify`, request);
}

/** DG-FIX-BILL-003: closes an abandoned Open checkout session so another plan can be chosen. Safe to repeat; a paid session is left alone. */
export async function cancelCheckoutSession(sessionId: string): Promise<void> {
  await api.post(`/v1/billing/checkout-sessions/${encodeURIComponent(sessionId)}/cancel`);
}

/**
 * BILL-XXX: what a cancellation would do. The backend has no preview endpoint: cancellation is always at the end of
 * the paid period, and GET /v1/plans/current already carries the paid-through date. Nothing changes.
 */
export async function previewCancellation(): Promise<CancellationPreview> {
  const current = await currentPlan();
  const until = current.accessThroughAt ?? current.currentPeriodEnd;
  return {
    planName: current.plan.name,
    status: current.status,
    timing: 'EndOfPeriod',
    effectiveAt: until,
    accessThroughAt: until,
    fallbackPlanName: FALLBACK_PLAN_NAME,
  };
}

/**
 * BILL-XXX: schedules cancellation at the end of the paid period. The server's conditional update makes a repeat safe
 * (it answers 409 BILLING.CANCEL_ALREADY_SCHEDULED, which refreshes the page), so no idempotency header is sent;
 * the key parameter is kept for `useSubscriptionChange`.
 */
export async function cancelSubscription(_idempotencyKey?: string): Promise<SubscriptionChangeResult> {
  const { data } = await api.post<ApiResponse<SubscriptionCancellationResponse>>(
    '/v1/billing/subscription/cancel',
    { cancellationTiming: 'period_end' },
  );
  return toChangeResult(data.payload!);
}

/** BILL-XXX: withdraws a scheduled cancellation (only offered while the backend says `canResume`). */
export async function reactivateSubscription(_idempotencyKey?: string): Promise<SubscriptionChangeResult> {
  const { data } = await api.post<ApiResponse<SubscriptionCancellationResponse>>('/v1/billing/subscription/resume');
  return toChangeResult(data.payload!);
}

/** API 4: server-side status of a checkout session (the only source of truth for "payment completed"). */
export async function getCheckoutSession(sessionId: string): Promise<CheckoutSession> {
  const { data } = await api.get<ApiResponse<CheckoutSession>>(`/v1/billing/checkout-sessions/${encodeURIComponent(sessionId)}`);
  return data.payload!;
}
