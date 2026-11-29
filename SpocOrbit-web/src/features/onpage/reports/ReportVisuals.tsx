import type { OprPerformanceData, OprSummaryData } from '../../../types/onPageReport';
import { formatDateTime, formatNumber, pagesOfLimit } from '../lib';
import { issueDistribution, scoreBand, scoreText, scoreTrendSeries } from './lib';

// Design gap 4: the report viewer's summary visuals from the DG-ON-014 design (score ring, key metrics, issue distribution donut, section
// score cards, performance trend). Every figure is the server's value; a missing score reads "Unavailable", never 0.

const R = 15.9155; // circumference = 100, so an arc's length equals its percentage

/** The overall On-Page SEO score as a ring out of 100, with the change against the previous audit. */
export function ScoreRing({ summary }: { summary: OprSummaryData }) {
  const score = summary.overallScore;
  const band = scoreBand(score);
  const change = summary.scoreChange;
  const previous = summary.previousOverallScore;
  return (
    <section className="so-card so-opr__card" aria-labelledby="opr-score-h">
      <h4 id="opr-score-h" className="so-card__title so-small">On-Page SEO Score</h4>
      <div className="so-opr__ring-wrap">
        <svg viewBox="0 0 42 42" className="so-opr__ring" role="img"
          aria-label={score == null ? 'On-Page SEO score unavailable' : `On-Page SEO score ${scoreText(score)} out of 100`}>
          <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
          {score != null && (
            <circle cx="21" cy="21" r={R} className={`so-opr__ring-arc so-opr__ring-arc--${band}`}
              strokeDasharray={`${Math.max(0, Math.min(100, score))} ${100 - Math.max(0, Math.min(100, score))}`} strokeDashoffset={25} />
          )}
          <text x="21" y={score == null ? 22.5 : 22} textAnchor="middle" className={score == null ? 'so-opr__ring-na' : 'so-tech__donut-total'}>
            {score == null ? 'Unavailable' : scoreText(score)}
          </text>
          {score != null && <text x="21" y="27" textAnchor="middle" className="so-tech__donut-sub">/100</text>}
        </svg>
        {score != null && change != null && (
          <p className={`so-opr__change so-opr__change--${change > 0 ? 'up' : change < 0 ? 'down' : 'flat'}`}>
            {change > 0 ? '+' : ''}{scoreText(change)} pts
            <span className="so-text-muted"> vs previous{previous != null ? ` (${scoreText(previous)})` : ''}</span>
          </p>
        )}
        {score != null && change == null && <p className="so-text-muted so-small mb-0">First audit: nothing to compare yet.</p>}
      </div>
    </section>
  );
}

/** Pages and issue counts of this audit, as in the design's Key Metrics card. */
export function KeyMetrics({ summary }: { summary: OprSummaryData }) {
  const rows: Array<[string, string, string]> = [
    // FE-CRAWL-LIMIT-001: this audit's own unique fetched pages, against the plan limit when reported.
    ['Pages fetched (this audit)', pagesOfLimit(summary.pagesFetched ?? summary.pagesCrawled, summary.pageLimit ?? null), 'pages'],
    ['Total issues', formatNumber(summary.totalIssues), 'total'],
    ['Critical issues', formatNumber(summary.severity.critical), 'critical'],
    ['High issues', formatNumber(summary.severity.high), 'high'],
    ['Medium issues', formatNumber(summary.severity.medium), 'medium'],
    ['Low issues', formatNumber(summary.severity.low), 'low'],
  ];
  return (
    <section className="so-card so-opr__card" aria-labelledby="opr-km-h">
      <h4 id="opr-km-h" className="so-card__title so-small">Key Metrics</h4>
      <dl className="so-opr__metrics">
        {rows.map(([label, value, tone]) => (
          <div key={label}><dt><span className={`so-opr__dot so-opr__dot--${tone}`} aria-hidden="true" />{label}</dt><dd>{value}</dd></div>
        ))}
      </dl>
    </section>
  );
}

