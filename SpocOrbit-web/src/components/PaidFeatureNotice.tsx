import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Crown } from './icons';

interface Props {
  /** Short name of the locked capability, e.g. "AI suggestions". */
  title: string;
  /** Optional explanation; defaults to the paid-plan message. */
  children?: ReactNode;
  /** Inline variant for use inside panels, dialogs and table rows. */
  compact?: boolean;
}

/**
 * PLAN-FREE-001: shown instead of an action that needs a paid third-party service (AI, Google PageSpeed, email) when the
 * organization's plan does not include it. Past results stay visible on the page; only new usage is locked.
 */
export function PaidFeatureNotice({ title, children, compact }: Props) {
  return (
    <div className={`so-paid-notice${compact ? ' so-paid-notice--compact' : ''}`} role="note" aria-label={`${title} is available on paid plans`}>
      <span className="so-paid-notice__icon" aria-hidden="true"><Crown size={compact ? 16 : 20} /></span>
      <div className="so-paid-notice__body">
        <strong className="so-paid-notice__title">{title} is available on paid plans</strong>
        <p className="so-paid-notice__text">{children ?? 'This feature uses a paid third-party service, so it is not included in the Free plan.'}</p>
      </div>
      <Link to="/billing" className="btn so-btn so-btn-primary so-paid-notice__cta">Upgrade plan</Link>
    </div>
  );
}
