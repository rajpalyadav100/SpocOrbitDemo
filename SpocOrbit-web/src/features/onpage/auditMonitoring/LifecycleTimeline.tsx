import type { AmLifecycleEvent } from '../../../types/auditMonitoring';
import { formatDateTimeLong } from '../lib';
import { LifecycleBadge } from './Bits';
import { auditCode, reviewStatusLabel } from './lib';

// FE-ON-013-F1.7: lifecycle history of one issue. Classification changes (automatic) and review-status changes (user) are labelled apart.

/** Event title from what changed; the backend sends no event "kind". */
export function eventTitle(e: AmLifecycleEvent): string {
  if (e.previousClassification === null && e.previousReviewStatus === null) return 'Issue first detected';
  if (e.previousClassification === e.newClassification && e.previousReviewStatus !== e.newReviewStatus) return 'User review status updated';
  switch (e.newClassification) {
    case 'Resolved': return 'Issue resolved';
    case 'Regressed': return e.reappearedAt ? 'Issue reappeared and was classified as regressed' : 'Issue classified as regressed';
    case 'Persistent': return 'Issue remained persistent';
    default: return e.reappearedAt ? 'Issue reappeared' : 'Issue detected again';
  }
}

export function LifecycleTimeline({ events }: { events: AmLifecycleEvent[] }) {
  if (events.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No lifecycle history</div><div className="so-text-muted">No events have been recorded for this issue yet.</div></div>;
  }
  return (
    <ol className="so-am__timeline" aria-label="Lifecycle timeline">
      {events.map((e) => (
        <li key={e.id} className="so-am__event">
          <div className="so-am__event-head">
            <strong>{eventTitle(e)}</strong>
            <time dateTime={e.createdAt}>{formatDateTimeLong(e.createdAt)}</time>
          </div>
          <dl className="so-am__facts so-am__facts--compact">
            <div><dt>Classification (automatic)</dt><dd>{e.previousClassification ? <LifecycleBadge value={e.previousClassification} /> : '—'} → <LifecycleBadge value={e.newClassification} /></dd></div>
            <div><dt>Review status (user)</dt><dd>{e.previousReviewStatus ? reviewStatusLabel(e.previousReviewStatus) : '—'} → {reviewStatusLabel(e.newReviewStatus)}</dd></div>
            {e.crawlJobId && <div><dt>Audit</dt><dd title={e.crawlJobId}>{auditCode(e.crawlJobId)}</dd></div>}
            {e.changedBy && <div><dt>Changed by</dt><dd title={e.changedBy}>User {auditCode(e.changedBy)}</dd></div>}
          </dl>
        </li>
      ))}
    </ol>
  );
}