/** Issues by severity as a donut with a legend (count and share). */
export function IssueDistribution({ summary }: { summary: OprSummaryData }) {
  const parts = issueDistribution(summary.severity);
  const total = parts.reduce((n, p) => n + p.count, 0);
  let offset = 0;
  return (
    <section className="so-card so-opr__card" aria-labelledby="opr-dist-h">
      <h4 id="opr-dist-h" className="so-card__title so-small">Issue Distribution</h4>
      {total === 0 ? (
        <p className="so-text-muted mb-0">No issues were found in this audit.</p>
      ) : (
        <div className="so-tech__donut-row">
          <svg viewBox="0 0 42 42" className="so-tech__donut" role="img"
            aria-label={`${formatNumber(total)} issues: ${parts.map((p) => `${p.label} ${formatNumber(p.count)} (${p.percent}%)`).join(', ')}.`}>
            <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
            {parts.map((p) => {
              const len = total > 0 ? (p.count / total) * 100 : 0;
              const seg = p.count > 0 && (
                <circle key={p.key} cx="21" cy="21" r={R} className={`so-tech__seg so-opr__seg--${p.key}`} strokeDasharray={`${len} ${100 - len}`} strokeDashoffset={25 - offset} />
              );
              offset += len;
              return seg;
            })}
            <text x="21" y="22" textAnchor="middle" className="so-tech__donut-total">{formatNumber(total)}</text>
            <text x="21" y="27" textAnchor="middle" className="so-tech__donut-sub">Issues</text>
          </svg>
          <ul className="so-tech__legend" aria-label="Issues by severity">
            {parts.map((p) => (
              <li key={p.key}>
                <span className={`so-opr__dot so-opr__dot--${p.key}`} aria-hidden="true" />
                <span>{p.label}</span>
                <span className="so-tech__legend-value">{formatNumber(p.count)} ({p.percent}%)</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
}

/** One card per report section with its score out of 100 and the basis the server used. */
export function SectionScoreCards({ scores }: { scores: NonNullable<OprSummaryData['sectionScores']> }) {
  return (
    <section aria-labelledby="opr-sec-h">
      <h4 id="opr-sec-h" className="so-card__title so-small">Section Scores</h4>
      <ul className="so-opr__sections" aria-label="Section scores">
        {scores.map((c) => (
          <li key={c.section} className={`so-opr__section so-opr__section--${scoreBand(c.score)}`} title={c.basis}>
            <span className="so-opr__section-name">{c.name}</span>
            <span className="so-opr__section-score">{c.score == null ? 'Unavailable' : <>{scoreText(c.score)}<span className="so-text-muted">/100</span></>}</span>
            <span className="visually-hidden">. {c.basis}</span>
          </li>
        ))}
      </ul>
    </section>
  );
}

const W = 320;
const H = 120;
const PAD = { l: 28, r: 8, t: 8, b: 20 };

/** The website's average performance score per measurement, one line per device (from the report's performance trend). */
export function PerformanceTrendChart({ trend }: { trend: NonNullable<OprPerformanceData['trend']> }) {
  const series = scoreTrendSeries(trend);
  const all = series.flatMap((s) => s.points);
  if (all.length < 2) return <p className="so-text-muted mb-0">At least two measurements are needed to show a trend.</p>;
  const times = all.map((p) => p.t);
  const t0 = Math.min(...times);
  const t1 = Math.max(...times);
  const x = (t: number) => PAD.l + (t1 === t0 ? 0.5 : (t - t0) / (t1 - t0)) * (W - PAD.l - PAD.r);
  const y = (v: number) => PAD.t + (1 - v / 100) * (H - PAD.t - PAD.b);
  const label = series.map((s) => `${s.device}: ${s.points.map((p) => `${formatDateTime(p.at)} ${scoreText(p.score)}`).join(', ')}`).join('; ');
  return (
    <figure className="so-opr__trend">
      <svg viewBox={`0 0 ${W} ${H}`} role="img" aria-label={`Average performance score over time. ${label}.`}>
        {[0, 50, 100].map((v) => (
          <g key={v}>
            <line x1={PAD.l} x2={W - PAD.r} y1={y(v)} y2={y(v)} className="so-opr__grid" />
            <text x={PAD.l - 4} y={y(v) + 3} textAnchor="end" className="so-opr__axis">{v}</text>
          </g>
        ))}
        {series.map((s, i) => (
          <g key={s.device} className={`so-opr__series so-opr__series--${i % 3}`}>
            <path d={s.points.map((p, k) => `${k ? 'L' : 'M'}${x(p.t).toFixed(1)},${y(p.score).toFixed(1)}`).join(' ')} fill="none" />
            {s.points.map((p) => <circle key={p.at} cx={x(p.t)} cy={y(p.score)} r={2.5} />)}
          </g>
        ))}
      </svg>
      <figcaption className="so-opr__trend-legend">
        {series.map((s, i) => <span key={s.device}><span className={`so-opr__swatch so-opr__series--${i % 3}`} aria-hidden="true" />{s.device}</span>)}
      </figcaption>
    </figure>
  );
}
