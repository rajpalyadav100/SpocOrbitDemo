import type { Plan } from '../../types/billing';
import { TRIAL_PATH } from '../../components/publicNav';

/**
 * FE-PRICE-001: plan catalog helpers shared by the /pricing page and the homepage pricing section (FE-HOME-001).
 * Prices, limits and switches always come from GET /v1/plans; display copy is only a fallback.
 */

export type BillingInterval = 'month' | 'year';

/** Signed-in plan selection goes to the existing Plans & billing page (upgrade / checkout flow). */
export const BILLING_PATH = '/settings/billing';

export function formatPrice(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: currency || 'USD', maximumFractionDigits: 0, minimumFractionDigits: 0 }).format(amount);
  } catch {
    return `$${amount}`;
  }
}

/** The active API plan for a display code, matched case-insensitively. */
export function findPlan(plans: Plan[], code: string): Plan | undefined {
  const c = code.toLowerCase();
  return plans.find((p) => p.isActive && p.code.toLowerCase() === c);
}

/** `?interval=` from the URL; anything unknown is monthly (the default). */
export function parseInterval(value: string | null): BillingInterval {
  return value === 'year' ? 'year' : 'month';
}

/**
 * A plan's entitlement for one feature code:
 * `undefined` = not in the catalog (show the approved copy), `false` = not included, `null` = unlimited, number = the limit.
 */
export type LimitValue = number | null | false | undefined;

export function planLimit(plan: Plan | undefined, featureCode: string): LimitValue {
  const feature = plan?.features.find((f) => f.featureCode === featureCode);
  if (!feature) return undefined;
  if (!feature.isEnabled) return false;
  return feature.numericLimit ?? null;
}

export function formatCount(n: number): string {
  return n.toLocaleString('en-US');
}

/**
 * Where a plan button goes, keeping the chosen plan and interval in the URL:
 * signed in → Plans & billing; signed out → registration (Free needs no plan parameter).
 */
export function planCtaTarget(code: string, interval: BillingInterval, signedIn: boolean): string {
  const query = `plan=${encodeURIComponent(code)}&interval=${interval}`;
  if (signedIn) return `${BILLING_PATH}?${query}`;
  if (code.toLowerCase() === 'free') return TRIAL_PATH;
  return `${TRIAL_PATH}?${query}`;
}
