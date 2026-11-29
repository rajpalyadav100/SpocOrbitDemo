import { hasErrorCode, traceIdOf } from '../fixes/hooks';
import type { LimitValue, Plan, UsageItem } from '../../types/billing';

// Friendly labels for known feature codes; unknown codes fall back to a humanised form.
export const FEATURE_LABELS: Record<string, string> = {
  max_websites: 'Websites',
  max_pages_per_website: 'Pages per website',
  max_team_members: 'Team members',
  monthly_scans: 'Scans / month',
  api_access: 'API access',
  // FE-UI-015: display labels for the remaining catalogue codes (FeatureCodes.cs); values still come from the API.
  accessibility_scan: 'Accessibility scan',
  audit_retention_days: 'Audit retention days',
  crawl_frequency_daily: 'Crawl frequency daily',
  onpage_ai_credits: 'OnPage AI credits',
  onpage_cms_changes_per_month: 'OnPage CMS changes per month',
  onpage_cms_integration: 'OnPage CMS integration',
  onpage_performance_pages: 'OnPage performance pages',
  onpage_report_exports_per_month: 'OnPage report exports per month',
  onpage_reports_per_month: 'OnPage reports per month',
  onpage_pages_per_month: 'OnPage crawled pages per month', // GAP-14
  onpage_keyword_mappings: 'OnPage keyword mappings', // GAP-14
  email_notifications: 'Email notifications & reports', // PLAN-FREE-001
};

export const FEATURE_ORDER = [
  'max_websites', 'max_pages_per_website', 'max_team_members', 'monthly_scans', 'api_access',
  'accessibility_scan', 'audit_retention_days', 'crawl_frequency_daily', 'onpage_ai_credits',
  'onpage_cms_changes_per_month', 'onpage_cms_integration', 'onpage_performance_pages',
  'onpage_report_exports_per_month', 'onpage_reports_per_month', 'onpage_pages_per_month', 'onpage_keyword_mappings',
  'email_notifications',
];

export function labelFor(code: string): string {
  return FEATURE_LABELS[code] ?? code.replace(/_/g, ' ');
}

export function limitText(f: LimitValue | undefined): string {
  if (!f || !f.isEnabled) return '—';
  return f.numericLimit == null ? 'Included' : f.numericLimit.toLocaleString();
}

/** FE-BILL-002: formats an amount in the currency the API returned (no currency is assumed). */
export function formatMoney(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat(undefined, {
      style: 'currency',
      currency,
      maximumFractionDigits: Number.isInteger(amount) ? 0 : 2,
    }).format(amount);
  } catch {
    return `${currency} ${amount}`;
  }
}

export function priceText(plan: Plan): string {
  if (plan.monthlyPrice === 0) return 'Free';
  return formatMoney(Math.round(plan.monthlyPrice), plan.currency);
}

/** `Plan` has no tier field, so "higher" means a higher monthly price than the current plan. */
export function isHigherPlan(plan: Plan, current: Plan): boolean {
  return plan.monthlyPrice > current.monthlyPrice;
}

const UNAVAILABLE = "Payments aren't available right now. Please try again later.";
const SCRIPT_FAILED = "Payment window couldn't open. Check your connection or ad blocker and try again.";

const CODE_MESSAGES: Array<[string, string]> = [
  ['BILLING.OWNER_REQUIRED', 'Only the workspace owner can change the plan.'],
  ['BILLING.ALREADY_ON_PLAN', "You're already on this plan."],
  ['BILLING.CHANGE_IN_PROGRESS', 'A plan change is already in progress.'],
  ['BILLING.PLAN_NOT_PURCHASABLE', "This plan can't be bought online yet. Contact support."],
  ['BILLING.PAYMENT_SIGNATURE_INVALID', "We couldn't confirm this payment. If money was deducted, it will be refunded or your plan will update shortly. Contact support with the reference ID below."],
  ['BILLING.PROVIDER_ERROR', UNAVAILABLE],
  ['BILLING.PROVIDER_NOT_CONFIGURED', UNAVAILABLE],
  ['BILLING.PROVIDER_UNAVAILABLE', UNAVAILABLE],
  // BILL-XXX: cancellation / resume codes (BillingErrorCodes in BILL-XXX-BE).
  ['BILLING.NOT_CANCELLABLE', "This subscription can't be cancelled right now. The page has been refreshed."],
  ['BILLING.CANCEL_ALREADY_SCHEDULED', 'Cancellation is already scheduled for this subscription.'],
  ['BILLING.SUBSCRIPTION_ENDED', 'This subscription has already ended. Choose a plan to subscribe again.'],
  ['BILLING.CANCEL_NOT_SCHEDULED', "There's no scheduled cancellation to undo. The page has been refreshed."],
];

