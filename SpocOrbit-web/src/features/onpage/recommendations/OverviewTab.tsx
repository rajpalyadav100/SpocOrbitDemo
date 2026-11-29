import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Check, Eye, Layers, Lightbulb, TriangleAlert, X, type IconComponent } from '../../../components/icons';
import { getRecommendationsOverview } from '../../../api/recommendationsApi';
import type { RecDistributionItem, RecOverview } from '../../../types/recommendations';
import { formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { useRequest } from '../pageFacts/hooks';
import { InsightList } from '../sitemap/SitemapSummary';
import { Distribution } from '../structuredData/StructuredDataSummary';
import { insightTone, shareText } from '../structuredData/lib';
import { AiUsageSummary } from './AiUsageSummary';
import { recLabel, recNewPath } from './lib';

// FE-ON-011.1: the dashboard. Every number, bucket, insight and the AI usage come from the overview API; nothing is derived here.

interface Kpi {
  label: string;
  value: number;
  icon: IconComponent;
  tone: 'blue' | 'green' | 'amber';
}

function StatCards({ o }: { o: RecOverview }) {
  const cards: Kpi[] = [
    { label: 'Total Recommendations', value: o.total, icon: Lightbulb, tone: 'blue' },
    { label: 'Approved', value: o.approved, icon: Check, tone: 'green' },
    { label: 'In Review', value: o.inReview, icon: Eye, tone: 'blue' },
    { label: 'Pending', value: o.pending, icon: TriangleAlert, tone: 'amber' },
    { label: 'Dismissed', value: o.dismissed, icon: X, tone: 'blue' },
  ];
  return (
    <ul className="so-md__metrics so-km__metric-cards" aria-label="Recommendation statistics">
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

/** Priority as bars. The value and share are written out, so the bar is never the only carrier of the number. */
function PriorityBars({ buckets }: { buckets: RecDistributionItem[] }) {
  const total = buckets.reduce((n, b) => n + b.count, 0);
  const max = Math.max(0, ...buckets.map((b) => b.count));
  return (
    <CrawlCard title="By Priority" loading={false} error={null}>
      {total === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No priorities to chart</div></div>
      ) : (
        <ul className="so-km__bars" aria-label="Recommendations by priority">
          {buckets.map((b) => (
            <li key={b.key}>
              <span className="so-km__bar-label">{recLabel(b.label)}</span>
              <span className="so-km__bar-track" aria-hidden="true"><span className="so-km__bar" style={{ width: `${max > 0 ? (b.count / max) * 100 : 0}%` }} /></span>
              <span className="so-km__bar-value">{formatNumber(b.count)}{shareText(b.count, total) ? ` (${shareText(b.count, total)})` : ''}</span>
            </li>
          ))}
        </ul>
      )}
    </CrawlCard>
  );
}

interface Props {
  websiteId: string;
  auditId?: string;
  /** Bumped after a change elsewhere so the numbers are read again. */
  version: number;
  onOpenUsage: () => void;
  onGenerate: () => void;
}

export function OverviewTab({ websiteId, auditId, version, onOpenUsage, onGenerate }: Props) {
  const req = useRequest(`overview|${websiteId}|${auditId ?? ''}|${version}`, (signal) => getRecommendationsOverview(websiteId, auditId, signal));
  const o = req.data;

  if (req.loading && !o) return <div className="so-skeleton" role="status" aria-label="Loading recommendations overview" />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!o) return null;

  if (o.total === 0) {
    return (
      <Card>
        <div className="so-empty">
          <div className="so-empty__title">No recommendations generated</div>
          <div className="so-text-muted mb-2">Generate rule-based recommendations from the selected audit, or create one yourself.</div>
          <div className="so-rec__empty-actions">
            {o.canGenerate && auditId && <Button type="button" variant="primary" onClick={onGenerate}>Generate Recommendations</Button>}
            {o.canCreate && <Link to={recNewPath(websiteId, auditId)} className="btn so-btn">Create Recommendation</Link>}
          </div>
        </div>
      </Card>
    );
  }

  const types = o.byType.map((b) => ({ ...b, label: recLabel(b.label) }));
  return (
    <>
      <StatCards o={o} />
      <div className="so-sm__charts">
        <Distribution title="Recommendations by Type" noun="Total" buckets={types} />
        <PriorityBars buckets={o.byPriority} />
      </div>
      <div className="so-sm__charts">
        <InsightList insights={o.insights.map((i) => ({ tone: insightTone(i.severity), text: i.text }))} empty="No insights are available for this audit." />
        <AiUsageSummary usage={o.aiUsage} onViewDetails={onOpenUsage} />
      </div>
      <p className="so-text-muted so-small"><Layers size={14} aria-hidden="true" /> Recommendations are suggestions. Approving one does not change your live website.</p>
    </>
  );
}
