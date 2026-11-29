import type { CrawlPageView } from '../lib';
import { formatNumber, pagesOfLimit } from '../lib';

interface Props {
  view: CrawlPageView;
  /** Visible label and accessible name, e.g. "Pages fetched in this crawl". */
  label?: string;
}

/**
 * FE-CRAWL-LIMIT-001: one job's fetched pages against the plan's pages-per-website limit ("8 / 25 pages").
 * Values are the backend's; the bar is filled only when a limit is reported, and the text is always shown.
 */
export function PageLimitMeter({ view, label = 'Pages fetched in this crawl' }: Props) {
  const { fetched, limit, limitReached } = view;
  if (fetched === null) return null;
  const hasBar = limit !== null && limit > 0;
  const pct = hasBar ? Math.min(100, Math.round((fetched / limit) * 100)) : 0;
  return (
    <div className={`so-crawl__limit${limitReached ? ' so-crawl__limit--reached' : ''}`}>
      <div className="so-crawl__limit-text">
        <span className="so-crawl__limit-label">{label}</span>
        <strong className="so-crawl__limit-value">{pagesOfLimit(fetched, limit)}</strong>
        {limit === null && <span className="so-text-muted so-small">Plan limit not reported</span>}
      </div>
      {hasBar && (
        <div
          className="so-usage__bar"
          role="progressbar"
          aria-label={label}
          aria-valuemin={0}
          aria-valuemax={limit}
          aria-valuenow={Math.min(fetched, limit)}
          aria-valuetext={`${formatNumber(fetched)} of ${formatNumber(limit)} pages`}
        >
          <div className={`so-usage__fill${limitReached ? ' so-usage__fill--full' : ''}`} style={{ width: `${pct}%` }} />
        </div>
      )}
    </div>
  );
}
