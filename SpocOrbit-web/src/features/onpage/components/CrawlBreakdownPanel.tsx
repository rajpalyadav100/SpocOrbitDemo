import { ListChecks } from '../../../components/icons';
import type { CrawlJobDetail } from '../../../types/crawl';
import { crawlBreakdownRows, crawlPageView, formatNumber, hasDetailedBreakdown, isActiveCrawl } from '../lib';
import { CrawlCard } from './CrawlCard';
import { PageLimitMeter } from './PageLimitMeter';
import { PlanLimitNotice } from './PlanLimitNotice';

interface Props {
  /** Persisted detail of the selected job (GET jobs/{id}); null when not loaded or no crawl yet. */
  detail: CrawlJobDetail | null;
  loading: boolean;
  error: string | null;
}

/**
 * FE-CRAWL-LIMIT-001: this crawl's page breakdown and plan page limit. Only metrics the API sent are listed;
 * an older response says the detailed breakdown is unavailable instead of inventing values.
 */
export function CrawlBreakdownPanel({ detail, loading, error }: Props) {
  const counts = detail?.counts ?? null;
  const view = crawlPageView(detail && counts
    ? { pagesFetched: counts.crawled, skippedByPlanLimit: counts.skippedByPlanLimit ?? counts.skippedByLimit, pageLimit: detail.pageLimit, limitReached: detail.limitReached }
    : null);
  const rows = counts ? crawlBreakdownRows(counts) : [];
  // The limit notice is a result, so it is not shown while the crawl is still queued or running.
  const finished = !!detail && !isActiveCrawl(detail.status);

  return (
    <CrawlCard
      title="Pages in this crawl"
      icon={ListChecks}
      info="Counts for the selected crawl only. Earlier crawls are listed separately in the crawl history."
      loading={loading}
      error={error}
      className="so-crawl__breakdown-card"
    >
      {!counts ? (
        <div className="so-empty"><div className="so-empty__title">No crawl results yet</div><div className="so-text-muted">Page counts appear after a crawl starts.</div></div>
      ) : counts.discovered === 0 && counts.crawled === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No pages discovered</div><div className="so-text-muted">This crawl did not find any URLs to fetch.</div></div>
      ) : (
        <>
          <PageLimitMeter view={view} />
          {finished && <PlanLimitNotice view={view} stopReason={detail?.stopReason ?? null} />}
          <dl className="so-crawl__breakdown" aria-label="Crawl page breakdown">
            {rows.map((r) => (
              <div key={r.key} className="so-crawl__breakdown-item" title={r.description}>
                <dt>{r.label}<span className="visually-hidden">: {r.description}</span></dt>
                <dd>{formatNumber(r.count)}</dd>
              </div>
            ))}
          </dl>
          {!hasDetailedBreakdown(counts) && (
            <p className="so-text-muted so-small mb-0">A detailed breakdown (unique, duplicate and plan-limit skipped URLs) is not available for this crawl.</p>
          )}
        </>
      )}
    </CrawlCard>
  );
}
