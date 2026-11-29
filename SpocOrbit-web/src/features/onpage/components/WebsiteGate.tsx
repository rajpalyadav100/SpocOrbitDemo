import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Card } from '../../../components/Card';
import { Button } from '../../../components/Button';

interface Props {
  status: 'idle' | 'loading' | 'ready' | 'error';
  error: string | null;
  websiteCount: number;
  onRetry: () => void;
  /** DG-ON-003: heading of the "no website" state. Defaults to "No website added". */
  emptyTitle?: string;
  children: ReactNode;
}

/** Shared website-list states for both views: loading, error with retry, and "no website added". */
export function WebsiteGate({ status, error, websiteCount, onRetry, emptyTitle = 'No website added', children }: Props) {
  if (websiteCount > 0) return <>{children}</>;
  if (status === 'idle' || status === 'loading') return <div className="so-skeleton" role="status" aria-label="Loading websites" />;
  if (status === 'error') {
    return (
      <Card>
        <Alert variant="error">{error ?? 'Could not load your websites.'}</Alert>
        <Button onClick={onRetry}>Try again</Button>
      </Card>
    );
  }
  return (
    <Card>
      <div className="so-empty">
        <div className="so-empty__title">{emptyTitle}</div>
        <div className="so-text-muted mb-2">Add and verify a website to start monitoring its on-page SEO.</div>
        <Link to="/websites" className="btn so-btn so-btn-primary">Go to Websites</Link>
      </div>
    </Card>
  );
}
