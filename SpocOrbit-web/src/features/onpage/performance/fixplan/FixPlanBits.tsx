import { Link } from 'react-router-dom';
import { ProgressBar } from '../../../../components/ProgressBar';
import { ArrowLeft } from '../../../../components/icons';
import type { FixItemStatus, FixPlanProgress, FixResult } from '../../../../types/performanceFix';
import { FIX_STATUS_GLYPH, FIX_STATUS_LABEL, RESULT_GLYPH } from './lib';

// FE-ON-012-F2: small shared pieces. Status and result are text with a glyph, never colour alone.

export function FixStatusChip({ status }: { status: FixItemStatus }) {
  return <span className={`so-pp__chip so-fp__status so-fp__status--${status.toLowerCase()}`}><span aria-hidden="true">{FIX_STATUS_GLYPH[status]}</span> {FIX_STATUS_LABEL[status]}</span>;
}

export function ResultChip({ result }: { result: FixResult | null }) {
  if (!result) return <span className="so-pp__na">Unavailable</span>;
  return <span className={`so-pp__chip so-fp__result so-fp__result--${result.toLowerCase()}`}><span aria-hidden="true">{RESULT_GLYPH[result]}</span> {result}</span>;
}

export function BackLink({ to, children }: { to: string; children: string }) {
  return <Link to={to} className="btn so-btn so-onpage__btn"><ArrowLeft size={16} />{children}</Link>;
}

/** Counts and a progress bar. Every number is the server's; the screen-reader text says it in words. */
export function PlanProgressSummary({ progress }: { progress: FixPlanProgress }) {
  const pct = Math.max(0, Math.min(100, Math.round(progress.completionPercent)));
  const cells: Array<[string, number]> = [
    ['Total tasks', progress.totalItems], ['Completed', progress.completedItems], ['Pending', progress.pendingItems],
    ['In progress', progress.inProgressItems], ['Blocked', progress.blockedItems], ['Deferred', progress.deferredItems],
  ];
  return (
    <div className="so-fp__progress">
      <ProgressBar label="Fix plan completion" percent={pct} valueText={`${progress.completedItems} of ${progress.totalItems} tasks completed, ${pct} percent`} />
      <p className="so-small so-text-muted mb-2">{progress.completedItems} of {progress.totalItems} completed ({pct}%)</p>
      <dl className="so-fp__counts">
        {cells.map(([label, n]) => <div key={label} className="so-pp__metric"><dt className="so-pp__metric-label">{label}</dt><dd className="so-pp__metric-value mb-0">{n}</dd></div>)}
      </dl>
    </div>
  );
}