/** BILL-XXX-FE: codes meaning the page shows an out-of-date subscription; the caller refreshes it. */
export const STALE_SUBSCRIPTION_CODES = [
  'BILLING.NOT_CANCELLABLE', 'BILLING.CANCEL_ALREADY_SCHEDULED', 'BILLING.SUBSCRIPTION_ENDED', 'BILLING.CANCEL_NOT_SCHEDULED',
];

// Codes whose message tells the user to quote a reference id.
const WITH_REFERENCE = ['BILLING.PAYMENT_SIGNATURE_INVALID'];

export interface BillingErrorInfo {
  code: string | null;
  message: string;
  /** Only set for errors that have no specific message, so support can look the request up. */
  traceId: string | null;
  /** Set for CHANGE_IN_PROGRESS: the open session, whose checkout URL can be fetched to resume. */
  continueSessionId: string | null;
}

/** The API puts `code`, `traceId` (and extras such as `sessionId`) in the response's `errors` map. */
function errorExtra(error: unknown, key: string): string | null {
  const errors = (error as { response?: { data?: { errors?: Record<string, string[]> } } })?.response?.data?.errors;
  return errors?.[key]?.[0] ?? null;
}

export function describeBillingError(error: unknown): BillingErrorInfo {
  if (error instanceof Error && error.message === 'RAZORPAY_SCRIPT_FAILED') {
    return { code: 'RAZORPAY_SCRIPT_FAILED', message: SCRIPT_FAILED, traceId: null, continueSessionId: null };
  }
  const known = CODE_MESSAGES.find(([code]) => hasErrorCode(error, code));
  if (known) {
    const continueSessionId = known[0] === 'BILLING.CHANGE_IN_PROGRESS' ? errorExtra(error, 'sessionId') : null;
    const traceId = WITH_REFERENCE.includes(known[0]) ? errorExtra(error, 'traceId') ?? traceIdOf(error) : null;
    return { code: known[0], message: known[1], traceId, continueSessionId };
  }
  // Unknown failure: a fixed, friendly message (the raw server text can be technical).
  return { code: null, message: 'Something went wrong. Try again.', traceId: errorExtra(error, 'traceId') ?? traceIdOf(error), continueSessionId: null };
}

/** BILL-XXX-FE: a backend date for display, in the same format the page already uses. */
export function dateText(iso: string | null | undefined): string | null {
  return iso ? new Date(iso).toLocaleDateString() : null;
}

export interface UsageView {
  pct: number;
  /** Never negative; null when unlimited. */
  remaining: number | null;
  overLimit: boolean;
  overBy: number;
  /** Not enabled and no limit: shown as "Not included" instead of ∞. */
  notIncluded: boolean;
}

/**
 * BILL-XXX-FE: display maths for one usage row. Values come from the backend; nothing here authorises anything.
 * Over-limit (usage above a downgraded limit) uses the backend flag, else `used > limit`.
 */
export function usageView(it: UsageItem): UsageView {
  const overLimit = it.overLimit ?? (it.limit !== null && it.used > it.limit);
  const pct = it.limit !== null && it.limit > 0
    ? Math.min(100, Math.round((it.used / it.limit) * 100))
    : overLimit ? 100 : 0;
  return {
    pct,
    remaining: it.limit === null ? null : Math.max(0, it.remaining ?? 0),
    overLimit,
    overBy: overLimit && it.limit !== null ? it.used - it.limit : 0,
    notIncluded: !it.enabled && it.limit === null,
  };
}

/**
 * FE-CRAWL-LIMIT-001: an entitlement applied to each website's crawl (not a total for the billing period).
 * Uses the backend `scope`; older payloads without it fall back to the pages-per-website feature code.
 */
export function isPerWebsiteAllowance(it: UsageItem): boolean {
  return it.scope ? it.scope === 'perWebsite' : it.featureCode === 'max_pages_per_website';
}

/** FE-CRAWL-LIMIT-001: "25 pages per website" from the backend limit; nothing is hard-coded. */
export function allowanceText(it: UsageItem): string {
  if (!it.enabled && it.limit === null) return 'Not included';
  if (it.limit === null) return 'Unlimited pages per website';
  return `${it.limit.toLocaleString()} page${it.limit === 1 ? '' : 's'} per website`;
}

/** 'PRO' → 'Pro' (the API sends plan codes upper-case). */
export function planLabel(code: string): string {
  return code.charAt(0).toUpperCase() + code.slice(1).toLowerCase();
}
