import type { ReactNode } from 'react';
import { Card } from '../../../components/Card';
import { CircleCheck, ExternalLink, FileText, GitCompare, Info, Layers, Lightbulb, Link2, Map as MapIcon, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { SmComparison, SmSitemap, SmSummary } from '../../../types/sitemap';
import { formatDateTime, formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { Chip } from '../metadata/MdTable';
import { safeHttpUrl } from '../pageFacts/lib';
import { buildInsights, shareText, stateLabel } from './lib';

// FE-ON-008: KPI cards, the two dashboard charts, the summary panel and Key Insights. Every number is the backend's; a count the backend reports as null
// (no crawl data) is shown as unavailable, never as zero. Bar and segment lengths are drawing geometry only.

interface Kpi {
  label: string;
  value: number | null | undefined;
  /** Share of the URLs in sitemaps, calculated from two backend counts of the same audit (it is not a change since an earlier audit). */
  share?: boolean;
  /** `bad` when a higher share is worse (issues). */
  bad?: boolean;
  icon: IconComponent;
  tone: 'blue' | 'red' | 'amber' | 'green';
}

export function SitemapStatCards({ summary }: { summary: SmSummary }) {
  const cards: Kpi[] = [
    { label: 'Sitemaps Found', value: summary.sitemapCount, icon: MapIcon, tone: 'blue' },
    { label: 'Sitemap Index', value: summary.sitemapIndexCount, icon: Layers, tone: 'blue' },
    { label: 'Sitemap Files', value: summary.sitemapFileCount, icon: FileText, tone: 'blue' },
    { label: 'URLs in Sitemaps', value: summary.totalSitemapUrls, icon: Link2, tone: 'blue' },
    { label: 'Valid URLs', value: summary.validUrls, share: true, icon: CircleCheck, tone: 'green' },
    { label: 'Issues', value: summary.issueCount, share: true, bad: true, icon: TriangleAlert, tone: 'amber' },
    { label: 'Matched with Crawl', value: summary.matchedCrawlCount, share: true, icon: GitCompare, tone: 'blue' },
  ];
  return (
    <ul className="so-md__metrics so-sm__metrics" aria-label="Sitemap statistics">
      {cards.map((c) => {
        const pct = c.share ? shareText(c.value, summary.totalSitemapUrls) : null;
        return (
        <li key={c.label} className="so-md__card">
          <span className={`so-md__card-icon so-md__card-icon--${c.tone}`} aria-hidden="true"><c.icon size={22} /></span>
          <div className="so-md__card-body">
            <span className="so-md__card-value">{c.value == null ? dash(null) : formatNumber(c.value)}</span>
            <span className="so-md__card-label">{c.label}</span>
            {pct && <span className="so-md__card-pill"><span className={`so-crawl__delta so-crawl__delta--${c.bad ? 'bad' : 'good'}`}>{pct}<span className="visually-hidden"> of the URLs in sitemaps</span></span></span>}
            {c.value == null && <span className="so-text-muted so-small">Crawl data unavailable</span>}
          </div>
        </li>
        );
      })}
    </ul>
  );
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage
const INSIGHT_ICON = { success: CircleCheck, warning: TriangleAlert, info: Info } as const;
const INSIGHT_PREFIX = { success: 'Good: ', warning: 'Warning: ', info: 'Note: ' } as const;

/** The insight list, also used by the Sitemap Detail page. */
export function InsightList({ insights, title = 'Key Insights', empty }: { insights: Array<{ tone: 'success' | 'warning' | 'info'; text: string }>; title?: string; empty: string }) {
  return (
    <Card className="so-sm__insights">
      <h3 className="so-card__title"><Lightbulb size={18} /> {title}</h3>
      {insights.length === 0 ? (
        <p className="so-text-muted mb-0">{empty}</p>
      ) : (
        <ul className="so-li__insights-list so-sm__insights-list" aria-label={title}>
          {insights.map((s) => {
            const Icon = INSIGHT_ICON[s.tone];
            return (
              <li key={s.text} className={`so-li__insight so-li__insight--${s.tone}`}>
                <Icon size={22} />
                <span className="visually-hidden">{INSIGHT_PREFIX[s.tone]}</span>
                <span>{s.text}</span>
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}

/** Valid / Warning / Error are the donut's segments (they add up to the total). Not Crawled overlaps them, so it is a legend row only. */
function StatusDonut({ summary }: { summary: SmSummary }) {
  const total = summary.totalSitemapUrls;
  const segments = [
    { key: 'valid', label: 'Valid', count: summary.validUrls },
    { key: 'warning', label: 'Warnings', count: summary.warningUrls },
    { key: 'error', label: 'Errors', count: summary.errorUrls },
  ];
  const rows = [...segments, { key: 'notcrawled', label: 'Not Crawled', count: summary.sitemapOnlyCount as number }];
  let offset = 0;
  return (
    <CrawlCard title="Sitemap URL Status" loading={false} error={null}>
      {total === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No sitemap URLs to chart</div></div>
      ) : (
        <div className="so-tech__donut-row">
          <svg viewBox="0 0 42 42" className="so-tech__donut" role="img" aria-label={`Sitemap URL status: ${rows.filter((r) => r.count != null).map((r) => `${r.label} ${formatNumber(r.count)}`).join(', ')}.`}>
            <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
            {segments.map((b, i) => {
              const len = Math.max(0, Math.min(100, (b.count / total) * 100));
              const seg = b.count > 0 && <circle key={b.key} cx="21" cy="21" r={R} className={`so-tech__seg so-sm-seg--${i}`} strokeDasharray={`${len} ${100 - len}`} strokeDashoffset={25 - offset} />;
              offset += len;
              return seg;
            })}
            <text x="21" y="21" textAnchor="middle" className="so-tech__donut-total">{formatNumber(total)}</text>
            <text x="21" y="26" textAnchor="middle" className="so-tech__donut-sub">Sitemap URLs</text>
          </svg>
          <ul className="so-tech__legend" aria-label="Sitemap URL status breakdown">
            {rows.map((b, i) => (
              <li key={b.key}>
                <span className={`so-tech__dot so-sm-dot--${i}`} aria-hidden="true" />
                <span>{b.label}{b.count != null && shareText(b.count, total) ? ` (${shareText(b.count, total)})` : ''}</span>
                <span className="so-tech__legend-value">{b.count == null ? <span className="so-text-muted">Unavailable</span> : formatNumber(b.count)}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </CrawlCard>
  );
}

function ComparisonBars({ summary, comparison, loading, error }: { summary: SmSummary; comparison: SmComparison | null; loading: boolean; error: string | null }) {
  const available = comparison?.state === 'Available';
  const rows = available
    ? ([['In Both (Crawled)', comparison.matchedWithCrawl], ['In Sitemap Only', comparison.sitemapOnly], ['In Crawl Only', comparison.crawlOnly]] as const)
    : [];
  const max = Math.max(...rows.map(([, n]) => n ?? 0), 0);
  return (
    <CrawlCard title="URL Comparison (Sitemap vs Crawl)" loading={loading} error={error}>
      {comparison && !available && (
        <div className="so-empty">
          <div className="so-empty__title">{comparison.state === 'NotEvaluated' ? 'Comparison not yet processed' : 'Crawl data is not available'}</div>
          <div className="so-text-muted">{comparison.state === 'NotEvaluated' ? 'Run the analysis to compare the sitemap with the crawl.' : 'The comparison needs crawled pages in this audit.'}</div>
        </div>
      )}
      {rows.length > 0 && (
        <ul className="so-tech__bars" aria-label="Sitemap versus crawl comparison">
          {rows.map(([label, n], i) => (
            <li key={label} className="so-tech__bar-btn so-li__bar">
              <span className="so-tech__bar-label">{label}</span>
              <span className="so-tech__bar-track" aria-hidden="true">
                <span className={`so-tech__bar-fill so-sm-bar--${i}`} style={{ width: `${n != null && max > 0 ? Math.max(2, Math.round((n / max) * 100)) : 0}%` }} />
              </span>
              <span className="so-tech__bar-count">{n == null ? dash(null) : formatNumber(n)}{shareText(n, summary.totalSitemapUrls) ? ` (${shareText(n, summary.totalSitemapUrls)})` : ''}</span>
            </li>
          ))}
        </ul>
      )}
    </CrawlCard>
  );
}

function SummaryPanel({ summary, primary }: { summary: SmSummary; primary?: SmSitemap }) {
  const href = safeHttpUrl(primary?.sitemapUrl);
  const rows: Array<[string, ReactNode]> = [
    ['Primary Sitemap', href ? <a key="p" href={href} target="_blank" rel="noopener noreferrer">{primary!.sitemapUrl} <ExternalLink size={12} /><span className="visually-hidden"> (opens in a new tab)</span></a> : dash(primary?.sitemapUrl)],
    ['Sitemap Index', summary.sitemapIndexCount > 0 ? `Yes (${formatNumber(summary.sitemapIndexCount)})` : 'No'],
    ['Total Sitemap URLs', formatNumber(summary.totalSitemapUrls)],
    ['Valid / Warnings / Errors', `${formatNumber(summary.validUrls)} / ${formatNumber(summary.warningUrls)} / ${formatNumber(summary.errorUrls)}`],
    ['Last Processed', summary.lastProcessedAt ? formatDateTime(summary.lastProcessedAt) : dash(null)],
    ['Status', <Chip key="s" value={summary.processingStatus} label={stateLabel(summary.processingStatus)} />],
  ];
  return (
    <Card>
      <h3 className="so-card__title">Sitemap Summary</h3>
      <Facts rows={rows} />
    </Card>
  );
}

interface ChartsProps {
  summary: SmSummary;
  comparison: SmComparison | null;
  comparisonLoading: boolean;
  comparisonError: string | null;
}

/** The two charts, side by side under the KPI cards. */
export function SitemapCharts({ summary, comparison, comparisonLoading, comparisonError }: ChartsProps) {
  return (
    <div className="so-sm__charts">
      <StatusDonut summary={summary} />
      <ComparisonBars summary={summary} comparison={comparison} loading={comparisonLoading} error={comparisonError} />
    </div>
  );
}

/** The right-hand column of the dashboard: Sitemap Summary and Key Insights. */
export function SitemapSidePanels({ summary, comparison, primary }: { summary: SmSummary; comparison: SmComparison | null; primary?: SmSitemap }) {
  return (
    <>
      <SummaryPanel summary={summary} primary={primary} />
      <InsightList insights={buildInsights(summary, comparison)} empty="No insights are available for this audit." />
    </>
  );
}
