import type { AmDistributionItem, AmTrendPoint } from '../../../types/auditMonitoring';
import { formatNumber, formatShortDate, niceCeil } from '../lib';
import { CLASSIFICATIONS, percentOf } from './lib';

// DG-ON-013-F1: inline SVG charts (no chart library in this repo). Each has a text description and a hidden data table.

const W = 600, H = 220, L = 40, R = 12, T = 10, B = 28;
/** The backend trend has no per-audit Persistent count, so only New, Resolved and Regressed are drawn; Persistent is a total on the dashboard. */
const SERIES = [
  { key: 'new', field: 'newIssues', label: 'New' }, { key: 'resolved', field: 'resolvedIssues', label: 'Resolved' }, { key: 'regressed', field: 'regressedIssues', label: 'Regressed' },
] as const;

export interface LifecycleCounts { new: number; resolved: number; persistent: number; regressed: number }
/** Backend distribution items (key New | Persistent | Resolved | Regressed) -> counts; a missing key is 0. */
export function toCounts(items: AmDistributionItem[]): LifecycleCounts {
  const get = (k: string) => items.find((i) => i.key.toLowerCase() === k)?.count ?? 0;
  return { new: get('new'), resolved: get('resolved'), persistent: get('persistent'), regressed: get('regressed') };
}

/** Four lifecycle series over time; series are told apart by colour, dash pattern and the legend text. */
export function LifecycleTrendChart({ points }: { points: AmTrendPoint[] }) {
  if (points.length < 2) {
    return <div className="so-empty"><div className="so-empty__title">Not enough history yet</div><div className="so-text-muted">Run at least two audits in this period to see a trend.</div></div>;
  }
  const max = niceCeil(Math.max(...points.flatMap((p) => [p.newIssues, p.resolvedIssues, p.regressedIssues]), 1));
  const slot = (W - L - R) / (points.length - 1);
  const x = (i: number) => L + slot * i;
  const y = (v: number) => T + (1 - v / max) * (H - T - B);
  const summary = `Issue lifecycle trend, ${points.length} audits: ${points.map((p) => `${formatShortDate(p.date)} new ${p.newIssues}, resolved ${p.resolvedIssues}, regressed ${p.regressedIssues}`).join('; ')}`;
  return (
    <>
      <svg viewBox={`0 0 ${W} ${H}`} className="so-crawl__svg" role="img" aria-label={summary}>
        {[0, 1, 2, 3].map((i) => (
          <g key={i}>
            <line x1={L} x2={W - R} y1={y((max / 3) * i)} y2={y((max / 3) * i)} className="so-crawl__grid" />
            <text x={L - 6} y={y((max / 3) * i) + 4} textAnchor="end" className="so-crawl__tick">{formatNumber(Math.round((max / 3) * i))}</text>
          </g>
        ))}
        {points.map((p, i) => <text key={p.snapshotId} x={x(i)} y={H - 8} textAnchor="middle" className="so-crawl__tick">{formatShortDate(p.date)}</text>)}
        {SERIES.map((s) => (
          <g key={s.key} className={`so-am__series so-am__series--${s.key}`}>
            <path d={points.map((p, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)},${y(p[s.field]).toFixed(1)}`).join(' ')} fill="none" />
            {points.map((p, i) => (
              <circle key={p.snapshotId} cx={x(i)} cy={y(p[s.field])} r={3.5}><title>{`${formatShortDate(p.date)} · ${s.label} ${formatNumber(p[s.field])}`}</title></circle>
            ))}
          </g>
        ))}
      </svg>
      <ul className="so-crawl__legend-inline" aria-label="Chart legend">
        {SERIES.map((s) => <li key={s.key}><span className={`so-am__swatch so-am__swatch--${s.key}`} aria-hidden="true" />{s.label}</li>)}
      </ul>
      <table className="visually-hidden" aria-label="Issue lifecycle trend data">
        <thead><tr><th scope="col">Date</th>{SERIES.map((s) => <th key={s.key} scope="col">{s.label}</th>)}</tr></thead>
        <tbody>{points.map((p) => <tr key={p.snapshotId}><td>{formatShortDate(p.date)}</td>{SERIES.map((s) => <td key={s.key}>{p[s.field]}</td>)}</tr>)}</tbody>
      </table>
    </>
  );
}

const R_OUT = 52, CIRC = 2 * Math.PI * R_OUT;

/** Donut of the current New / Resolved / Persistent / Regressed split, with count and percentage in a legend. */
export function IssueStatusDonut({ counts }: { counts: LifecycleCounts }) {
  const total = counts.new + counts.resolved + counts.persistent + counts.regressed;
  if (total === 0) {
    return <div className="so-empty"><div className="so-empty__title">No issues recorded</div><div className="so-text-muted">There are no issues in the latest audit.</div></div>;
  }
  let offset = 0;
  const label = `Current issue status, ${formatNumber(total)} issues: ${CLASSIFICATIONS.map((c) => `${c} ${counts[c.toLowerCase() as keyof LifecycleCounts]} (${percentOf(counts[c.toLowerCase() as keyof LifecycleCounts], total)})`).join(', ')}`;
  return (
    <div className="so-am__donut">
      <svg viewBox="0 0 140 140" className="so-am__donut-svg" role="img" aria-label={label}>
        {CLASSIFICATIONS.map((c) => {
          const v = counts[c.toLowerCase() as keyof LifecycleCounts];
          const len = (v / total) * CIRC;
          const el = <circle key={c} cx="70" cy="70" r={R_OUT} fill="none" strokeWidth="16" className={`so-am__arc so-am__arc--${c.toLowerCase()}`} strokeDasharray={`${len} ${CIRC - len}`} strokeDashoffset={-offset} transform="rotate(-90 70 70)" />;
          offset += len;
          return el;
        })}
        <text x="70" y="68" textAnchor="middle" className="so-am__donut-total">{formatNumber(total)}</text>
        <text x="70" y="86" textAnchor="middle" className="so-crawl__tick">Issues</text>
      </svg>
      <ul className="so-am__donut-legend">
        {CLASSIFICATIONS.map((c) => {
          const v = counts[c.toLowerCase() as keyof LifecycleCounts];
          return <li key={c}><span className={`so-am__swatch so-am__swatch--${c.toLowerCase()}`} aria-hidden="true" />{c}: {formatNumber(v)} ({percentOf(v, total)})</li>;
        })}
      </ul>
    </div>
  );
}
