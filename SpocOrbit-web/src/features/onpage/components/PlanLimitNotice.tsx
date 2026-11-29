import { Link } from 'react-router-dom';
import type { CrawlStopReason } from '../../../types/crawl';
import type { CrawlPageView } from '../lib';
import { formatNumber } from '../lib';

interface Props {
  view: CrawlPageView;
  /** DG-CRAWL-XXX: which cap stopped the crawl; null/absent for older crawls (treated as the plan limit, as before). */
  stopReason?: CrawlStopReason | null;
}

/**
 * FE-CRAWL-LIMIT-001: shown only when the backend reports the crawl's page limit was reached for this crawl.
 * DG-CRAWL-XXX: a cap from the website's crawl settings (below the plan allowance) is never described as the plan's limit,
 * and does not point to Billing. The skipped count appears only when the API sends it. The link never starts a purchase.
 */
export function PlanLimitNotice({ view, stopReason = null }: Props) {
  if (!view.limitReached) return null;
  const skipped = view.skippedByLimit;
  const skippedText = (reason: string) =>
    skipped !== null ? ` ${formatNumber(skipped)} eligible URL${skipped === 1 ? ' was' : 's were'} skipped due to the ${reason}.` : '';

  if (stopReason === 'ConfiguredLimitReached') {
    const limitText = view.limit !== null ? ` of ${formatNumber(view.limit)} pages` : '';
    return (
      <div className="so-crawl__limit-notice" role="note">
        <span>
          This crawl&apos;s page limit{limitText} from the crawl settings was reached, so the remaining eligible URLs were not fetched.
          Raise the page limit in the crawl settings to fetch more pages in the next crawl.
          {skippedText('crawl settings limit')}
        </span>
      </div>
    );
  }

  const limitText = view.limit !== null ? ` of ${formatNumber(view.limit)} pages per website` : ' for pages per website';
  return (
    <div className="so-crawl__limit-notice" role="note">
      <span>
        Your plan&apos;s limit{limitText} was reached, so the remaining eligible URLs were not fetched in this crawl.
        {skippedText('plan limit')}
      </span>{' '}
      <Link to="/billing">View plans</Link>
    </div>
  );
}
