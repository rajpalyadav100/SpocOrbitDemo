import type { CheckoutSession } from '../../types/billing';

/** FE-BILL-002: kept for `provider === 'Stripe'` (not used now). The only way the app leaves for a hosted checkout: an https URL from the API. */
export function goToCheckout(url: string | null | undefined): void {
  if (!url || !/^https:\/\//i.test(url)) throw new Error('Invalid checkout URL');
  window.location.assign(url);
}

export async function redirectToStripe(session: CheckoutSession): Promise<void> {
  goToCheckout(session.checkoutUrl);
}
