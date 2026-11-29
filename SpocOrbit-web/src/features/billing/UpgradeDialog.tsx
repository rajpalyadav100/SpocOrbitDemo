import { useEffect, useRef, useState } from 'react';
import { Dialog } from '../../components/Dialog';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { cancelCheckoutSession, createCheckoutSession, previewUpgrade, verifyPayment } from '../../api/plansApi';
import { newIdempotencyKey } from '../../api/verificationApi';
import { BillingErrorMessage } from './BillingErrorMessage';
import { ACTIVE_CHECKOUT_PROVIDER, checkoutProviders } from './checkoutProviders';
import { describeBillingError, formatMoney, limitText } from './billingLib';
import type { CheckoutSession, Plan, UpgradePreview } from '../../types/billing';

const INTERVAL = 'Month';

type Phase = 'idle' | 'preparing' | 'confirming' | 'blocked';
type Outcome = { kind: 'cancelled' } | { kind: 'failed'; reason?: string };

interface Props {
  plan: Plan;
  onClose: () => void;
  onStale: () => void;
  /** Payment was sent to the server; the page now waits for the server to confirm activation. */
  onVerified: (sessionId: string) => void;
}

/**
 * FE-BILL-002: confirm step. Shows the server's price and limit changes, then opens the provider's checkout (Razorpay).
 * The plan is never shown as changed here; after verify, the page polls the session (CheckoutReturnBanner).
 */
export function UpgradeDialog({ plan, onClose, onStale, onVerified }: Props) {
  // One key per dialog open: a retry after an unknown outcome returns the same session.
  const [idempotencyKey] = useState(() => newIdempotencyKey());
  const [preview, setPreview] = useState<UpgradePreview | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [outcome, setOutcome] = useState<Outcome | null>(null);
  const [phase, setPhase] = useState<Phase>('idle');
  const busy = useRef(false);
  const paid = useRef(false);
  const sessionRef = useRef<CheckoutSession | null>(null);
  const staleRef = useRef(onStale);
  staleRef.current = onStale;
  const verifiedRef = useRef(onVerified);
  verifiedRef.current = onVerified;

  const fail = (e: unknown) => {
    setError(e);
    if (describeBillingError(e).code === 'BILLING.ALREADY_ON_PLAN') staleRef.current();
  };

  const release = () => {
    busy.current = false;
    setPhase('idle');
  };

  useEffect(() => {
    let live = true;
    previewUpgrade(plan.code, INTERVAL)
      .then((p) => { if (live) setPreview(p); })
      .catch((e) => { if (live) fail(e); });
    return () => { live = false; };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `fail` only uses setState and a ref
  }, [plan.code]);

  const confirm = async (sessionId: string, r: RazorpayPaymentResponse) => {
    paid.current = true;
    setPhase('confirming');
    try {
      await verifyPayment(sessionId, {
        razorpayPaymentId: r.razorpay_payment_id,
        razorpayOrderId: r.razorpay_order_id,
        razorpaySignature: r.razorpay_signature,
      });
      verifiedRef.current(sessionId);
    } catch (e) {
      // Money may have moved: show the error and keep the pay button locked (busy stays true) so nobody pays twice.
      fail(e);
      setPhase('blocked');
    }
  };

  const run = async (getSession: () => Promise<CheckoutSession>) => {
    if (busy.current || !preview) return;
    busy.current = true;
    setPhase('preparing');
    setError(null);
    setOutcome(null);
    try {
      const session = await getSession();
      sessionRef.current = session;
      await checkoutProviders[ACTIVE_CHECKOUT_PROVIDER](session, {
        onPaid: (r) => { void confirm(session.sessionId, r); },
        onDismiss: () => {
          if (paid.current) return;
          setOutcome({ kind: 'cancelled' });
          release();
        },
        onFailed: (reason) => {
          setOutcome({ kind: 'failed', reason });
          release();
        },
      });
    } catch (e) {
      fail(e);
      release();
    }
  };

  // Try again after a dismissed or failed payment reuses the open session instead of creating another.
  const go = () => run(() => (sessionRef.current
    ? Promise.resolve(sessionRef.current)
    : createCheckoutSession(plan.code, INTERVAL, idempotencyKey)));

  // DG-FIX-BILL-003: leaving without paying closes the open session, otherwise choosing another plan returns 409 until it expires.
  const close = () => {
    const s = sessionRef.current;
    if (s && !paid.current) void cancelCheckoutSession(s.sessionId).catch(() => undefined);
    onClose();
  };

  const label = phase === 'preparing' ? 'Preparing payment…'
    : phase === 'confirming' ? 'Confirming payment…'
    : outcome ? 'Try again'
    : 'Pay with Razorpay';

  return (
    <Dialog title={`Upgrade to ${plan.name}`} onClose={close}>
      {!preview && !error && <div className="so-skeleton" role="status" aria-label="Loading upgrade details" />}
      {preview && (
        <>
          <p className="so-dialog__price">{formatMoney(preview.amount, preview.currency)}/month</p>
          <ul className="so-dialog__changes" aria-label="What changes">
            {preview.changes.map((c) => (
              <li key={c.limit}>{c.limit}: {limitText({ numericLimit: c.from, isEnabled: c.from != null })} → {limitText({ numericLimit: c.to, isEnabled: c.to != null })}</li>
            ))}
          </ul>
          <p className="so-text-muted so-small">Payment is handled securely by Razorpay. Your plan changes once payment is confirmed.</p>
        </>
      )}
      {outcome?.kind === 'cancelled' && <Alert variant="info">Payment was cancelled. Your plan hasn't changed.</Alert>}
      {outcome?.kind === 'failed' && (
        <Alert variant="error">Payment failed{outcome.reason ? `: ${outcome.reason}` : ''}. You can try again.</Alert>
      )}
      {error != null && <BillingErrorMessage error={error} onContinue={(s) => { void run(() => Promise.resolve(s)); }} />}
      <div className="so-dialog__foot">
        <Button type="button" variant="primary" onClick={go} disabled={phase !== 'idle' || !preview}>
          {label}
        </Button>
        <Button type="button" onClick={close}>Cancel</Button>
      </div>
    </Dialog>
  );
}
