import type { CrawlCounts } from '../../../types/crawl';
import { formatNumber, percentOf, urlStatusRows } from '../lib';
import { CrawlCard } from './CrawlCard';

interface Props {
  /** Persisted counts of the latest job (GET jobs/{id}). */
  counts: CrawlCounts | null;
  loading: boolean;
  error: string | null;
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage
const GAP = 0.6;

/** URL status doughnut. Every segment has a text label, count and percentage, so colour is never the only signal. */
export function UrlStatusDonut({ counts, loading, error }: Props) {
  const total = counts?.discovered ?? 0;
  const items = counts ? urlStatusRows(counts) : [];
  let offset = 0;
  return (
    <CrawlCard title="URL Status" loading={loading} error={error}>
      {!counts || total === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No crawl results yet</div><div className="so-text-muted">URL status appears after URLs are discovered.</div></div>
      ) : (
        <div className="so-onpage__donut-wrap">
          <div className="so-onpage__donut">
            <svg viewBox="0 0 42 42" role="img" aria-label={`URL status: ${items.map((i) => `${formatNumber(i.count)} ${i.label}`).join(', ')}; ${formatNumber(total)} URLs in total`}>
              <circle className="so-onpage__ring" cx="21" cy="21" r={R} />
              {items.map((i) => {
                const len = (i.count / total) * 100;
                const shown = len > 0 ? Math.max(len - (len < 100 ? GAP : 0), 0.01) : 0;
                const el = (
                  <circle key={i.status} className={`so-onpage__seg so-crawl__seg--${i.status.toLowerCase()}`} cx="21" cy="21" r={R}
                    strokeDasharray={`${shown} ${100 - shown}`} strokeDashoffset={25 - offset} />
                );
                offset += len;
                return el;
              })}
            </svg>
            <div className="so-onpage__donut-total" aria-hidden="true"><strong>{formatNumber(total)}</strong><span>URLs</span></div>
          </div>
          <ul className="so-crawl__legend" aria-label="URL status summary">
            {items.map((i) => (
              <li key={i.status}>
                <span className="so-onpage__legend-label"><span className={`so-crawl__dot so-crawl__dot--${i.status.toLowerCase()}`} aria-hidden="true" />{i.label}</span>
                <span>{formatNumber(i.count)}</span>
                <span className="so-text-muted">({percentOf(i.count, total)})</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </CrawlCard>
  );
}
