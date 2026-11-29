import type { CrawlPostRuns } from '../../../types/crawl';
import { formatDateTime, postCrawlRunLabel } from '../lib';
import { CrawlCard } from './CrawlCard';
import { PostCrawlModuleList } from './PostCrawlModuleList';

interface Props {
  /** The latest crawl's post-crawl run; null when there is no crawl yet. */
  data: CrawlPostRuns | null;
  loading: boolean;
  error: string | null;
}

/**
 * GAP-08: what the automatic post-crawl analyses did for the latest crawl, one row per module in `POST_CRAWL` run order.
 * Every value comes from the post-runs API; a module the API does not list is shown as not selected.
 */
export function PostCrawlAnalysesPanel({ data, loading, error }: Props) {
  return (
    <CrawlCard
      title="Post-crawl analyses"
      info="Analyses that run automatically after each completed crawl. Choose them in the crawl configuration."
      loading={loading}
      error={error}
    >
      {!data || !data.runStatus || data.modules.length === 0 ? (
        <div className="so-empty">
          <div className="so-empty__title">No post-crawl analyses for this crawl</div>
          <div className="so-text-muted">They run automatically once a crawl completes.</div>
        </div>
      ) : (
        <>
          <p className="so-crawl__postrun-status" aria-live="polite">
            Status: <strong>{postCrawlRunLabel(data.runStatus)}</strong>
            {data.completedAt && <> · finished <time dateTime={data.completedAt}>{formatDateTime(data.completedAt)}</time></>}
          </p>
          <PostCrawlModuleList modules={data.modules} />
        </>
      )}
    </CrawlCard>
  );
}
