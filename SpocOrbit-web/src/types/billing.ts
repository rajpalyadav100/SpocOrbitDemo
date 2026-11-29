export interface LimitValue {
  numericLimit?: number | null;
  isEnabled: boolean;
}

export interface PlanFeature extends LimitValue {
  featureCode: string;
}

export interface Plan {
  id: string;
  code: string;            // 'Free' | 'Starter' | 'Pro' | 'Agency' | ...
  name: string;
  monthlyPrice: number;
  currency: string;
  isActive: boolean;
  features: PlanFeature[];
}

export interface CurrentPlan {
  organizationId: string;
  plan: Plan;
  status: string;
  currentPeriodEnd: string | null;
  // BILL-XXX-BE CurrentPlanResponse fields, as sent by GET /v1/plans/current.
  cancelAtPeriodEnd?: boolean;
  /** Set only while a cancellation is scheduled (= the paid period end). */
  cancelAt?: string | null;
  /** Paid-through date of a paid plan that is still in effect. */
  accessUntil?: string | null;
  cancelRequestedAt?: string | null;
  /** A scheduled cancellation can still be withdrawn (period not over). Not role-aware: the page also checks the owner. */
  canResume?: boolean;
  // BILL-XXX-FE view fields, filled from the fields above by `currentPlan()` in plansApi.ts.
  cancellationEffectiveAt?: string | null;
  accessThroughAt?: string | null;
  /** The caller may manage this organization's billing (decided by the backend). */
  canManageBilling?: boolean;
  /** A paid plan is in effect and no cancellation is scheduled (BILL-XXX-BE; not role-aware). */
  canCancel?: boolean;
  /** A scheduled cancellation can be reversed with the provider and the caller may do it. */
  canReactivate?: boolean;
  /** Set after a paid subscription ended and the organization moved to the fallback plan. Not sent by BILL-XXX-BE yet. */
  lastEndedSubscription?: EndedSubscription | null;
}

export interface EndedSubscription {
  planName: string;
  endedAt: string;
  fallbackPlanName: string;
}

/** BILL-XXX-BE SubscriptionCancellationResponse (POST /v1/billing/subscription/cancel | resume). */
export interface SubscriptionCancellationResponse {
  status: 'cancellation_scheduled' | 'active';
  plan: string;             // upper-case code, e.g. 'PRO'
  cancelAt: string | null;
  accessUntil: string;
}

// BILL-XXX-FE view models used by the cancel / resume dialogs (built by plansApi.ts from the payloads above).
export type CancellationTiming = 'EndOfPeriod' | 'Immediate';

export interface CancellationPreview {
  planName: string;
  status: string;
  timing: CancellationTiming;
  effectiveAt: string | null;
  accessThroughAt: string | null;
  fallbackPlanName: string;
}

export interface SubscriptionChangeResult {
  status: string;
  cancelAtPeriodEnd: boolean;
  effectiveAt: string | null;
  accessThroughAt: string | null;
}

// FE-FIX-BILL-001: copied from the backend's UpgradePreviewResponse / CheckoutSessionResponse (BE-FIX-BILL-001).
export interface UpgradeChange {
  limit: string;            // display label, e.g. 'Websites'
  from: number | null;      // null = not enabled / no numeric limit
  to: number | null;
}

export interface UpgradePreview {
  currentPlan: string;      // upper-case code, e.g. 'FREE'
  targetPlan: string;       // e.g. 'PRO'
  amount: number;
  currency: string;
  interval: string;
  prorationAmount: number | null;
  requiresCheckout: boolean;
  changes: UpgradeChange[];
}

// FE-BILL-002: 'PaymentVerified' / 'Active' come from the Razorpay flow; 'Completed' is the Stripe-era terminal state.
export type CheckoutStatus = 'Open' | 'PaymentVerified' | 'Active' | 'Completed' | 'Expired' | 'Cancelled' | 'Failed';

export type CheckoutProvider = 'Razorpay' | 'Stripe';

/** Public key and server-created order for Razorpay Checkout. `amount` (minor units) is the server's plan price; it is never sent back. */
export interface RazorpayCheckout {
  keyId: string;
  orderId: string;
  amount: number;
  currency: string;
  name?: string;
  description?: string;
  prefill?: { name?: string; email?: string; contact?: string };
  notes?: Record<string, string>;
  theme?: { color?: string };
}

export interface VerifyPaymentRequest {
  razorpayPaymentId: string;
  razorpayOrderId: string;
  razorpaySignature: string;
}

export interface CheckoutHandlers {
  onPaid: (response: RazorpayPaymentResponse) => void;
  onDismiss: () => void;
  onFailed: (reason?: string) => void;
}

export interface SubscriptionSummary {
  plan: string;             // upper-case code
  status: string;
  currentPeriodEnd: string | null;
}

export interface CheckoutSession {
  sessionId: string;
  providerSessionId: string;
  checkoutUrl: string | null;
  provider?: CheckoutProvider;        // FE-BILL-002: absent is treated as 'Razorpay'
  checkout?: RazorpayCheckout | null; // FE-BILL-002: Razorpay Checkout payload
  expiresAt: string;
  status: CheckoutStatus;
  subscription: SubscriptionSummary | null;
}

export interface UsageItem {
  featureCode: string;
  limit: number | null;
  used: number;
  remaining: number | null;
  enabled: boolean;
  limitReached: boolean;
  /** BILL-XXX-FE: usage is above a (downgraded) limit. Missing = derived from used > limit for display only. */
  overLimit?: boolean;
  /**
   * FE-CRAWL-LIMIT-001: how the backend counts this entitlement. 'perWebsite' is an allowance applied to each
   * website's crawl (not a period total). Missing = older payload (see `isPerWebsiteAllowance`).
   */
  scope?: 'perWebsite' | 'monthly' | 'stock';
}

export interface UsageSnapshot {
  organizationId: string;
  items: UsageItem[];
}

/** GAP-14: one On-Page metered feature from `GET /api/v1/onpage/usage` (mirrors OnPageUsageItem.cs). */
export interface OnPageUsageItem extends UsageItem {
  /** 'month' resets at the start of each UTC month; 'stock' is a live count (e.g. active keyword mappings). */
  period: 'month' | 'stock';
  /** Next reset (ISO) for 'month' items; null for 'stock'. */
  resetsAt: string | null;
}

/** GAP-14: On-Page usage for the active organization (mirrors OnPageUsageSnapshot.cs). */
export interface OnPageUsageSnapshot {
  organizationId: string;
  items: OnPageUsageItem[];
}
