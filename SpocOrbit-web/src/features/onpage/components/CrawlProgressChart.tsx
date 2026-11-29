import type { CrawlProgressPoint } from '../../../types/crawl';
import { formatDateTime, formatNumber, formatShortTime, niceCeil } from '../lib';
import { CrawlCard } from './CrawlCard';

interface Props {
  /** Snapshots of the server-reported counts collected while this page watches a running audit. */
  points: CrawlProgressPoint[];
  loading: boolean;
}

const W = 600, H = 220, L = 46, R = 12, T = 10, B = 28;

/** Discovered vs crawled over time (inline SVG; no chart library in this app). Points carry tooltips; the data is also in a hidden table. */
export function CrawlProgressChart({ points: pts, loading }: Props) {
  const body = (() => {
    if (pts.length < 2) {
      return <div className="so-empty"><div className="so-empty__title">No progress data yet</div><div className="so-text-muted">Points are recorded while a running audit is open on this page.</div></div>;
    }
    const times = pts.map((p) => new Date(p.at).getTime());
    const t0 = Math.min(...times);
    const span = Math.max(...times) - t0 || 1;
    const max = niceCeil(Math.max(...pts.map((p) => p.discovered), 1));
    const x = (i: number) => L + ((times[i] - t0) / span) * (W - L - R);
    const y = (v: number) => T + (1 - v / max) * (H - T - B);
    const path = (key: 'discovered' | 'crawled') => pts.map((p, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)},${y(p[key]).toFixed(1)}`).join(' ');
    const step = Math.ceil(pts.length / 7);
    const last = pts[pts.length - 1];
    return (
      <>
        <svg viewBox={`0 0 ${W} ${H}`} className="so-crawl__svg" role="img" aria-label={`Crawl progress: ${formatNumber(last.discovered)} URLs discovered and ${formatNumber(last.crawled)} crawled at ${formatShortTime(last.at)}`}>
          {[0, 1, 2, 3].map((i) => {
            const v = (max / 3) * i;
            return (
              <g key={i}>
                <line x1={L} x2={W - R} y1={y(v)} y2={y(v)} className="so-crawl__grid" />
                <text x={L - 6} y={y(v) + 4} textAnchor="end" className="so-crawl__tick">{formatNumber(Math.round(v))}</text>
              </g>
            );
          })}
          {pts.map((p, i) => i % step === 0 && <text key={p.at} x={x(i)} y={H - 8} textAnchor="middle" className="so-crawl__tick">{formatShortTime(p.at)}</text>)}
          {(['discovered', 'crawled'] as const).map((k) => (
            <path key={`area-${k}`} d={`${path(k)} L${x(pts.length - 1).toFixed(1)},${y(0).toFixed(1)} L${x(0).toFixed(1)},${y(0).toFixed(1)} Z`} className={`so-crawl__area so-crawl__area--${k}`} />
          ))}
          <path d={path('discovered')} className="so-crawl__line so-crawl__line--discovered" />
          <path d={path('crawled')} className="so-crawl__line so-crawl__line--crawled" />
          {pts.map((p, i) => (
            <g key={p.at}>
              <circle cx={x(i)} cy={y(p.discovered)} r={3.5} className="so-crawl__pt so-crawl__pt--discovered"><title>{`${formatDateTime(p.at)} · Discovered ${formatNumber(p.discovered)}`}</title></circle>
              <circle cx={x(i)} cy={y(p.crawled)} r={3.5} className="so-crawl__pt so-crawl__pt--crawled"><title>{`${formatDateTime(p.at)} · Crawled ${formatNumber(p.crawled)}`}</title></circle>
            </g>
          ))}
        </svg>
        <ul className="so-crawl__legend-inline" aria-label="Chart legend">
          <li><span className="so-crawl__dot so-crawl__dot--discovered" aria-hidden="true" />Discovered ({formatNumber(last.discovered)})</li>
          <li><span className="so-crawl__dot so-crawl__dot--crawled" aria-hidden="true" />Crawled ({formatNumber(last.crawled)})</li>
        </ul>
        <table className="visually-hidden" aria-label="Crawl progress data">
          <thead><tr><th scope="col">Time</th><th scope="col">Discovered</th><th scope="col">Crawled</th></tr></thead>
          <tbody>{pts.map((p) => <tr key={p.at}><td>{formatDateTime(p.at)}</td><td>{p.discovered}</td><td>{p.crawled}</td></tr>)}</tbody>
        </table>
      </>
    );
  })();
  return <CrawlCard title="Crawl Progress" loading={loading} error={null}>{body}</CrawlCard>;
}
