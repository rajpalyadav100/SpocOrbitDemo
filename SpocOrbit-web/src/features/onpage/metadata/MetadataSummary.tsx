import { Braces, Check, FileText, Info, Layers, Lightbulb, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { MdSummary } from '../../../types/metadataAnalysis';
import { formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { percentText } from '../pageFacts/lib';
import { ChangePill } from '../technical/TechnicalSummary';

// DG-ON-005: summary cards and the three analytics panels. Every number is the backend's summary value; nothing is recalculated here.

interface Card {
  label: string;
  value: number;
  icon: IconComponent | 'h1';
  tone: 'blue' | 'red' | 'amber';
  /** Share of analyzed pages, shown only when the backend provides it. */
  share?: number;
  change?: number;
  upIsGood?: boolean;
}

export function MetadataStatCards({ summary, loading }: { summary: MdSummary | null; loading: boolean }) {
  if (loading || !summary) return <div className="so-skeleton" role="status" aria-label="Loading metadata statistics" />;
  const c = summary.changes;
  const k = summary.keyInsights;
  const cards: Card[] = [
    { label: 'Pages Analyzed', value: summary.totalPagesAnalyzed, icon: FileText, tone: 'blue', change: c?.pagesAnalyzed, upIsGood: true },
    { label: 'Pages with Title', value: summary.pagesWithTitle, icon: Braces, tone: 'blue', share: k.pagesWithTitlePercent },
    { label: 'Pages with Meta Description', value: summary.pagesWithMetaDescription, icon: Layers, tone: 'blue', share: k.pagesWithMetaDescriptionPercent },
    { label: 'Pages with H1', value: summary.pagesWithH1, icon: 'h1', tone: 'blue' },
    { label: 'Metadata Issues', value: summary.totalMetadataIssues, icon: TriangleAlert, tone: 'red', change: c?.metadataIssues, upIsGood: false },
    { label: 'Heading Issues', value: summary.totalHeadingIssues, icon: Info, tone: 'amber', change: c?.headingIssues, upIsGood: false },
  ];
  return (
    <ul className="so-md__metrics" aria-label="Metadata and heading statistics">
      {cards.map((card) => (
        <li key={card.label} className="so-md__card">
          <span className={`so-md__card-icon so-md__card-icon--${card.tone}`} aria-hidden="true">
            {card.icon === 'h1' ? <span className="so-md__h1">H1</span> : <card.icon size={22} />}
          </span>
          <div className="so-md__card-body">
            <span className="so-md__card-value">{formatNumber(card.value)}</span>
            <span className="so-md__card-label">{card.label}</span>
            {(card.share !== undefined || card.change !== undefined) && (
              <span className="so-md__card-pill">
                {card.share !== undefined && <span className="so-md__share">{percentText(card.share)}</span>}
                {card.change !== undefined && <ChangePill percent={card.change} upIsGood={card.upIsGood ?? true} />}
              </span>
            )}
          </div>
        </li>
      ))}
    </ul>
  );
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage

interface Insight {
  tone: 'positive' | 'warning';
  text: string;
}

/** Wording only: every figure is a backend value from `keyInsights`. */
function insightsOf(s: MdSummary): Insight[] {
  const k = s.keyInsights;
  const out: Insight[] = [
    { tone: 'positive', text: `${percentText(k.pagesWithTitlePercent)} pages have a title` },
    { tone: 'positive', text: `${percentText(k.pagesWithMetaDescriptionPercent)} pages have a meta description` },
    { tone: 'positive', text: `${percentText(k.pagesWithHeadingsPercent)} pages have headings (H1–H6)` },
  ];
  if (k.pagesMissingH1 > 0) out.push({ tone: 'warning', text: `${formatNumber(k.pagesMissingH1)} pages are missing an H1` });
  if (k.pagesWithMultipleH1 > 0) out.push({ tone: 'warning', text: `${formatNumber(k.pagesWithMultipleH1)} pages have multiple H1 tags` });
  return out;
}

interface Props {
  summary: MdSummary | null;
  loading: boolean;
  error: string | null;
  /** Opens Metadata Issues filtered to this rule code. */
  onType: (ruleCode: string) => void;
}

export function MetadataAnalytics({ summary, loading, error, onType }: Props) {
  const types = summary?.metadataIssuesByType ?? [];
  const max = Math.max(...types.map((t) => t.count), 0);
  const h = summary?.headingStructure;
  const slices = h
    ? [
        { key: 'proper', label: 'Proper (Single H1)', count: h.properSingleH1, percentage: h.properSingleH1Percent },
        { key: 'multiple', label: 'Multiple H1', count: h.multipleH1, percentage: h.multipleH1Percent },
        { key: 'missing', label: 'Missing H1', count: h.missingH1, percentage: h.missingH1Percent },
      ]
    : [];
  const insights = summary ? insightsOf(summary) : [];
  let offset = 0;
  return (
    <div className="so-crawl__row so-crawl__row--three so-tech__analytics">
      <CrawlCard title="Metadata Issues by Type" loading={loading} error={error}>
        {types.length === 0 ? (
          <div className="so-empty"><div className="so-empty__title">No metadata issues found</div></div>
        ) : (
          <ul className="so-tech__bars" aria-label="Metadata issues by type">
            {types.map((t, i) => (
              <li key={t.ruleCode}>
                <button type="button" className="so-tech__bar-btn" onClick={() => onType(t.ruleCode)} aria-label={`Show ${t.type} issues, ${formatNumber(t.count)} pages affected`}>
                  <span className="so-tech__bar-label">{t.type}</span>
                  <span className="so-tech__bar-track" aria-hidden="true">
                    <span className={`so-tech__bar-fill so-md-bar--${i % 6}`} style={{ width: `${max > 0 ? Math.max(2, Math.round((t.count / max) * 100)) : 0}%` }} />
                  </span>
                  <span className="so-tech__bar-count">{formatNumber(t.count)}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </CrawlCard>

      <CrawlCard title="Heading Structure Summary" loading={loading} error={error}>
        <div className="so-tech__donut-row">
          <svg viewBox="0 0 42 42" className="so-tech__donut" role="img"
            aria-label={`Heading structure of ${formatNumber(summary?.totalPagesAnalyzed ?? 0)} pages: ${slices.map((s) => `${s.label} ${formatNumber(s.count)} (${percentText(s.percentage)})`).join(', ')}.`}>
            <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
            {slices.map((s) => {
              const len = Math.max(0, Math.min(100, s.percentage));
              const seg = s.count > 0 && (
                <circle key={s.key} cx="21" cy="21" r={R} className={`so-tech__seg so-md-seg--${s.key}`} strokeDasharray={`${len} ${100 - len}`} strokeDashoffset={25 - offset} />
              );
              offset += len;
              return seg;
            })}
            <text x="21" y="21" textAnchor="middle" className="so-tech__donut-total">{formatNumber(summary?.totalPagesAnalyzed ?? 0)}</text>
            <text x="21" y="26" textAnchor="middle" className="so-tech__donut-sub">Pages</text>
          </svg>
          <ul className="so-tech__legend" aria-label="Heading structure breakdown">
            {slices.map((s) => (
              <li key={s.key}>
                <span className={`so-tech__dot so-md-dot--${s.key}`} aria-hidden="true" />
                <span>{s.label}</span>
                <span className="so-tech__legend-value">{formatNumber(s.count)} ({percentText(s.percentage)})</span>
              </li>
            ))}
          </ul>
        </div>
      </CrawlCard>

      <CrawlCard title="Key Insights" icon={Lightbulb} loading={loading} error={error}>
        <ul className="so-md__insights" aria-label="Key insights">
          {insights.map((s) => (
            <li key={s.text} className={`so-md__insight so-md__insight--${s.tone}`}>
              {s.tone === 'positive' ? <Check size={16} /> : <TriangleAlert size={16} />}
              <span className="visually-hidden">{s.tone === 'positive' ? 'Good: ' : 'Warning: '}</span>
              <span>{s.text}</span>
            </li>
          ))}
        </ul>
        {summary?.guidanceNote && <p className="so-text-muted so-small mt-2 mb-0">{summary.guidanceNote}</p>}
      </CrawlCard>
    </div>
  );
}
