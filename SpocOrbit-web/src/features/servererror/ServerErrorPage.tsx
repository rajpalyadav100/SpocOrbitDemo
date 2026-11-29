import { useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { CloudCheck } from '../../components/icons';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { ServerErrorHero } from './ServerErrorHero';
import { ServerErrorCards } from './ServerErrorCards';
import { SERVER_ERROR_CTA, safeReturnPath } from './serverErrorContent';

/**
 * FE-500-001: branded 500 page. Rendered by the route error boundaries in PublicLayout (`public`: with the final CTA;
 * header and footer come from the layout) and AppShell (`app`: content only), and at SERVER_ERROR_PATH.
 *
 * Retry never repeats a request itself: `onRetry` (from the boundary) re-renders the failed route. Without one
 * (the /server-error route) it returns to a safe `?from=` path, or reloads. Nothing technical is ever shown.
 */
export function ServerErrorPage({ variant = 'public', onRetry, failedRetries = 0 }: {
  variant?: 'public' | 'app';
  onRetry?: () => void | Promise<void>;
  /** How many retries have already failed; > 0 shows the generic "still having trouble" message. */
  failedRetries?: number;
}) {
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [retrying, setRetrying] = useState(false);
  const busy = useRef(false);

  const handleRetry = async () => {
    if (busy.current) return;
    busy.current = true;
    setRetrying(true);
    if (!onRetry) {
      // Leaving the page: stay busy until it unloads/unmounts so a second click can't fire.
      const to = safeReturnPath(params.get('from'));
      if (to) navigate(to, { replace: true });
      else window.location.reload();
      return;
    }
    try {
      await onRetry();
    } finally {
      busy.current = false;
      setRetrying(false);
    }
  };

  return (
    <div className={`so-500 so-500--${variant}`}>
      <ServerErrorHero />
      <ServerErrorCards retrying={retrying} failed={failedRetries > 0} onRetry={() => void handleRetry()} />
      {variant === 'public' && (
        <FeatureFinalCta
          content={SERVER_ERROR_CTA}
          icon={
            <>
              <CloudCheck size={60} strokeWidth={1.6} />
              <span className="so-500-cta__divider" />
            </>
          }
          art={<CtaGrowthArt />}
        />
      )}
    </div>
  );
}
