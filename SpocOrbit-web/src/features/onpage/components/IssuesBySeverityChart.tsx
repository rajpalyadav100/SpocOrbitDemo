import { Card } from '../../../components/Card';
import type { SeoOverviewSummary } from '../../../types/seo';
import { formatNumber } from '../lib';

interface Props {
  summary: SeoOverviewSummary | null;
  loading: boolean;
}

const SEGMENTS = [
  { key: 'errors', label: 'Errors', cls: 'error' },
  { key: 'warnings', label: 'Warnings', cls: 'warning' },
  { key: 'info', label: 'Info', cls: 'info' },
] as const;

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage
const GAP = 0.6; // small white gap between segments

/** Donut + legend. Every segment has a text label and count, so colour is never the only signal. */
export function IssuesBySeverityChart({ summary, loading }: Props) {
  const total = summary ? summary.errors + summary.warnings + summary.info : 0;
  const label = summary
    ? `Issues by severity: ${summary.errors} errors, ${summary.warnings} warnings, ${summary.info} info, ${total} in total`
    : 'Issues by severity: not available';

  let offset = 0;
  return (
    <Card>
      <div className="so-onpage__card-head">
        <h3 className="so-card__title mb-0">Issues by Severity</h3>
      </div>
      {loading ? (
        <p className="so-text-muted mb-0">Loading severity counts…</p>
      ) : !summary ? (
        <div className="so-empty"><div className="so-empty__title">Not available yet</div><div className="so-text-muted">Severity counts appear after a crawl completes.</div></div>
      ) : (
        <div className="so-onpage__donut-wrap">
          <div className="so-onpage__donut">
            <svg viewBox="0 0 42 42" role="img" aria-label={label}>
              <circle className="so-onpage__ring" cx="21" cy="21" r={R} />
              {total > 0 && SEGMENTS.map((s) => {
                const len = (summary[s.key] / total) * 100;
                const shown = len > 0 ? Math.max(len - (len < 100 ? GAP : 0), 0.01) : 0;
                const el = (
                  <circle
                    key={s.key}
                    className={`so-onpage__seg so-onpage__seg--${s.cls}`}
                    cx="21" cy="21" r={R}
                    strokeDasharray={`${shown} ${100 - shown}`}
                    strokeDashoffset={25 - offset}
                  />
                );
                offset += len;
                return el;
              })}
            </svg>
            <div className="so-onpage__donut-total" aria-hidden="true">
              <strong>{formatNumber(total)}</strong>
              <span>Issues</span>
            </div>
          </div>
          <ul className="so-onpage__legend" aria-label="Severity summary">
            {SEGMENTS.map((s) => (
              <li key={s.key}>
                <span className="so-onpage__legend-label">
                  <span className={`so-onpage__dot so-onpage__dot--${s.cls}`} aria-hidden="true" />
                  {s.label}
                </span>
                <span className="so-onpage__legend-count">{formatNumber(summary[s.key])}</span>
                <span className="so-onpage__legend-pct">({total ? Math.round((summary[s.key] / total) * 100) : 0}%)</span>
              </li>
            ))}
          </ul>
        </div>
      )}
      <p className="visually-hidden">Severity reflects SpocOrbit prioritisation, not search-engine ranking.</p>
    </Card>
  );
}
