import { openRazorpayCheckout } from './razorpay/openRazorpayCheckout';
import { redirectToStripe } from './stripeCheckout';
import type { CheckoutHandlers, CheckoutProvider, CheckoutSession } from '../../types/billing';

/** FE-BILL-002: for now every payment, in any currency, goes through Razorpay. Switch this value to re-enable Stripe. */
export const ACTIVE_CHECKOUT_PROVIDER: CheckoutProvider = 'Razorpay';

/** Both checkouts stay wired; only `ACTIVE_CHECKOUT_PROVIDER` is used. */
export const checkoutProviders: Record<CheckoutProvider, (session: CheckoutSession, handlers: CheckoutHandlers) => Promise<void>> = {
  Razorpay: openRazorpayCheckout,
  Stripe: redirectToStripe,
};
