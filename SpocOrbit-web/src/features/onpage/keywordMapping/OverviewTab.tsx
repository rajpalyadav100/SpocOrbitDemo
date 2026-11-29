import { Link } from 'react-router-dom';
import { Card } from '../../../components/Card';
import { FileText, KeyRound, Layers, Link2, Map as MapIcon, Pencil, Tag, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { KmDistributionItem, KmSummary } from '../../../types/keywordMapping';
import { formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { InsightList } from '../sitemap/SitemapSummary';
import { Distribution } from '../structuredData/StructuredDataSummary';
import { shareText, toInsights } from '../structuredData/lib';
import { dashboardPath, kmLabel } from './lib';

// FE-ON-010.1: the dashboard. Every number, chart bucket and insight sentence is the backend's; nothing is derived or hardcoded here.
// Segment and bar lengths are drawing geometry only.

interface Kpi {
  label: string;
  value: number;
  icon: IconComponent;
  tone: 'blue' | 'green' | 'amber';
}

export function KeywordMappingStatCards({ summary }: { summary: KmSummary }) {
  const cards: Kpi[] = [
    { label: 'Pages Analyzed', value: summary.pagesAnalyzed, icon: FileText, tone: 'blue' },
    { label: 'Pages Mapped', value: summary.pagesMapped, icon: Link2, tone: 'green' },
    { label: 'Total Keywords', value: summary.totalKeywords, icon: Tag, tone: 'blue' },
    { label: 'Primary Keywords', value: summary.primaryKeywords, icon: KeyRound, tone: 'green' },
    { label: 'Secondary Keywords', value: summary.secondaryKeywords, icon: Layers, tone: 'blue' },
    { label: 'Cannibalization Candidates', value: summary.cannibalizationCandidates, icon: TriangleAlert, tone: 'amber' },
  ];
  return (
    <ul className="so-md__metrics so-km__metric-cards" aria-label="Keyword mapping statistics">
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

/** Candidates by intent as bars. The value and share are written out, so the bar is never the only carrier of the number. */
function IntentBars({ buckets }: { buckets: KmDistributionItem[] }) {
  const total = buckets.reduce((n, b) => n + b.count, 0);
  const max = Math.max(0, ...buckets.map((b) => b.count));
  return (
    <CrawlCard title="Cannibalization by Intent (Candidates)" loading={false} error={null}>
      {total === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No candidates to chart</div></div>
      ) : (
        <ul className="so-km__bars" aria-label="Cannibalization candidates by intent">
          {buckets.map((b) => (
            <li key={b.key}>
              <span className="so-km__bar-label">{kmLabel(b.label)}</span>
              <span className="so-km__bar-track" aria-hidden="true"><span className="so-km__bar" style={{ width: `${max > 0 ? (b.count / max) * 100 : 0}%` }} /></span>
              <span className="so-km__bar-value">{formatNumber(b.count)}{shareText(b.count, total) ? ` (${shareText(b.count, total)})` : ''}</span>
            </li>
          ))}
        </ul>
      )}
    </CrawlCard>
  );
}

export function KeywordMappingOverview({ summary, websiteId, auditId }: { summary: KmSummary; websiteId: string; auditId: string }) {
  if (summary.pagesMapped === 0 && summary.cannibalizationCandidates === 0) {
    return (
      <Card>
        <div className="so-empty">
          <div className="so-empty__title">No keyword mappings yet</div>
          <div className="so-text-muted mb-2">Map primary and secondary keywords to your pages to see coverage and potential cannibalization.</div>
          <Link to={dashboardPath(websiteId, auditId, 'mapping')} className="btn so-btn so-btn-primary"><Pencil size={16} /> Map Keywords to Pages</Link>
        </div>
      </Card>
    );
  }
  return (
    <>
      <KeywordMappingStatCards summary={summary} />
      <div className="so-sm__charts">
        <Distribution title="Keyword Mapping Status (Pages)" noun="Pages" buckets={summary.mappingStatus} />
        <IntentBars buckets={summary.byIntent ?? []} />
      </div>
      <div className="so-sm__charts">
        <InsightList insights={toInsights(summary.insights)} empty="No insights are available for this audit." />
        <Card>
          <h3 className="so-card__title">Quick Actions</h3>
          <div className="so-md__quick so-km__quick">
            <Link to={dashboardPath(websiteId, auditId, 'mapping')} className="btn so-btn so-btn-primary"><Pencil size={16} /> Map Keywords to Pages</Link>
            <Link to={dashboardPath(websiteId, auditId, 'cannibalization')} className="btn so-btn"><MapIcon size={16} /> Review Cannibalization</Link>
          </div>
          <p className="so-text-muted so-small mt-2 mb-0">Cannibalization candidates are potential issues to review, not confirmed ranking penalties.</p>
        </Card>
      </div>
    </>
  );
}
