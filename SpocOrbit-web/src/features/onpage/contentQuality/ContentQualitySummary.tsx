import { Braces, Check, FileText, Gauge, Info, Layers, Lightbulb, Ruler, SearchCheck, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { CqKpi, CqSummary } from '../../../types/contentQuality';
import { formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { percentText } from '../pageFacts/lib';
import { ChangePill } from '../technical/TechnicalSummary';
import { spaced } from './lib';

// DG-ON-006: KPI cards and the three analytics panels. Every number and sentence is the backend's; nothing is recalculated here.

interface Card {
  label: string;
  kpi: CqKpi;
  icon: IconComponent;
  tone: 'blue' | 'red' | 'amber';
  /** The change is good when it goes up (pages, content) or when it goes down (similarity, thin content). */
  upIsGood: boolean;
  /** The value is itself a percentage. */
  percentValue?: boolean;
}

export function ContentQualityStatCards({ summary }: { summary: CqSummary }) {
  const k = summary.kpis;
  const cards: Card[] = [
    { label: 'Pages Analyzed', kpi: k.pagesAnalyzed, icon: FileText, tone: 'blue', upIsGood: true },
    { label: 'Pages with Main Content', kpi: k.pagesWithMainContent, icon: Braces, tone: 'blue', upIsGood: true },
    { label: 'Similarity Candidates', kpi: k.similarityCandidates, icon: Layers, tone: 'amber', upIsGood: false },
    { label: 'Thin Content Pages', kpi: k.thinContentPages, icon: Ruler, tone: 'red', upIsGood: false },
    { label: 'Pages with Target Context', kpi: k.pagesWithTargetContext, icon: SearchCheck, tone: 'blue', upIsGood: true },
    { label: 'Content Quality Score', kpi: k.contentQualityScore, icon: Gauge, tone: 'amber', upIsGood: true, percentValue: true },
  ];
  return (
    <ul className="so-md__metrics" aria-label="Content quality statistics">
      {cards.map((c) => (
        <li key={c.label} className="so-md__card">
          <span className={`so-md__card-icon so-md__card-icon--${c.tone}`} aria-hidden="true"><c.icon size={22} /></span>
          <div className="so-md__card-body">
            <span className="so-md__card-value">{c.percentValue ? percentText(c.kpi.value ?? 0) : formatNumber(c.kpi.value ?? 0)}</span>
            <span className="so-md__card-label">{c.label}</span>
            {/* The backend omits unknown values, so "missing" and null are both "not supplied". */}
            {(c.kpi.percent != null || c.kpi.change != null) && (
              <span className="so-md__card-pill">
                {c.kpi.percent != null && <span className="so-md__share">{percentText(c.kpi.percent)}</span>}
                {c.kpi.change != null && <ChangePill percent={c.kpi.change} upIsGood={c.upIsGood} />}
              </span>
            )}
          </div>
        </li>
      ))}
    </ul>
  );
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage
const INSIGHT_ICON = { success: Check, warning: TriangleAlert, info: Info } as const;
const INSIGHT_PREFIX = { success: 'Good: ', warning: 'Warning: ', info: 'Note: ' } as const;

interface Props {
  summary: CqSummary;
  /** Opens the Issues tab filtered to this category. */
  onCategory: (category: string) => void;
}

export function ContentQualityAnalytics({ summary, onCategory }: Props) {
  const cats = summary.categories;
  const max = Math.max(...cats.map((c) => c.count), 0);
  const total = summary.kpis.pagesAnalyzed.value ?? 0;
  let offset = 0;
  return (
    <div className="so-crawl__row so-crawl__row--three so-tech__analytics">
      <CrawlCard title="Content Issues by Category" loading={false} error={null}>
        {cats.length === 0 ? (
          <div className="so-empty"><div className="so-empty__title">No content issues found</div></div>
        ) : (
          <ul className="so-tech__bars" aria-label="Content issues by category">
            {cats.map((c, i) => (
              <li key={c.category}>
                <button type="button" className="so-tech__bar-btn" onClick={() => onCategory(c.category)} aria-label={`Show ${c.label} issues, ${formatNumber(c.count)}`}>
                  <span className="so-tech__bar-label">{c.label}</span>
                  <span className="so-tech__bar-track" aria-hidden="true">
                    <span className={`so-tech__bar-fill so-md-bar--${i % 6}`} style={{ width: `${max > 0 ? Math.max(2, Math.round((c.count / max) * 100)) : 0}%` }} />
                  </span>
                  <span className="so-tech__bar-count">{formatNumber(c.count)}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </CrawlCard>

      <CrawlCard title="Content Quality Distribution" loading={false} error={null}>
        <div className="so-tech__donut-row">
          <svg viewBox="0 0 42 42" className="so-tech__donut" role="img"
            aria-label={`Content quality of ${formatNumber(total)} pages: ${summary.distribution.map((d) => `${spaced(d.quality)} ${formatNumber(d.pages)} (${percentText(d.percentage ?? 0)})`).join(', ')}.`}>
            <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
            {summary.distribution.map((d) => {
              const len = Math.max(0, Math.min(100, d.percentage ?? 0));
              const seg = d.pages > 0 && (
                <circle key={d.quality} cx="21" cy="21" r={R} className={`so-tech__seg so-cq-seg--${d.quality.toLowerCase()}`} strokeDasharray={`${len} ${100 - len}`} strokeDashoffset={25 - offset} />
              );
              offset += len;
              return seg;
            })}
            <text x="21" y="21" textAnchor="middle" className="so-tech__donut-total">{formatNumber(total)}</text>
            <text x="21" y="26" textAnchor="middle" className="so-tech__donut-sub">Pages</text>
          </svg>
          <ul className="so-tech__legend" aria-label="Content quality breakdown">
            {summary.distribution.map((d) => (
              <li key={d.quality}>
                <span className={`so-tech__dot so-cq-dot--${d.quality.toLowerCase()}`} aria-hidden="true" />
                <span>{spaced(d.quality)}</span>
                <span className="so-tech__legend-value">{formatNumber(d.pages)} ({percentText(d.percentage ?? 0)})</span>
              </li>
            ))}
          </ul>
        </div>
      </CrawlCard>

      <CrawlCard title="Key Insights" icon={Lightbulb} loading={false} error={null}>
        {summary.insights.length === 0 ? (
          <p className="so-text-muted mb-0">No insights are available for this audit.</p>
        ) : (
          <ul className="so-md__insights" aria-label="Key insights">
            {summary.insights.map((s) => {
              const Icon = INSIGHT_ICON[s.tone];
              return (
                <li key={s.text} className={`so-md__insight so-md__insight--${s.tone}`}>
                  <Icon size={16} />
                  <span className="visually-hidden">{INSIGHT_PREFIX[s.tone]}</span>
                  <span>{s.text}</span>
                </li>
              );
            })}
          </ul>
        )}
        {summary.relevanceStatus === 'Unavailable' && <p className="so-text-muted so-small mt-2 mb-0">Target context is not mapped yet, so relevance rules produced no results.</p>}
        {summary.guidanceNote && <p className="so-text-muted so-small mt-2 mb-0">{summary.guidanceNote}</p>}
      </CrawlCard>
    </div>
  );
}
