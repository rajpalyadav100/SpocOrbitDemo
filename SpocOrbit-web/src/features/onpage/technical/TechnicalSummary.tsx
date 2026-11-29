import { ArrowDown, ArrowUp, CircleX, FileText, Info, Layers, ShieldCheck, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { TechnicalSummary } from '../../../types/technicalSeo';
import { formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { categoryBars, severitySlices } from './lib';

// DG-ON-004: summary cards and the three analytics panels. Every value comes from the selected audit's summary; the backend
// supplies the comparison percentages, so a change pill shows only when it is present.

interface Card {
  label: string;
  value: string;
  icon: IconComponent;
  tone: 'blue' | 'red' | 'amber';
  note?: string;
  change?: number;
  upIsGood?: boolean;
}

export function ChangePill({ percent, upIsGood }: { percent: number; upIsGood: boolean }) {
  const rounded = Math.round(percent);
  const flat = rounded === 0;
  const up = percent > 0;
  const Arrow = up ? ArrowUp : ArrowDown;
  return (
    <span className={`so-crawl__delta so-crawl__delta--${flat ? 'flat' : up === upIsGood ? 'good' : 'bad'}`}>
      {!flat && <Arrow size={12} strokeWidth={3} />}
      {rounded > 0 ? '+' : ''}{rounded}%
      <span className="visually-hidden"> compared with the previous audit</span>
    </span>
  );
}

export function TechnicalStatCards({ summary, loading }: { summary: TechnicalSummary | null; loading: boolean }) {
  if (loading || !summary) return <div className="so-skeleton" role="status" aria-label="Loading technical SEO statistics" />;
  const c = summary.changes;
  const cards: Card[] = [
    { label: 'Rules Evaluated', value: formatNumber(summary.rulesEvaluated), icon: Layers, tone: 'blue' },
    { label: 'Pages Analyzed', value: formatNumber(summary.pagesAnalyzed), icon: FileText, tone: 'blue', change: c?.pagesAnalyzed, upIsGood: true },
    { label: 'Errors', value: formatNumber(summary.errors), icon: CircleX, tone: 'red', change: c?.errors, upIsGood: false },
    { label: 'Warnings', value: formatNumber(summary.warnings), icon: TriangleAlert, tone: 'amber', change: c?.warnings, upIsGood: false },
    { label: 'Info', value: formatNumber(summary.info), icon: Info, tone: 'blue', change: c?.info, upIsGood: false },
    {
      label: 'Indexability Score', value: summary.indexabilityScore === null ? '—' : `${Math.round(summary.indexabilityScore)}%`,
      icon: ShieldCheck, tone: 'blue', note: 'SpocOrbit heuristic, not a Google ranking score', change: c?.indexabilityScore, upIsGood: true,
    },
  ];
  return (
    <ul className="so-onpage__metrics so-crawl__metrics so-tech__metrics" aria-label="Technical SEO statistics">
      {cards.map((card) => (
        <li key={card.label} className="so-onpage__metric">
          <div className="so-crawl__metric-main">
            <span className={`so-onpage__metric-icon so-onpage__metric-icon--${card.tone}`} aria-hidden="true"><card.icon size={22} /></span>
            <span>
              <span className="so-onpage__metric-value">{card.value}</span>
              <span className="so-onpage__metric-label">{card.label}</span>
              {card.note && <span className="so-tech__note">{card.note}</span>}
            </span>
          </div>
          <span className="so-crawl__delta-slot">{card.change !== undefined && <ChangePill percent={card.change} upIsGood={card.upIsGood ?? true} />}</span>
        </li>
      ))}
    </ul>
  );
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage
const SLICE_CLASS = { Error: 'error', Warning: 'warning', Info: 'info' } as const;

interface Props {
  summary: TechnicalSummary | null;
  loading: boolean;
  error: string | null;
  onCategory: (category: string) => void;
}

export function TechnicalAnalytics({ summary, loading, error, onCategory }: Props) {
  const bars = summary ? categoryBars(summary.categories) : [];
  const { slices, total } = summary ? severitySlices(summary) : { slices: [], total: 0 };
  let offset = 0;
  return (
    <div className="so-crawl__row so-crawl__row--three so-tech__analytics">
      <CrawlCard title="Technical Issues by Category" loading={loading} error={error}>
        {bars.length === 0 ? (
          <div className="so-empty"><div className="so-empty__title">No technical issues found</div></div>
        ) : (
          <ul className="so-tech__bars" aria-label="Technical issues by category">
            {bars.map((b) => (
              <li key={b.category}>
                <button type="button" className="so-tech__bar-btn" onClick={() => onCategory(b.category)} aria-label={`Show ${b.category} rules, ${formatNumber(b.count)} issues`}>
                  <span className="so-tech__bar-label">{b.category}</span>
                  <span className="so-tech__bar-track" aria-hidden="true"><span className="so-tech__bar-fill" style={{ width: `${b.width}%` }} /></span>
                  <span className="so-tech__bar-count">{formatNumber(b.count)}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </CrawlCard>

      <CrawlCard title="Issues by Severity" loading={loading} error={error}>
        <div className="so-tech__donut-row">
          <svg viewBox="0 0 42 42" className="so-tech__donut" role="img" aria-label={`Issues by severity: ${slices.map((s) => `${s.count} ${s.label} (${s.percent})`).join(', ')}. Total ${total}.`}>
            <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
            {total > 0 && slices.map((s) => {
              const len = (s.count / total) * 100;
              const seg = (
                <circle key={s.key} cx="21" cy="21" r={R} className={`so-tech__seg so-tech__seg--${SLICE_CLASS[s.key]}`}
                  strokeDasharray={`${len} ${100 - len}`} strokeDashoffset={25 - offset} />
              );
              offset += len;
              return seg;
            })}
            <text x="21" y="21" textAnchor="middle" className="so-tech__donut-total">{formatNumber(total)}</text>
            <text x="21" y="26" textAnchor="middle" className="so-tech__donut-sub">Total Issues</text>
          </svg>
          <ul className="so-tech__legend" aria-label="Severity breakdown">
            {slices.map((s) => (
              <li key={s.key}>
                <span className={`so-tech__dot so-tech__dot--${SLICE_CLASS[s.key]}`} aria-hidden="true" />
                <span>{s.label}</span>
                <span className="so-tech__legend-value">{formatNumber(s.count)} ({s.percent})</span>
              </li>
            ))}
          </ul>
        </div>
      </CrawlCard>

      <CrawlCard title="Indexability Summary" loading={loading} error={error}>
        {summary && summary.indexability.length === 0 ? (
          <div className="so-empty"><div className="so-empty__title">No indexability data</div></div>
        ) : (
          <table className="so-table so-tech__mini" aria-label="Indexability summary">
            <thead>
              <tr><th scope="col">Type</th><th scope="col">Pages</th><th scope="col">Percentage</th></tr>
            </thead>
            <tbody>
              {summary?.indexability.map((r) => (
                <tr key={r.type}><td>{r.type}</td><td>{formatNumber(r.pages)}</td><td>{r.percentage.toFixed(1)}%</td></tr>
              ))}
            </tbody>
          </table>
        )}
      </CrawlCard>
    </div>
  );
}
