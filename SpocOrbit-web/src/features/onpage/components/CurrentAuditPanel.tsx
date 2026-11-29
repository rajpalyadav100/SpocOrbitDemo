import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Timer } from '../../../components/icons';
import { ProgressBar } from '../../../components/ProgressBar';
import type { CrawlJob } from '../../../types/crawl';
import { crawlPageView, crawlStatusLabel, formatDateTime, formatElapsed, formatNumber, isActiveCrawl, pagesOfLimit } from '../lib';

interface Props {
  job: CrawlJob | null;
  /** Backend-calculated percent for this job (GET jobs/{id}); null when not loaded. */
  progressPercent: number | null;
  loading: boolean;
  error: string | null;
  nowMs: number;
  cancelRequested: boolean;
  onCancel: () => void;
}

/** Current Audit card. Status, counts and percent are server values; only the elapsed time is derived from server timestamps. */
export function CurrentAuditPanel({ job, progressPercent, loading, error, nowMs, cancelRequested, onCancel }: Props) {
  if (loading) return <div className="so-skeleton so-crawl__skeleton" role="status" aria-label="Loading current audit" />;
  if (error) return <Alert variant="error">Current audit is unavailable. {error}</Alert>;

  if (!job) {
    return (
      <Card className="so-crawl__current">
        <div className="so-empty">
          <div className="so-empty__title">No crawl history yet</div>
          <div className="so-text-muted">Start your first audit to discover website URLs and identify issues.</div>
        </div>
      </Card>
    );
  }

  const active = isActiveCrawl(job.status);
  const status = cancelRequested && active ? 'Cancelling' : crawlStatusLabel(job.status);
  const percent = progressPercent;
  // FE-CRAWL-LIMIT-001: this job's own fetched count, against the plan limit when reported.
  const view = crawlPageView(job);
  const fetched = view.fetched ?? 0;
  const note =
    cancelRequested && active ? 'Cancellation requested. Waiting for the crawl to stop.'
    : job.status === 'Pending' ? 'Waiting for a crawl worker to pick this up…'
    : job.status === 'Completed' ? `Completed: ${formatDateTime(job.completedAt)} · Pages fetched in this crawl: ${pagesOfLimit(fetched, view.limit)}`
    : job.status === 'Failed' ? (job.error ?? 'The audit failed.')
    : job.status === 'Cancelled' ? 'The audit was cancelled. Partial results are shown where available.'
    : null;

  return (
    <Card className="so-crawl__current">
      <div className="so-crawl__current-head">
        <div>
          <h3 className="so-card__title mb-0">
            Current Audit <span className={`so-onpage__pill so-onpage__pill--${status.toLowerCase()}`}>{status}</span>
          </h3>
          <p className="so-text-muted mb-0 so-crawl__started">Started: {formatDateTime(job.startedAt ?? job.requestedAt)}</p>
        </div>
        {job.status !== 'Pending' && (
          <div className="so-crawl__elapsed">
            <Timer size={26} />
            <span>
              <span className="so-text-muted">Elapsed Time</span>
              <strong>{formatElapsed(job.startedAt, job.completedAt, nowMs)}</strong>
            </span>
          </div>
        )}
      </div>
      <div role="status" aria-live="polite" className="so-crawl__live">
        <span className="visually-hidden">Audit status: {status}. </span>
        {note && <span>{note}</span>}
      </div>
      {/* Progress is shown only while the audit is queued or running. */}
      {job.status === 'Running' && (
        percent !== null ? (
          <div className="so-crawl__progress">
            <ProgressBar label="Audit progress" percent={percent} valueText={`${Math.round(percent)} percent`} />
            <span className="so-crawl__percent">{Math.round(percent)}%</span>
          </div>
        ) : (
          <p className="so-text-muted mb-0">Progress is not reported yet · {formatNumber(fetched)} pages fetched so far</p>
        )
      )}
      {active && !cancelRequested && (
        <div className="mt-2"><Button variant="danger" onClick={onCancel}>Cancel Audit</Button></div>
      )}
    </Card>
  );
}
