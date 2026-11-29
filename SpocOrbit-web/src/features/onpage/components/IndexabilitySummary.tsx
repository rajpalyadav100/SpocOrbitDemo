import { CircleCheck, CircleMinus, CircleX, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { CrawlIndexabilityCount } from '../../../types/crawl';
import { formatNumber, percentOf } from '../lib';
import { CrawlCard } from './CrawlCard';

const ICONS: Record<CrawlIndexabilityCount['category'], { icon: IconComponent; tone: string }> = {
  Indexable: { icon: CircleCheck, tone: 'ok' },
  Noindex: { icon: CircleX, tone: 'bad' },
  Nofollow: { icon: TriangleAlert, tone: 'warn' },
  Other: { icon: CircleMinus, tone: 'muted' },
};

interface Props {
  /**
   * Design gap 1: from the Technical SEO evaluation of the newest completed audit (`crawlIndexability`). null = that audit has no completed
   * technical evaluation yet. Never inferred from HTTP status.
   */
  items: CrawlIndexabilityCount[] | null;
  loading?: boolean;
  error?: string | null;
  /** Shown under the list when the figures come from an earlier audit than the one running now. */
  note?: string | null;
}

/** Indexability of the crawled pages, as classified by the Technical SEO rule engine. */
export function IndexabilitySummary({ items, loading = false, error = null, note = null }: Props) {
  const total = items ? items.reduce((n, i) => n + i.count, 0) : 0;
  return (
    <CrawlCard title="Indexability Summary" info="How search engines may treat each crawled page, from the Technical SEO evaluation of the latest completed audit." loading={loading} error={error}>
      {!items ? (
        <div className="so-empty"><div className="so-empty__title">Not available yet</div><div className="so-text-muted">Indexability appears once a completed audit has been evaluated by Technical SEO &amp; Indexability.</div></div>
      ) : (
        <ul className="so-crawl__legend" aria-label="Indexability summary">
          {items.map((i) => (
            <li key={i.category} title={i.description}>
              <span className="so-onpage__legend-label"><span className={`so-crawl__idx so-crawl__idx--${ICONS[i.category].tone}`} aria-hidden="true">{(() => { const Icon = ICONS[i.category].icon; return <Icon size={18} />; })()}</span>{i.category}<span className="visually-hidden">. {i.description}</span></span>
              <span>{formatNumber(i.count)}</span>
              <span className="so-text-muted">({percentOf(i.count, total)})</span>
            </li>
          ))}
        </ul>
      )}
      {items && note && <p className="so-text-muted so-small mt-2 mb-0">{note}</p>}
    </CrawlCard>
  );
}
