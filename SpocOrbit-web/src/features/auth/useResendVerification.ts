import { useEffect, useRef, useState } from 'react';
import { resendVerification } from '../../api/authApi';
import { showToast } from '../../components/Toast';
import { VERIFY_MESSAGES, toVerifyError, toastVariantFor } from './verificationMessages';

/** AUTH-002: cooldown used when the server sends none (Figma: 60 s). The server's rate limit stays authoritative. */
export const RESEND_COOLDOWN_SECONDS = Number(import.meta.env.VITE_RESEND_COOLDOWN_SECONDS) || 60;

/**
 * AUTH-002 (FE-06): shared resend behaviour for Check Your Email, Resend and the access-restriction dialog.
 * One request at a time, a countdown after each accepted or rate-limited request, and toast feedback.
 * `generic` uses wording that does not reveal whether the account exists (anonymous resend).
 */
export function useResendVerification() {
  const [sending, setSending] = useState(false);
  const [cooldown, setCooldown] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [sent, setSent] = useState(false);
  const inFlight = useRef(false);

  useEffect(() => {
    if (cooldown <= 0) return;
    const id = window.setTimeout(() => setCooldown((s) => s - 1), 1000);
    return () => window.clearTimeout(id);
  }, [cooldown]);

  const send = async (email: string, { generic = false } = {}): Promise<boolean> => {
    if (inFlight.current || cooldown > 0) return false;
    inFlight.current = true;
    setSending(true);
    setError(null);
    try {
      const result = await resendVerification(email);
      setSent(true);
      setCooldown(result.cooldownSeconds && result.cooldownSeconds > 0 ? result.cooldownSeconds : RESEND_COOLDOWN_SECONDS);
      showToast(generic ? VERIFY_MESSAGES.acceptedGeneric : VERIFY_MESSAGES.sent, 6000, 'success');
      showToast(VERIFY_MESSAGES.checkInbox, 8000, 'info');
      return true;
    } catch (err) {
      const failure = toVerifyError(err);
      if (failure.kind === 'rateLimited') setCooldown(failure.retryAfterSeconds ?? RESEND_COOLDOWN_SECONDS);
      const message =
        failure.kind === 'rateLimited' || failure.kind === 'network' ? failure.message : VERIFY_MESSAGES.sendFailed;
      setError(message);
      showToast(message, 6000, toastVariantFor(failure));
      return false;
    } finally {
      inFlight.current = false;
      setSending(false);
    }
  };

  return { send, sending, cooldown, error, sent };
}
