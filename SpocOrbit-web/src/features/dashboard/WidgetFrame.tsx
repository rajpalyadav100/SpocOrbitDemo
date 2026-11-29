import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import type { IconComponent } from '../../components/icons';
import type { WidgetStatus } from '../../types/dashboard';

interface WidgetFrameProps {
  id: string;
  title: string;
  icon: IconComponent;
  status: WidgetStatus;
  error?: string | null;
  onRetry?: () => void;
  /** Right-aligned header content (a link or a count). */
  action?: ReactNode;
  className?: string;
  children: ReactNode;
}

/** FE-DASH-001: one dashboard section with its heading and the shared loading / error / forbidden / upgrade states. */
export function WidgetFrame({ id, title, icon: Icon, status, error, onRetry, action, className = '', children }: WidgetFrameProps) {
  const headingId = `dash-${id}-title`;
  let body: ReactNode;
  if (status === 'loading') {
    body = <div className="so-skeleton so-dash__skeleton" role="status" aria-label={`Loading ${title}`} />;
  } else if (status === 'forbidden') {
    body = <div className="so-empty"><div className="so-empty__title">No access</div><p className="so-text-muted mb-0">You don't have permission to view this section.</p></div>;
  } else if (status === 'upgrade') {
    body = (
      <div className="so-empty">
        <div className="so-empty__title">Not included in your plan</div>
        <p className="so-text-muted">Upgrade to unlock this section.</p>
        <Link to="/billing" className="btn so-btn so-btn-primary">View plans</Link>
      </div>
    );
  } else if (status === 'error') {
    body = (
      <div>
        <Alert variant="error">{error || `${title} could not be loaded.`}</Alert>
        {onRetry ? <Button onClick={onRetry}>Retry</Button> : null}
      </div>
    );
  } else {
    body = children;
  }
  return (
    <Card className={`so-dash__widget ${className}`.trim()}>
      <section aria-labelledby={headingId}>
        <div className="so-dash__widget-head">
          <h3 id={headingId} className="so-dash__widget-title">
            <span className="so-dash__widget-icon" aria-hidden="true"><Icon /></span>
            {title}
          </h3>
          {action}
        </div>
        {body}
      </section>
    </Card>
  );
}
