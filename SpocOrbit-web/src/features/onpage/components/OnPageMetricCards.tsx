import { CircleX, FileText, Info, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { SeoOverviewSummary } from '../../../types/seo';
import { crawlPageView, formatNumber } from '../lib';

interface Props {
  summary: SeoOverviewSummary | null;
  loading: boolean;
}

/** Four headline figures. "—" means no completed crawl yet; a real zero from the API shows as 0. */
export function OnPageMetricCards({ summary, loading }: Props) {
  if (loading) return <div className="so-skeleton" role="status" aria-label="Loading crawl metrics" />;
  const v = (n: number | undefined) => (summary && n !== undefined ? formatNumber(n) : '—');
  // FE-CRAWL-LIMIT-001: the latest completed crawl's own fetched count, with the plan limit when the API reports one.
  const pageView = crawlPageView(summary);
  const fetchedValue = summary && pageView.fetched !== null
    ? pageView.limit !== null ? `${formatNumber(pageView.fetched)} / ${formatNumber(pageView.limit)}` : formatNumber(pageView.fetched)
    : '—';
  const cards: Array<{ label: string; value: string; icon: IconComponent; tone: string }> = [
    { label: 'Pages fetched (latest completed crawl)', value: fetchedValue, icon: FileText, tone: 'blue' },
    { label: 'Errors', value: v(summary?.errors), icon: CircleX, tone: 'red' },
    { label: 'Warnings', value: v(summary?.warnings), icon: TriangleAlert, tone: 'amber' },
    { label: 'Info', value: v(summary?.info), icon: Info, tone: 'blue' },
  ];
  return (
    <ul className="so-onpage__metrics" aria-label="Crawl summary">
      {cards.map((c) => (
        <li key={c.label} className="so-onpage__metric">
          <span className={`so-onpage__metric-icon so-onpage__metric-icon--${c.tone}`} aria-hidden="true"><c.icon size={22} /></span>
          <span>
            <span className="so-onpage__metric-value">{c.value}</span>
            <span className="so-onpage__metric-label">{c.label}</span>
          </span>
        </li>
      ))}
    </ul>
  );
}
