import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import billingReducer from './billingSlice';
import { BillingPage } from './BillingPage';
import type { CheckoutSession, CurrentPlan, Plan } from '../../types/billing';

vi.mock('../../api/plansApi', () => ({
  listPlans: vi.fn(),
  currentPlan: vi.fn(),
  getUsage: vi.fn(),
  previewUpgrade: vi.fn(),
  createCheckoutSession: vi.fn(),
  getCheckoutSession: vi.fn(),
  verifyPayment: vi.fn(),
  previewCancellation: vi.fn(),
  cancelSubscription: vi.fn(),
  reactivateSubscription: vi.fn(),
}));
// GAP-14: On-Page usage; empty by default so existing tests keep the On-Page rows in the general list.
vi.mock('../../api/onpageUsageApi', () => ({ getOnPageUsage: vi.fn() }));
vi.mock('./razorpay/loadRazorpay', () => ({ loadRazorpay: vi.fn() }));
vi.mock('./stripeCheckout', () => ({ redirectToStripe: vi.fn() }));

import {
  cancelSubscription, createCheckoutSession, currentPlan, getCheckoutSession, getUsage, listPlans, previewCancellation, previewUpgrade,
  reactivateSubscription, verifyPayment,
} from '../../api/plansApi';
import { getOnPageUsage } from '../../api/onpageUsageApi';
import { loadRazorpay } from './razorpay/loadRazorpay';
import { redirectToStripe } from './stripeCheckout';

/** Stands in for Razorpay's checkout.js: records the options and lets a test fire the popup's events. */
class FakeRazorpay {
  static instances: FakeRazorpay[] = [];
  options: RazorpayOptions;
  onFailed: ((e: RazorpayFailureEvent) => void) | null = null;
  open = vi.fn();
  constructor(options: RazorpayOptions) {
    this.options = options;
    FakeRazorpay.instances.push(this);
  }
  on(_event: 'payment.failed', cb: (e: RazorpayFailureEvent) => void) { this.onFailed = cb; }
}

const rzSession = (sessionId = 's1'): CheckoutSession => ({
  sessionId, providerSessionId: 'order_1', checkoutUrl: null, provider: 'Razorpay',
  checkout: { keyId: 'rzp_test_1', orderId: 'order_1', amount: 4900, currency: 'USD', name: 'SpocOrbit' },
  expiresAt: '2026-11-06T00:00:00Z', status: 'Open', subscription: null,
});
const paymentResponse = { razorpay_payment_id: 'pay_1', razorpay_order_id: 'order_1', razorpay_signature: 'sig_1' };

const plan = (id: string, code: string, price: number): Plan => ({
  id, code, name: code, monthlyPrice: price, currency: 'USD', isActive: true,
  features: [{ featureCode: 'max_websites', numericLimit: price === 0 ? 1 : 25, isEnabled: true }],
});
const free = plan('1', 'Free', 0);
const pro = plan('3', 'Pro', 49);
const session = (status: CheckoutSession['status'], subscription: CheckoutSession['subscription'] = null, checkoutUrl: string | null = null): CheckoutSession => ({
  sessionId: 's1', providerSessionId: 'cs_1', checkoutUrl, expiresAt: '2026-11-06T00:00:00Z', status, subscription,
});
const asCurrent = (p: Plan): CurrentPlan => ({ organizationId: 'o1', plan: p, status: 'Active', currentPeriodEnd: null });

