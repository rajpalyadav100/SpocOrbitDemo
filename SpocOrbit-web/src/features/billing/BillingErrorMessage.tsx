import { useState } from 'react';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { getCheckoutSession } from '../../api/plansApi';
import { describeBillingError } from './billingLib';
import type { CheckoutSession } from '../../types/billing';

/** FE-FIX-BILL-001: maps a failed billing call to its message; unknown failures show a reference id with Copy. */
export function BillingErrorMessage({ error, onContinue }: { error: unknown; onContinue?: (session: CheckoutSession) => void }) {
  const info = describeBillingError(error);
  const [copied, setCopied] = useState(false);
  const [resumeError, setResumeError] = useState<unknown>(null);

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(info.traceId ?? '');
      setCopied(true);
    } catch {
      // Clipboard blocked: the reference id stays visible so it can be copied by hand.
    }
  };

  // FE-BILL-002: CHANGE_IN_PROGRESS names the open session; its checkout payload comes from the session endpoint and Checkout reopens with it.
  const resume = async () => {
    try {
      setResumeError(null);
      onContinue!(await getCheckoutSession(info.continueSessionId!));
    } catch (e) {
      setResumeError(e);
    }
  };

  return (
    <Alert variant="error">
      <div>{info.message}</div>
      {info.traceId && (
        <div className="so-small">
          Reference ID: <code>{info.traceId}</code>{' '}
          <Button type="button" className="so-btn--sm" onClick={copy}>{copied ? 'Copied' : 'Copy'}</Button>
        </div>
      )}
      {info.continueSessionId && onContinue && (
        <Button type="button" className="so-btn--sm" onClick={resume}>Continue payment</Button>
      )}
      {resumeError != null && <div className="so-small">{describeBillingError(resumeError).message}</div>}
    </Alert>
  );
}
