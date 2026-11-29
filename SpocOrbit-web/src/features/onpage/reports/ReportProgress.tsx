import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { ProgressBar } from '../../../components/ProgressBar';
import type { OprReport, OprStatusInfo } from '../../../types/onPageReport';
import { formatDateTime } from '../lib';
import { Kpi } from '../auditMonitoring/Bits';
import { ReportStatusBadge } from './Bits';
import { FORMAT_LABEL, STEPS, reportsPath, stepIndex } from './lib';

interface Props {
  detail: OprReport;
  info: OprStatusInfo;
  typeLabel: string;
  /** Failed reports offer a new request with the same configuration. */
  onRetry: () => void;
  retrying: boolean;
  retryError: string | null;
  /** Queued or running reports can be cancelled (the plan usage is given back). */
  onCancel?: () => void;
  cancelling?: boolean;
}

/** FE-ON-014-F1.7: Queued / Processing / Finalizing view (and the Failed / Cancelled end states). Progress is the server's percentage. */
export function ReportProgress({ detail, info, typeLabel, onRetry, retrying, retryError, onCancel, cancelling }: Props) {
  const current = stepIndex(info.status);
  const ended = info.status === 'Failed' || info.status === 'Cancelled';
  const percent = info.progressPercent;
  return (
    <Card>
      <div className="so-am__head">
        <h3 className="so-card__title">{detail.name}</h3>
        <ReportStatusBadge status={info.status} />
      </div>

      <ol className="so-rp__steps" aria-label="Report generation progress">
        {STEPS.map((s, i) => (
          <li key={s.status} className={`so-rp__step${i < current || (i === current && info.status === 'Completed') ? ' so-rp__step--done' : ''}${i === current && !ended ? ' so-rp__step--current' : ''}`}
            aria-current={i === current && !ended ? 'step' : undefined}>
            <span className="so-rp__step-dot" aria-hidden="true">{i < current ? '✓' : i + 1}</span>
            <span>{s.label}</span>
          </li>
        ))}
      </ol>

      {/* One live region announces status changes. */}
      <p role="status" aria-live="polite" className="so-text-muted">
        {info.status === 'Queued' && 'Your report is queued for generation.'}
        {(info.status === 'Processing' || info.status === 'Finalizing') && `${info.status === 'Processing' ? 'Generating report' : 'Finalizing report'}. Large reports may take a few minutes.`}
        {info.status === 'Cancelled' && 'This report was cancelled.'}
      </p>

      {!ended && <ProgressBar label="Report generation" percent={percent} valueText={`${Math.round(percent)} percent`} />}

      {info.status === 'Failed' && (
        <Alert variant="error">
          Report generation failed. {info.error ?? detail.error ?? 'Please try again or contact support.'}
        </Alert>
      )}
      {retryError && <Alert variant="error">{retryError}</Alert>}

      <div className="so-am__metrics so-am__metrics--4">
        <Kpi label="Report type" value={typeLabel} />
        <Kpi label="Format" value={FORMAT_LABEL[detail.format] ?? detail.format} />
        <Kpi label="Requested" value={formatDateTime(detail.requestedAt)} />
        <Kpi label="Progress" value={`${Math.round(percent)}%`} />
        {isActiveHint(info.status) && info.estimatedSeconds != null && <Kpi label="Estimated time" value={`~${Math.max(1, Math.round(info.estimatedSeconds / 60))} min`} />}
      </div>

      <div className="so-am__links mt-3">
        {info.status === 'Failed' && <Button variant="primary" onClick={onRetry} disabled={retrying}>{retrying ? 'Retrying…' : 'Retry'}</Button>}
        {isActiveHint(info.status) && onCancel && <Button type="button" onClick={onCancel} disabled={cancelling}>{cancelling ? 'Cancelling…' : 'Cancel report'}</Button>}
        <Link to={reportsPath(detail.websiteId)} className="btn so-btn">Back to Reports</Link>
      </div>
      {isActiveHint(info.status) && <p className="so-text-muted so-small mt-2 mb-0">You can leave this page. The report stays in your report history.</p>}
    </Card>
  );
}

const isActiveHint = (s: OprStatusInfo['status']): boolean => s === 'Queued' || s === 'Processing' || s === 'Finalizing';