function renderPage(roles: string[], url = '/billing') {
  const store = configureStore({ reducer: { auth: () => ({ user: { roles } }), billing: billingReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <BillingPage />
      </MemoryRouter>
    </Provider>,
  );
}

describe('BillingPage upgrade flow', () => {
  beforeEach(() => {
    vi.mocked(listPlans).mockReset().mockResolvedValue([free, plan('2', 'Starter', 19), pro]);
    vi.mocked(currentPlan).mockReset().mockResolvedValue(asCurrent(free));
    vi.mocked(getUsage).mockReset().mockResolvedValue({ organizationId: 'o1', items: [] });
    vi.mocked(getOnPageUsage).mockReset().mockResolvedValue({ organizationId: 'o1', items: [] });
    vi.mocked(previewUpgrade).mockReset().mockResolvedValue({
      currentPlan: 'FREE', targetPlan: 'PRO', amount: 49, currency: 'USD', interval: 'Month', prorationAmount: null, requiresCheckout: true,
      changes: [{ limit: 'Websites', from: 1, to: 25 }],
    });
    vi.mocked(createCheckoutSession).mockReset();
    vi.mocked(getCheckoutSession).mockReset();
    vi.mocked(verifyPayment).mockReset().mockResolvedValue(undefined);
    vi.mocked(loadRazorpay).mockReset().mockResolvedValue(undefined);
    vi.mocked(redirectToStripe).mockReset();
    FakeRazorpay.instances = [];
    window.Razorpay = FakeRazorpay;
  });

  const openDialogAndPay = async () => {
    fireEvent.click(await screen.findByRole('button', { name: 'Upgrade to Pro, $49 per month' }));
    expect(await screen.findByRole('dialog', { name: 'Upgrade to Pro' })).toBeInTheDocument();
    expect(await screen.findByText(/Websites: 1 → 25/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Pay with Razorpay' }));
  };

  it('creates one checkout session on a double click and opens Razorpay with the API key and subscription, not Stripe', async () => {
    vi.mocked(createCheckoutSession).mockResolvedValue(rzSession());
    renderPage(['Owner']);

    fireEvent.click(await screen.findByRole('button', { name: 'Upgrade to Pro, $49 per month' }));
    await screen.findByText(/Websites: 1 → 25/);
    const pay = screen.getByRole('button', { name: 'Pay with Razorpay' });
    fireEvent.click(pay);
    fireEvent.click(pay);

    await waitFor(() => expect(FakeRazorpay.instances).toHaveLength(1));
    expect(previewUpgrade).toHaveBeenCalledWith('Pro', 'Month');
    expect(createCheckoutSession).toHaveBeenCalledTimes(1);
    expect(vi.mocked(createCheckoutSession).mock.calls[0][2]).toEqual(expect.any(String));
    expect(FakeRazorpay.instances[0].options).toMatchObject({ key: 'rzp_test_1', order_id: 'order_1', amount: 4900, currency: 'USD' });
    expect(FakeRazorpay.instances[0].open).toHaveBeenCalled();
    expect(redirectToStripe).not.toHaveBeenCalled();
  });

  it('verifies the payment, and shows the new plan only after the server says Active', async () => {
    vi.mocked(currentPlan).mockResolvedValueOnce(asCurrent(free)).mockResolvedValue(asCurrent(pro));
    vi.mocked(createCheckoutSession).mockResolvedValue(rzSession());
    let activate!: (v: CheckoutSession) => void;
    vi.mocked(getCheckoutSession).mockReturnValue(new Promise((r) => { activate = r; }));
    renderPage(['Owner']);
    await openDialogAndPay();
    await waitFor(() => expect(FakeRazorpay.instances).toHaveLength(1));

    await act(async () => FakeRazorpay.instances[0].options.handler(paymentResponse));

    expect(verifyPayment).toHaveBeenCalledWith('s1', {
      razorpayPaymentId: 'pay_1', razorpayOrderId: 'order_1', razorpaySignature: 'sig_1',
    });
    expect(await screen.findByText('Confirming your payment…')).toBeInTheDocument();
    expect(screen.getByText('Free', { selector: '.so-currentplan__name' })).toBeInTheDocument();

    await act(async () => activate({ ...rzSession(), status: 'Active', subscription: { plan: 'PRO', status: 'Active', currentPeriodEnd: null } }));

    expect(await screen.findByText("You're now on the Pro plan.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByText('Pro', { selector: '.so-currentplan__name' })).toBeInTheDocument());
  });

  it('shows the cancelled message when the popup is dismissed, and Try again reuses the session', async () => {
    vi.mocked(createCheckoutSession).mockResolvedValue(rzSession());
    renderPage(['Owner']);
    await openDialogAndPay();
    await waitFor(() => expect(FakeRazorpay.instances).toHaveLength(1));

    act(() => FakeRazorpay.instances[0].options.modal?.ondismiss?.());

    expect(await screen.findByText("Payment was cancelled. Your plan hasn't changed.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }));
    await waitFor(() => expect(FakeRazorpay.instances).toHaveLength(2));
    expect(createCheckoutSession).toHaveBeenCalledTimes(1);
  });

  it('shows the Razorpay description when the payment fails', async () => {
    vi.mocked(createCheckoutSession).mockResolvedValue(rzSession());
    renderPage(['Owner']);
    await openDialogAndPay();
    await waitFor(() => expect(FakeRazorpay.instances).toHaveLength(1));

    act(() => FakeRazorpay.instances[0].onFailed?.({ error: { description: 'Card declined' } }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Payment failed: Card declined. You can try again.');
  });

  it('shows a message when the Razorpay script cannot load', async () => {
    vi.mocked(createCheckoutSession).mockResolvedValue(rzSession());
    vi.mocked(loadRazorpay).mockRejectedValue(new Error('RAZORPAY_SCRIPT_FAILED'));
    renderPage(['Owner']);
    await openDialogAndPay();

    expect(await screen.findByRole('alert')).toHaveTextContent("Payment window couldn't open. Check your connection or ad blocker and try again.");
  });

  it('reopens Checkout with the open session when a plan change is already in progress', async () => {
    vi.mocked(createCheckoutSession).mockRejectedValue({
      response: { status: 409, data: { message: 'In progress', errors: { code: ['BILLING.CHANGE_IN_PROGRESS'], sessionId: ['s9'] } } },
    });
    vi.mocked(getCheckoutSession).mockResolvedValue(rzSession('s9'));
    renderPage(['Owner']);
    await openDialogAndPay();

    fireEvent.click(await screen.findByRole('button', { name: 'Continue payment' }));

    await waitFor(() => expect(FakeRazorpay.instances).toHaveLength(1));
    expect(getCheckoutSession).toHaveBeenCalledWith('s9');
    expect(FakeRazorpay.instances[0].options.order_id).toBe('order_1');
  });

  it('shows no Upgrade button to a non-owner, with the owner note', async () => {
    renderPage(['Member']);
    expect(await screen.findByText('Only the workspace owner can change the plan.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Upgrade to/ })).not.toBeInTheDocument();
  });

  it('shows the mapped message when checkout creation is refused', async () => {
    vi.mocked(createCheckoutSession).mockRejectedValue({
      response: { status: 403, data: { message: 'Only owners.', errors: { code: ['BILLING.OWNER_REQUIRED'], traceId: ['t-1'] } } },
    });
    renderPage(['Owner']);

    fireEvent.click(await screen.findByRole('button', { name: /^Upgrade to Pro/ }));
    fireEvent.click(await screen.findByRole('button', { name: 'Pay with Razorpay' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Only the workspace owner can change the plan.');
  });

  it('shows the generic message with a reference id for an unknown failure', async () => {
    vi.mocked(createCheckoutSession).mockRejectedValue({ response: { status: 500, data: { errors: { traceId: ['trace-123'] } } } });
    renderPage(['Owner']);

    fireEvent.click(await screen.findByRole('button', { name: /^Upgrade to Pro/ }));
    fireEvent.click(await screen.findByRole('button', { name: 'Pay with Razorpay' }));

    expect(await screen.findByText('Something went wrong. Try again.')).toBeInTheDocument();
    expect(screen.getByText('trace-123')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Copy' })).toBeInTheDocument();
  });
});

describe('BillingPage checkout return', () => {
  beforeEach(() => {
    vi.mocked(listPlans).mockReset().mockResolvedValue([free, pro]);
    vi.mocked(currentPlan).mockReset().mockResolvedValue(asCurrent(free));
    vi.mocked(getUsage).mockReset().mockResolvedValue({ organizationId: 'o1', items: [] });
    vi.mocked(getCheckoutSession).mockReset();
  });
  afterEach(() => vi.useRealTimers());

  it('does not show the new plan from the URL alone, then confirms from the server', async () => {
    vi.mocked(currentPlan).mockResolvedValueOnce(asCurrent(free)).mockResolvedValue(asCurrent(pro));
    let finish!: (v: CheckoutSession) => void;
    vi.mocked(getCheckoutSession).mockReturnValue(new Promise((r) => { finish = r; }));
    renderPage(['Owner'], '/billing?checkout=success&session=s1');

    expect(await screen.findByText('Confirming your payment…')).toBeInTheDocument();
    expect(await screen.findByText('Free', { selector: '.so-currentplan__name' })).toBeInTheDocument();

    await act(async () => finish(session('Completed', { plan: 'PRO', status: 'Active', currentPeriodEnd: null })));

    expect(await screen.findByText("You're now on the Pro plan.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByText('Pro', { selector: '.so-currentplan__name' })).toBeInTheDocument());
  });

  it('says payment is still being confirmed after 60 seconds', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    vi.mocked(getCheckoutSession).mockResolvedValue(session('Open'));
    renderPage(['Owner'], '/billing?checkout=success&session=s1');

    await act(async () => { await vi.advanceTimersByTimeAsync(62_000); });

    expect(await screen.findByText(/Payment received\. We're activating your plan/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Refresh' })).toBeInTheDocument();
  });

  it('shows the failed message when the session failed', async () => {
    vi.mocked(getCheckoutSession).mockResolvedValue(session('Failed'));
    renderPage(['Owner'], '/billing?checkout=success&session=s1');

    expect(await screen.findByText(/Payment didn't go through\. Your plan hasn't changed\./)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument();
  });

  it('shows the cancelled message without calling the session endpoint', async () => {
    renderPage(['Owner'], '/billing?checkout=cancelled');

    expect(await screen.findByText("Checkout was cancelled. Your plan hasn't changed.")).toBeInTheDocument();
    expect(getCheckoutSession).not.toHaveBeenCalled();
  });
});

// FE-UI-015: presentation structure only (values come from the mocked API, nothing is hardcoded in the page).
describe('BillingPage redesign layout', () => {
  beforeEach(() => {
    const withFeatures = (p: Plan, limit: number): Plan => ({
      ...p,
      features: [
        { featureCode: 'max_websites', numericLimit: limit, isEnabled: true },
        { featureCode: 'onpage_ai_credits', numericLimit: null, isEnabled: p.monthlyPrice > 0 },
      ],
    });
    vi.mocked(listPlans).mockReset().mockResolvedValue([withFeatures(free, 1), withFeatures(pro, 25)]);
    vi.mocked(currentPlan).mockReset().mockResolvedValue(asCurrent(free));
    vi.mocked(getUsage).mockReset().mockResolvedValue({
      organizationId: 'o1',
      items: [
        { featureCode: 'max_websites', limit: 1, used: 1, remaining: 0, enabled: true, limitReached: true },
        { featureCode: 'onpage_reports_per_month', limit: 5, used: 1, remaining: 4, enabled: true, limitReached: false },
      ],
    });
  });

  it('shows breadcrumb, current plan status, plan columns, labelled rows and usage meters', async () => {
    renderPage(['Owner']);

    expect(await screen.findByRole('navigation', { name: 'Breadcrumb' })).toBeInTheDocument();
    expect(await screen.findByText('Active')).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: /Free/ })).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: /Pro/ })).toBeInTheDocument();
    expect(screen.getByRole('rowheader', { name: 'OnPage AI credits' })).toBeInTheDocument();

    expect(await screen.findByText('Usage this period')).toBeInTheDocument();
    expect(screen.getByRole('progressbar', { name: 'Websites' })).toHaveAttribute('aria-valuenow', '100');
    expect(screen.getByRole('progressbar', { name: 'OnPage reports per month' })).toHaveAttribute('aria-valuenow', '20');
    expect(screen.getByRole('link', { name: 'upgrade to add more' })).toHaveAttribute('href', '#plans');
  });

  // FE-CRAWL-LIMIT-001 (AC6, AC7, AC9): backend values; pages per website is an allowance, apart from scans / month.
  it('shows pages per website as a plan allowance, separate from monthly scans', async () => {
    vi.mocked(getUsage).mockResolvedValue({
      organizationId: 'o1',
      items: [
        { featureCode: 'max_pages_per_website', limit: 25, used: 0, remaining: 25, enabled: true, limitReached: false },
        { featureCode: 'monthly_scans', limit: 10, used: 3, remaining: 7, enabled: true, limitReached: false, scope: 'monthly' },
      ],
    });
    renderPage(['Owner']);

    expect(await screen.findByText('Plan allowances')).toBeInTheDocument();
    expect(screen.getByText('25 pages per website')).toBeInTheDocument();
    expect(screen.queryByRole('progressbar', { name: 'Pages per website' })).not.toBeInTheDocument();
    expect(screen.getByText('Usage this period')).toBeInTheDocument();
    expect(screen.getByRole('progressbar', { name: 'Scans / month' })).toHaveAttribute('aria-valuenow', '30');
    expect(screen.getByText(/3 \/ 10/)).toBeInTheDocument();
  });

  // GAP-14: On-Page usage from /onpage/usage in its own section with the reset date, not repeated under "Usage this period".
  it('shows On-Page usage with the monthly reset date, apart from period usage', async () => {
    const resetsAt = '2026-12-01T00:00:00Z';
    vi.mocked(getUsage).mockResolvedValue({
      organizationId: 'o1',
      items: [
        { featureCode: 'monthly_scans', limit: 10, used: 3, remaining: 7, enabled: true, limitReached: false, scope: 'monthly' },
        { featureCode: 'onpage_pages_per_month', limit: 50, used: 50, remaining: 0, enabled: true, limitReached: true },
      ],
    });
    vi.mocked(getOnPageUsage).mockResolvedValue({
      organizationId: 'o1',
      items: [
        { featureCode: 'onpage_pages_per_month', limit: 50, used: 50, remaining: 0, enabled: true, limitReached: true, period: 'month', resetsAt },
        { featureCode: 'onpage_keyword_mappings', limit: 25, used: 3, remaining: 22, enabled: true, limitReached: false, period: 'stock', resetsAt: null },
      ],
    });
    renderPage(['Owner']);

    expect(await screen.findByText('On-Page usage')).toBeInTheDocument();
    expect(screen.getAllByRole('progressbar', { name: 'OnPage crawled pages per month' })).toHaveLength(1);
    expect(screen.getByRole('progressbar', { name: 'OnPage crawled pages per month' })).toHaveAttribute('aria-valuenow', '100');
    expect(screen.getByText(`Resets ${new Date(resetsAt).toLocaleDateString()}`)).toBeInTheDocument();
    expect(screen.getByRole('progressbar', { name: 'OnPage keyword mappings' })).toBeInTheDocument();
    expect(screen.getAllByText(/^Resets /)).toHaveLength(1);
    expect(screen.getByRole('progressbar', { name: 'Scans / month' })).toBeInTheDocument();
  });
});

// BILL-XXX-FE: cancellation, reactivation, fallback plan, over-limit usage and refresh failure.
describe('BillingPage subscription management', () => {
  const periodEnd = '2026-12-31T00:00:00Z';
  const day = (iso: string) => new Date(iso).toLocaleDateString();
  const paid = (extra: Partial<CurrentPlan> = {}): CurrentPlan => ({
    ...asCurrent(pro), currentPeriodEnd: periodEnd, canManageBilling: true, canCancel: true, canReactivate: false, cancelAtPeriodEnd: false, ...extra,
  });
  const scheduled = (extra: Partial<CurrentPlan> = {}) => paid({
    canCancel: false, cancelAtPeriodEnd: true, cancellationEffectiveAt: periodEnd, accessThroughAt: periodEnd, ...extra,
  });
  const confirmed = { status: 'Active', cancelAtPeriodEnd: true, effectiveAt: periodEnd, accessThroughAt: periodEnd };

  beforeEach(() => {
    vi.mocked(listPlans).mockReset().mockResolvedValue([free, pro]);
    vi.mocked(currentPlan).mockReset().mockResolvedValue(paid());
    vi.mocked(getUsage).mockReset().mockResolvedValue({ organizationId: 'o1', items: [] });
    vi.mocked(previewCancellation).mockReset().mockResolvedValue({
      planName: 'Pro', status: 'Active', timing: 'EndOfPeriod', effectiveAt: periodEnd, accessThroughAt: periodEnd, fallbackPlanName: 'Free',
    });
    vi.mocked(cancelSubscription).mockReset();
    vi.mocked(reactivateSubscription).mockReset();
  });

  it('shows Cancel plan only when the backend says the subscription can be cancelled', async () => {
    vi.mocked(currentPlan).mockResolvedValue(asCurrent(free)); // today's response (no new fields): nothing new appears
    const first = renderPage(['Owner']);
    expect(await screen.findByText('Active')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancel plan' })).not.toBeInTheDocument();
    first.unmount();

    vi.mocked(currentPlan).mockResolvedValue(paid({ canCancel: false, canManageBilling: false }));
    const second = renderPage(['Member']);
    expect(await screen.findByText('Only the workspace owner can manage this subscription.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancel plan' })).not.toBeInTheDocument();
    second.unmount();

    vi.mocked(currentPlan).mockResolvedValue(paid());
    renderPage(['Owner']);
    expect(await screen.findByRole('button', { name: 'Cancel plan' })).toBeInTheDocument();
  });

  it('shows plan, status, timing and dates in the confirmation; Keep my plan sends nothing', async () => {
    renderPage(['Owner']);
    fireEvent.click(await screen.findByRole('button', { name: 'Cancel plan' }));

    const dialog = await screen.findByRole('dialog', { name: 'Cancel Pro plan' });
    expect(await screen.findByText('At the end of the current billing period')).toBeInTheDocument();
    expect(dialog).toHaveTextContent('Current planPro');
    expect(dialog).toHaveTextContent('StatusActive');
    expect(dialog).toHaveTextContent(`Paid access through${day(periodEnd)}`);
    expect(screen.getByRole('list', { name: `Features kept until ${day(periodEnd)}` })).toHaveTextContent('Websites: 25');

    fireEvent.click(screen.getByRole('button', { name: 'Keep my plan' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(cancelSubscription).not.toHaveBeenCalled();
  });

  it('cancels once, then shows the scheduled state from the refreshed server data', async () => {
    let resolve!: (v: typeof confirmed) => void;
    vi.mocked(cancelSubscription).mockReturnValue(new Promise((r) => { resolve = r; }));
    renderPage(['Owner']);
    fireEvent.click(await screen.findByRole('button', { name: 'Cancel plan' }));
    const confirm = await screen.findByRole('button', { name: 'Confirm cancellation' });

    fireEvent.click(confirm);
    fireEvent.click(confirm);
    expect(await screen.findByRole('button', { name: 'Cancelling…' })).toBeDisabled();
    expect(cancelSubscription).toHaveBeenCalledTimes(1);
    expect(screen.queryByText('Cancellation scheduled')).not.toBeInTheDocument(); // nothing before the backend confirms

    vi.mocked(currentPlan).mockResolvedValue(scheduled());
    await act(async () => resolve(confirmed));

    expect(await screen.findByText('Cancellation scheduled')).toBeInTheDocument();
    expect(screen.getByText(`Paid access until ${day(periodEnd)} · Cancels on ${day(periodEnd)}`)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancel plan' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Resume plan' })).not.toBeInTheDocument();
    expect(screen.getByText(`Cancellation scheduled. You keep Pro until ${day(periodEnd)}.`)).toBeInTheDocument();
    expect(getUsage).toHaveBeenCalledTimes(2);
  });

  it('shows the provider error and retries with the same idempotency key', async () => {
    vi.mocked(cancelSubscription)
      .mockRejectedValueOnce({ response: { status: 502, data: { errors: { code: ['BILLING.PROVIDER_ERROR'] } } } })
      .mockResolvedValueOnce(confirmed);
    renderPage(['Owner']);
    fireEvent.click(await screen.findByRole('button', { name: 'Cancel plan' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Confirm cancellation' }));

    expect(await screen.findByText("Payments aren't available right now. Please try again later.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }));
    await waitFor(() => expect(cancelSubscription).toHaveBeenCalledTimes(2));
    const [first, second] = vi.mocked(cancelSubscription).mock.calls;
    expect(second[0]).toBe(first[0]);
  });

  it('offers Resume only when the backend allows it, and refreshes after resuming', async () => {
    vi.mocked(currentPlan).mockResolvedValue(scheduled({ canReactivate: false }));
    const first = renderPage(['Owner']);
    expect(await screen.findByText('Cancellation scheduled')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Resume plan' })).not.toBeInTheDocument();
    first.unmount();

    vi.mocked(currentPlan).mockResolvedValue(scheduled({ canReactivate: true }));
    vi.mocked(reactivateSubscription).mockResolvedValue({ status: 'Active', cancelAtPeriodEnd: false, effectiveAt: null, accessThroughAt: null });
    renderPage(['Owner']);
    fireEvent.click(await screen.findByRole('button', { name: 'Resume plan' }));
    const dialog = await screen.findByRole('dialog', { name: 'Resume Pro plan' });

    vi.mocked(currentPlan).mockResolvedValue(paid());
    fireEvent.click(within(dialog).getByRole('button', { name: 'Resume plan' }));

    expect(await screen.findByText('Your Pro plan has been resumed.')).toBeInTheDocument();
    expect(reactivateSubscription).toHaveBeenCalledTimes(1);
    expect(await screen.findByRole('button', { name: 'Cancel plan' })).toBeInTheDocument();
    expect(screen.queryByText('Cancellation scheduled')).not.toBeInTheDocument();
  });

  it('shows the fallback plan from the backend after the cancellation took effect', async () => {
    vi.mocked(currentPlan).mockResolvedValue({
      ...asCurrent(free), canCancel: false,
      lastEndedSubscription: { planName: 'Pro', endedAt: periodEnd, fallbackPlanName: 'Free' },
    });
    renderPage(['Owner']);

    expect(await screen.findByText(`Your Pro subscription ended on ${day(periodEnd)}`, { exact: false })).toHaveTextContent('now on the Free plan');
    expect(screen.queryByRole('button', { name: 'Cancel plan' })).not.toBeInTheDocument();
  });

  it('marks usage above a downgraded limit as over limit, never negative, and keeps the row', async () => {
    vi.mocked(currentPlan).mockResolvedValue(asCurrent(free));
    vi.mocked(getUsage).mockResolvedValue({
      organizationId: 'o1',
      items: [{ featureCode: 'max_websites', limit: 1, used: 3, remaining: -2, enabled: true, limitReached: true }],
    });
    renderPage(['Owner']);

    expect(await screen.findByText(/Over limit by 2/)).toBeInTheDocument();
    expect(screen.getByText('3 / 1')).toBeInTheDocument();
    expect(screen.queryByText(/-2/)).not.toBeInTheDocument();
    expect(screen.getByRole('progressbar', { name: 'Websites' })).toHaveAttribute('aria-valuenow', '100');
  });

  it('shows a retry when the subscription refresh fails', async () => {
    vi.mocked(currentPlan).mockRejectedValueOnce({ response: { status: 500, data: { message: 'Server error.' } } });
    renderPage(['Owner']);

    expect(await screen.findByText(/Couldn't refresh your subscription or usage/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(await screen.findByRole('button', { name: 'Cancel plan' })).toBeInTheDocument();
    expect(screen.queryByText(/Couldn't refresh/)).not.toBeInTheDocument();
  });
});
