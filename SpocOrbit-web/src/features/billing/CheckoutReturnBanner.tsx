import { useEffect, useRef, useState } from 'react';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { getCheckoutSession } from '../../api/plansApi';
import { BillingErrorMessage } from './BillingErrorMessage';
import { planLabel } from './billingLib';

const POLL_MS = 2000;
const MAX_WAIT_MS = 60_000;
const BACKGROUND_MS = 10_000;

type Phase =
  | { kind: 'confirming' }
  | { kind: 'completed'; planName?: string }
  | { kind: 'pending' }
  | { kind: 'failed' }
  | { kind: 'cancelled' }
  | { kind: 'error'; error: unknown };

interface Props {
  checkout: 'success' | 'cancelled';
  sessionId: string | null;
  onCompleted: () => void;
  onRefresh: () => void;
  onTryAgain: () => void;
}

/**
 * FE-FIX-BILL-001: what the return URL means. The URL only says where the user came from; "completed" is shown solely when
 * the session endpoint says so. Polls every 2 s for up to 60 s.
 */
export function CheckoutReturnBanner({ checkout, sessionId, onCompleted, onRefresh, onTryAgain }: Props) {
  const [phase, setPhase] = useState<Phase>(
    checkout === 'cancelled' ? { kind: 'cancelled' } : sessionId ? { kind: 'confirming' } : { kind: 'pending' },
  );
  const completedRef = useRef(onCompleted);
  completedRef.current = onCompleted;

  useEffect(() => {
    if (checkout !== 'success' || !sessionId) return;
    let live = true;
    let timer: ReturnType<typeof setTimeout> | undefined;
    const startedAt = Date.now();

    const tick = async () => {
      try {
        const s = await getCheckoutSession(sessionId);
        if (!live) return;
        if (s.status === 'Completed' || s.status === 'Active') {
          setPhase({ kind: 'completed', planName: s.subscription ? planLabel(s.subscription.plan) : undefined });
          completedRef.current();
          return;
        }
        if (s.status === 'Failed' || s.status === 'Cancelled' || s.status === 'Expired') {
          setPhase({ kind: 'failed' });
          return;
        }
        // FE-BILL-002: after 60 s show "pending" but keep polling every 10 s while the page is open.
        const waited = Date.now() - startedAt >= MAX_WAIT_MS;
        if (waited) setPhase((p) => (p.kind === 'pending' ? p : { kind: 'pending' }));
        timer = setTimeout(tick, waited ? BACKGROUND_MS : POLL_MS);
      } catch (e) {
        if (live) setPhase({ kind: 'error', error: e });
      }
    };
    void tick();

    return () => {
      live = false;
      if (timer) clearTimeout(timer);
    };
  }, [checkout, sessionId]);

  switch (phase.kind) {
    case 'confirming':
      return <Alert variant="info">Confirming your payment…</Alert>;
    case 'completed':
      return <Alert variant="success">You're now on the {phase.planName ?? 'new'} plan.</Alert>;
    case 'pending':
      return (
        <Alert variant="info">
          Payment received. We're activating your plan; this can take a few minutes.{' '}
          <Button type="button" className="so-btn--sm" onClick={onRefresh}>Refresh</Button>
        </Alert>
      );
    case 'failed':
      return (
        <Alert variant="error">
          Payment didn't go through. Your plan hasn't changed.{' '}
          <Button type="button" className="so-btn--sm" onClick={onTryAgain}>Try again</Button>
        </Alert>
      );
    case 'cancelled':
      return <Alert variant="info">Checkout was cancelled. Your plan hasn't changed.</Alert>;
    case 'error':
      return <BillingErrorMessage error={phase.error} />;
  }
}
