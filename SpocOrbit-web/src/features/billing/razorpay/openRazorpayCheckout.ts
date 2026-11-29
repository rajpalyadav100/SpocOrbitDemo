import { loadRazorpay } from './loadRazorpay';
import type { CheckoutHandlers, CheckoutSession } from '../../../types/billing';

/** FE-BILL-002: opens Razorpay Checkout for the server-created order. The key, order id and amount all come from the API. */
export async function openRazorpayCheckout(session: CheckoutSession, handlers: CheckoutHandlers): Promise<void> {
  const c = session.checkout;
  if (!c) throw new Error('RAZORPAY_CHECKOUT_MISSING');
  await loadRazorpay();
  const Razorpay = window.Razorpay;
  if (!Razorpay) throw new Error('RAZORPAY_SCRIPT_FAILED');

  const rzp = new Razorpay({
    key: c.keyId,
    order_id: c.orderId,
    amount: c.amount,
    currency: c.currency,
    name: c.name,
    description: c.description,
    prefill: c.prefill,
    notes: c.notes,
    theme: c.theme,
    handler: handlers.onPaid,
    modal: { ondismiss: handlers.onDismiss },
  });
  rzp.on('payment.failed', (e) => handlers.onFailed(e.error?.description));
  rzp.open();
}
