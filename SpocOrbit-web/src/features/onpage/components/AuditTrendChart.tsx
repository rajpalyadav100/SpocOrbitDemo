import { useEffect, useId, useRef, useState } from 'react';
import { toErrorMessage } from '../../../api/client';
import { getCrawlHistory } from '../../../api/crawlApi';
import type { CrawlHistoryPage } from '../../../types/crawl';
import { TREND_PERIODS, formatNumber, formatShortDate, niceCeil } from '../lib';
import { CrawlCard } from './CrawlCard';

interface Props {
  websiteId: string;
  /** Changing this refetches (e.g. after a crawl finishes). */
  refreshKey: string | null;
}

const W = 600, H = 220, L = 46, R = 46, T = 10, B = 28;

/** Pages fetched (bars) and issues (line) per audit, one bar per job (FE-CRAWL-LIMIT-001: never summed across jobs). Fetches itself because the period is local to this card; stale responses are dropped. */
export function AuditTrendChart({ websiteId, refreshKey }: Props) {
  const [period, setPeriod] = useState<number>(6);
  const [state, setState] = useState<{ data: CrawlHistoryPage | null; loading: boolean; error: string | null }>({ data: null, loading: true, error: null });
  const seq = useRef(0);
  const selectId = useId();

  useEffect(() => {
    const n = ++seq.current;
    setState({ data: null, loading: true, error: null });
    getCrawlHistory(websiteId, 1, period)
      .then((data) => { if (n === seq.current) setState({ data, loading: false, error: null }); })
      .catch((e) => { if (n === seq.current) setState({ data: null, loading: false, error: toErrorMessage(e) }); });
    return () => { seq.current++; };
  }, [websiteId, period, refreshKey]);

  // Completed audits only, oldest first. The backend pages by count, so the periods are audit counts.
  const pts = (state.data?.items ?? [])
    .filter((i) => i.status === 'Completed')
    .map((i) => ({ jobId: i.jobId, at: i.completedAt ?? i.requestedAt, pagesCrawled: i.pagesFetched ?? i.pagesCrawled, issues: i.issuesFound }))
    .reverse();
  const select = (
    <>
      <label htmlFor={selectId} className="visually-hidden">Audit history period</label>
      <select id={selectId} className="so-crawl__select" value={period} onChange={(e) => setPeriod(Number(e.target.value))}>
        {TREND_PERIODS.map((p) => <option key={p.value} value={p.value}>{p.label}</option>)}
      </select>
    </>
  );

  const body = (() => {
    if (pts.length < 2) {
      return <div className="so-empty"><div className="so-empty__title">Not enough history yet</div><div className="so-text-muted">Run at least two audits to see a trend.</div></div>;
    }
    const maxPages = niceCeil(Math.max(...pts.map((p) => p.pagesCrawled), 1));
    const maxIssues = niceCeil(Math.max(...pts.map((p) => p.issues), 1));
    const slot = (W - L - R) / pts.length;
    const cx = (i: number) => L + slot * i + slot / 2;
    const yPages = (v: number) => T + (1 - v / maxPages) * (H - T - B);
    const yIssues = (v: number) => T + (1 - v / maxIssues) * (H - T - B);
    const line = pts.map((p, i) => `${i ? 'L' : 'M'}${cx(i).toFixed(1)},${yIssues(p.issues).toFixed(1)}`).join(' ');
    return (
      <>
        <svg viewBox={`0 0 ${W} ${H}`} className="so-crawl__svg" role="img" aria-label={`Audit history: ${pts.map((p) => `${formatShortDate(p.at)} ${formatNumber(p.pagesCrawled)} pages, ${formatNumber(p.issues)} issues`).join('; ')}`}>
          {[0, 1, 2, 3].map((i) => (
            <g key={i}>
              <line x1={L} x2={W - R} y1={yPages((maxPages / 3) * i)} y2={yPages((maxPages / 3) * i)} className="so-crawl__grid" />
              <text x={L - 6} y={yPages((maxPages / 3) * i) + 4} textAnchor="end" className="so-crawl__tick">{formatNumber(Math.round((maxPages / 3) * i))}</text>
              <text x={W - R + 6} y={yIssues((maxIssues / 3) * i) + 4} className="so-crawl__tick">{formatNumber(Math.round((maxIssues / 3) * i))}</text>
            </g>
          ))}
          {pts.map((p, i) => (
            <g key={p.jobId}>
              <rect x={cx(i) - slot * 0.3} y={yPages(p.pagesCrawled)} width={slot * 0.6} height={yPages(0) - yPages(p.pagesCrawled)} className={`so-crawl__bar${i === pts.length - 1 ? ' so-crawl__bar--latest' : ''}`}>
                <title>{`${formatShortDate(p.at)} · Pages fetched ${formatNumber(p.pagesCrawled)} · Issues ${formatNumber(p.issues)}`}</title>
              </rect>
              <text x={cx(i)} y={H - 8} textAnchor="middle" className="so-crawl__tick">{formatShortDate(p.at)}</text>
            </g>
          ))}
          <path d={line} className="so-crawl__line so-crawl__line--issues" />
          {pts.map((p, i) => (
            <circle key={p.jobId} cx={cx(i)} cy={yIssues(p.issues)} r={3.5} className="so-crawl__pt so-crawl__pt--issues">
              <title>{`${formatShortDate(p.at)} · Issues ${formatNumber(p.issues)}`}</title>
            </circle>
          ))}
        </svg>
        <ul className="so-crawl__legend-inline" aria-label="Chart legend">
          <li><span className="so-crawl__dot so-crawl__dot--bar" aria-hidden="true" />Pages Fetched</li>
          <li><span className="so-crawl__dot so-crawl__dot--issues" aria-hidden="true" />Issues</li>
        </ul>
        <table className="visually-hidden" aria-label="Audit history data">
          <thead><tr><th scope="col">Date</th><th scope="col">Pages fetched</th><th scope="col">Issues</th></tr></thead>
          <tbody>{pts.map((p) => <tr key={p.jobId}><td>{formatShortDate(p.at)}</td><td>{p.pagesCrawled}</td><td>{p.issues}</td></tr>)}</tbody>
        </table>
      </>
    );
  })();

  return (
    <CrawlCard title="Audit History Trend" loading={state.loading} error={state.error} action={select}>
      {body}
    </CrawlCard>
  );
}
