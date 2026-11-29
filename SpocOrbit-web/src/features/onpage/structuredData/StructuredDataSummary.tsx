import type { ReactNode } from 'react';
import { Card } from '../../../components/Card';
import { Braces, CircleCheck, CircleX, FileText, Layers, Link2, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { SdDistributionItem, SdSummary } from '../../../types/structuredData';
import { formatDateTime, formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { Chip } from '../metadata/MdTable';
import { InsightList } from '../sitemap/SitemapSummary';
import { sdLabel, shareText, toInsights } from './lib';

// FE-ON-009: KPI cards, the distributions, the summary panel and Key Insights. Every number and insight sentence is the backend's;
// nothing is derived from page data here. Segment lengths are drawing geometry only.

interface Kpi {
  label: string;
  value: number;
  icon: IconComponent;
  tone: 'blue' | 'red' | 'amber' | 'green';
}

export function StructuredDataStatCards({ summary }: { summary: SdSummary }) {
  const cards: Kpi[] = [
    { label: 'Pages Analyzed', value: summary.pagesAnalyzed, icon: FileText, tone: 'blue' },
    { label: 'Pages with Structured Data', value: summary.pagesWithStructuredData, icon: Link2, tone: 'blue' },
    { label: 'Total Entities', value: summary.totalEntities, icon: Braces, tone: 'blue' },
    { label: 'Valid Entities', value: summary.validEntities, icon: CircleCheck, tone: 'green' },
    { label: 'Invalid Entities', value: summary.invalidEntities, icon: CircleX, tone: 'red' },
    { label: 'Warning Entities', value: summary.warningEntities, icon: TriangleAlert, tone: 'amber' },
    { label: 'Schema Types', value: (summary.schemaTypes ?? []).length, icon: Layers, tone: 'blue' },
  ];
  return (
    <ul className="so-md__metrics so-sm__metrics" aria-label="Structured data statistics">
      {cards.map((c) => (
        <li key={c.label} className="so-md__card">
          <span className={`so-md__card-icon so-md__card-icon--${c.tone}`} aria-hidden="true"><c.icon size={22} /></span>
          <div className="so-md__card-body">
            <span className="so-md__card-value">{formatNumber(c.value)}</span>
            <span className="so-md__card-label">{c.label}</span>
          </div>
        </li>
      ))}
    </ul>
  );
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage

/** One distribution. The buckets and counts are the backend's; the centre shows their sum. */
export function Distribution({ title, noun, buckets }: { title: string; noun: string; buckets: SdDistributionItem[] | undefined }) {
  const list = buckets ?? [];
  const total = list.reduce((n, b) => n + b.count, 0);
  let offset = 0;
  return (
    <CrawlCard title={title} loading={false} error={null}>
      {total === 0 ? (
        <div className="so-empty"><div className="so-empty__title">Nothing to chart</div></div>
      ) : (
        <div className="so-tech__donut-row">
          <svg viewBox="0 0 42 42" className="so-tech__donut" role="img" aria-label={`${title}: ${list.map((b) => `${sdLabel(b.label)} ${formatNumber(b.count)}`).join(', ')}.`}>
            <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
            {list.map((b, i) => {
              const len = Math.max(0, Math.min(100, (b.count / total) * 100));
              const seg = b.count > 0 && <circle key={b.key} cx="21" cy="21" r={R} className={`so-tech__seg so-sd-seg--${i % 6}`} strokeDasharray={`${len} ${100 - len}`} strokeDashoffset={25 - offset} />;
              offset += len;
              return seg;
            })}
            <text x="21" y="21" textAnchor="middle" className="so-tech__donut-total">{formatNumber(total)}</text>
            <text x="21" y="26" textAnchor="middle" className="so-tech__donut-sub">{noun}</text>
          </svg>
          <ul className="so-tech__legend" aria-label={`${title} breakdown`}>
            {list.map((b, i) => (
              <li key={b.key}>
                <span className={`so-tech__dot so-sd-dot--${i % 6}`} aria-hidden="true" />
                <span>{sdLabel(b.label)}{shareText(b.count, total) ? ` (${shareText(b.count, total)})` : ''}</span>
                <span className="so-tech__legend-value">{formatNumber(b.count)}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </CrawlCard>
  );
}

/** The distributions, in a responsive grid under the KPI cards. Pages with/without come from two backend counts. */
export function StructuredDataCharts({ summary }: { summary: SdSummary }) {
  const presence: SdDistributionItem[] = [
    { key: 'with', label: 'With structured data', count: summary.pagesWithStructuredData },
    { key: 'without', label: 'Without structured data', count: summary.pagesWithoutStructuredData },
  ];
  const sources: SdDistributionItem[] = (summary.sources ?? []).map((s) => ({ key: `${s.source}|${s.version}`, label: `${s.source} ${s.version}`.trim(), count: s.entities }));
  return (
    <div className="so-sm__charts">
      <Distribution title="Validation Status" noun="Entities" buckets={summary.validation} />
      <Distribution title="Schema Types" noun="Entities" buckets={summary.schemaTypes} />
      <Distribution title="Validation Sources" noun="Entities" buckets={sources} />
      <Distribution title="Pages With and Without Structured Data" noun="Pages" buckets={presence} />
    </div>
  );
}

/** The right-hand column: the run summary (with the validator version), the backend disclaimer and the backend's Key Insights. */
export function StructuredDataSidePanels({ summary }: { summary: SdSummary }) {
  const rows: Array<[string, ReactNode]> = [
    ['Status', <Chip key="s" value={summary.status} label={sdLabel(summary.status)} />],
    ['Last Processed', summary.evaluatedAt ? formatDateTime(summary.evaluatedAt) : dash(null)],
    ['Validator Version', dash(summary.validatorVersion)],
    ['Rule Set Version', dash(summary.ruleSetVersion)],
    ['Issues', formatNumber(summary.totalIssues)],
  ];
  return (
    <>
      <Card>
        <h3 className="so-card__title">Structured Data Summary</h3>
        <Facts rows={rows} />
        {summary.disclaimer && <p className="so-text-muted so-small mt-2 mb-0">{summary.disclaimer}</p>}
      </Card>
      <InsightList insights={toInsights(summary.insights)} empty="No insights are available for this audit." />
    </>
  );
}
