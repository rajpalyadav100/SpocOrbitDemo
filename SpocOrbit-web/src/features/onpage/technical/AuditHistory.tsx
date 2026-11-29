import type { TechnicalRun, TechnicalTrendPoint } from '../../../types/technicalSeo';
import { formatDateTime, formatNumber, formatShortDate, niceCeil } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { auditCode, evaluationLabel } from './lib';

// DG-ON-004: Recent Audit Runs and the Rule Trend chart. Both are API-driven (runs and trends endpoints).

interface RunsProps {
  runs: TechnicalRun[] | null;
  loading: boolean;
  error: string | null;
  selectedAuditId: string | undefined;
  onSelect: (auditId: string) => void;
}

export function RecentAuditRuns({ runs, loading, error, selectedAuditId, onSelect }: RunsProps) {
  return (
    <CrawlCard title="Recent Audit Runs" loading={loading} error={error}>
      {!runs || runs.length === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No audit runs yet</div><div className="so-text-muted">Run the rule engine on a completed audit to see it here.</div></div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table so-pf__table" aria-label="Recent audit runs">
            <thead>
              <tr>
                <th scope="col">Audit ID</th><th scope="col">Started At</th><th scope="col">Completed At</th>
                <th scope="col">Scope</th><th scope="col">Pages</th><th scope="col">Issues</th><th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              {runs.map((r) => (
                <tr key={r.auditId}>
                  <td>
                    <button type="button" className="so-tech__link-btn" aria-current={r.auditId === selectedAuditId ? 'true' : undefined} onClick={() => onSelect(r.auditId)}>
                      {auditCode(r, runs)}
                    </button>
                  </td>
                  <td>{formatDateTime(r.startedAt)}</td>
                  <td>{formatDateTime(r.completedAt)}</td>
                  <td>{r.scope}</td>
                  <td>{formatNumber(r.pages)}</td>
                  <td>{formatNumber(r.issues)}</td>
                  <td><span className={`so-badge so-badge--${(r.status ?? '').toLowerCase()}`}>{r.status ? evaluationLabel(r.status) : '—'}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </CrawlCard>
  );
}

const W = 600, H = 220, L = 46, R = 16, T = 10, B = 28;

/** Total issues (bars) and errors (line) per audit, oldest first. Fewer than six audits shows what exists. */
export function RuleTrendChart({ points, loading, error }: { points: TechnicalTrendPoint[] | null; loading: boolean; error: string | null }) {
  const pts = [...(points ?? [])].sort((a, b) => a.at.localeCompare(b.at));
  const body = (() => {
    if (pts.length === 0) {
      return <div className="so-empty"><div className="so-empty__title">No trend data yet</div><div className="so-text-muted">Trends appear after the rule engine has run on an audit.</div></div>;
    }
    // Errors are part of total issues, so one scale serves both series.
    const max = niceCeil(Math.max(...pts.map((p) => p.totalIssues), 1));
    const slot = (W - L - R) / pts.length;
    const cx = (i: number) => L + slot * i + slot / 2;
    const y = (v: number) => T + (1 - v / max) * (H - T - B);
    const line = pts.map((p, i) => `${i ? 'L' : 'M'}${cx(i).toFixed(1)},${y(p.errors).toFixed(1)}`).join(' ');
    return (
      <>
        <svg viewBox={`0 0 ${W} ${H}`} className="so-crawl__svg" role="img"
          aria-label={`Rule trend: ${pts.map((p) => `${formatShortDate(p.at)} ${formatNumber(p.totalIssues)} total issues, ${formatNumber(p.errors)} errors`).join('; ')}`}>
          {[0, 1, 2, 3].map((i) => (
            <g key={i}>
              <line x1={L} x2={W - R} y1={y((max / 3) * i)} y2={y((max / 3) * i)} className="so-crawl__grid" />
              <text x={L - 6} y={y((max / 3) * i) + 4} textAnchor="end" className="so-crawl__tick">{formatNumber(Math.round((max / 3) * i))}</text>
            </g>
          ))}
          {pts.map((p, i) => (
            <g key={p.auditId}>
              <rect x={cx(i) - slot * 0.3} y={y(p.totalIssues)} width={slot * 0.6} height={y(0) - y(p.totalIssues)} className="so-crawl__bar">
                <title>{`${formatShortDate(p.at)} · Total issues ${formatNumber(p.totalIssues)} · Errors ${formatNumber(p.errors)}`}</title>
              </rect>
              <text x={cx(i)} y={H - 8} textAnchor="middle" className="so-crawl__tick">{formatShortDate(p.at)}</text>
            </g>
          ))}
          <path d={line} className="so-crawl__line so-crawl__line--issues" />
          {pts.map((p, i) => <circle key={p.auditId} cx={cx(i)} cy={y(p.errors)} r={3.5} className="so-crawl__pt so-crawl__pt--issues" />)}
        </svg>
        <ul className="so-crawl__legend-inline" aria-label="Chart legend">
          <li><span className="so-crawl__dot so-crawl__dot--bar" aria-hidden="true" />Total Issues</li>
          <li><span className="so-crawl__dot so-crawl__dot--issues" aria-hidden="true" />Errors</li>
        </ul>
        <table className="visually-hidden" aria-label="Rule trend data">
          <thead><tr><th scope="col">Date</th><th scope="col">Total issues</th><th scope="col">Errors</th></tr></thead>
          <tbody>{pts.map((p) => <tr key={p.auditId}><td>{formatShortDate(p.at)}</td><td>{p.totalIssues}</td><td>{p.errors}</td></tr>)}</tbody>
        </table>
      </>
    );
  })();
  return <CrawlCard title="Rule Trend" subtitle="Last 6 Audits" loading={loading} error={error}>{body}</CrawlCard>;
}
