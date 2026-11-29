import { useRef, useState } from 'react';
import { newIdempotencyKey } from '../../api/verificationApi';
import { STALE_SUBSCRIPTION_CODES, describeBillingError } from './billingLib';
import type { SubscriptionChangeResult } from '../../types/billing';

/**
 * BILL-XXX-FE: one subscription change (cancel or reactivate) with one idempotency key per dialog open.
 * A second click while a request is in flight is ignored; a retry after a failure reuses the key, so the server never applies it twice.
 */
export function useSubscriptionChange(
  send: (key: string) => Promise<SubscriptionChangeResult>,
  onStale: () => void,
  onDone: (result: SubscriptionChangeResult) => void,
) {
  const [key] = useState(() => newIdempotencyKey());
  const [error, setError] = useState<unknown>(null);
  const [submitting, setSubmitting] = useState(false);
  const busy = useRef(false);

  const submit = async () => {
    if (busy.current) return;
    busy.current = true;
    setSubmitting(true);
    setError(null);
    try {
      const result = await send(key);
      onDone(result);
    } catch (e) {
      setError(e);
      const code = describeBillingError(e).code;
      if (code && STALE_SUBSCRIPTION_CODES.includes(code)) onStale();
    } finally {
      busy.current = false;
      setSubmitting(false);
    }
  };

  const code = error != null ? describeBillingError(error).code : null;
  const stale = !!code && STALE_SUBSCRIPTION_CODES.includes(code);
  return { submit, submitting, error, stale, busy };
}
