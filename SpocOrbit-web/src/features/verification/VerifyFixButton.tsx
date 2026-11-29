import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../components/Button';
import { VERIFY_COPY, rateLimited } from './copy';
import { formatCountdown, type SupportView } from './lib';

/** Live countdown to the end of a rate limit. Not a live region: it ticks every second. */
export function RateLimitCountdown({ seconds, onDone }: { seconds: number; onDone: () => void }) {
  const [left, setLeft] = useState(seconds);
  useEffect(() => { setLeft(seconds); }, [seconds]);
  useEffect(() => {
    if (left <= 0) { onDone(); return; }
    const t = setTimeout(() => setLeft((n) => n - 1), 1000);
    return () => clearTimeout(t);
  }, [left, onDone]);
  return <>{rateLimited(formatCountdown(left))}</>;
}

interface Props {
  view: SupportView;
  label: string;
  busy: boolean;
  /** Seconds left after a 429; null when not rate limited. */
  rateLimitSeconds: number | null;
  onRateLimitDone: () => void;
  onVerify: () => void;
  idPrefix: string;
}

/**
 * Blocked reasons use aria-disabled (still focusable, reason linked with aria-describedby), not `disabled`.
 * Only the in-flight request uses `disabled`, which is what stops a double click.
 */
export function VerifyFixButton({ view, label, busy, rateLimitSeconds, onRateLimitDone, onVerify, idPrefix }: Props) {
  const reasonId = `${idPrefix}-verify-reason`;

  if (view.kind === 'upgrade') {
    return (
      <div className="so-verify__button">
        <Link to="/billing" className="btn so-btn so-btn-primary" aria-describedby={reasonId}>{VERIFY_COPY.upgradeLink}</Link>
        <p id={reasonId} className="so-text-muted so-small mb-0">{VERIFY_COPY.upgrade}</p>
      </div>
    );
  }

  const blockedText = rateLimitSeconds !== null ? null : view.kind === 'blocked' ? view.text : null;
  const blocked = rateLimitSeconds !== null || view.kind === 'blocked';

  return (
    <div className="so-verify__button">
      <Button
        type="button"
        variant={blocked || label === VERIFY_COPY.button ? 'primary' : 'default'}
        aria-disabled={blocked ? 'true' : undefined}
        aria-describedby={reasonId}
        disabled={busy}
        onClick={() => { if (!blocked) onVerify(); }}
      >
        {busy ? 'Starting…' : label}
      </Button>
      <p id={reasonId} className="so-text-muted so-small mb-0">
        {rateLimitSeconds !== null
          ? <RateLimitCountdown seconds={rateLimitSeconds} onDone={onRateLimitDone} />
          : (blockedText ?? VERIFY_COPY.hint)}
      </p>
    </div>
  );
}
