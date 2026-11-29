import { Link } from 'react-router-dom';
import { ArrowRight } from '../../../components/icons';
import type { CrawlHistoryItem } from '../../../types/crawl';
import { CRAWL_HISTORY_PATH, crawlPageView, crawlStatusLabel, formatDateTime, formatNumber, pagesOfLimit, withWebsite } from '../lib';
import { CrawlCard } from './CrawlCard';

interface Props {
  websiteId: string;
  items: CrawlHistoryItem[];
  loading: boolean;
  error: string | null;
}

/** Persisted crawl jobs from the paged history API, newest first. Rows are not links: no audit detail route exists yet. */
export function RecentAuditRuns({ websiteId, items, loading, error }: Props) {
  return (
    <CrawlCard
      title="Recent Audit Runs"
      loading={loading}
      error={error}
      action={<Link to={withWebsite(CRAWL_HISTORY_PATH, websiteId)} className="so-onpage__link">View all <ArrowRight size={14} /></Link>}
    >
      {items.length === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No crawl history yet</div><div className="so-text-muted">Start your first audit to discover website URLs and identify issues.</div></div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table so-onpage__table so-onpage__table--roomy" aria-label="Recent audit runs">
            <thead>
              <tr>
                <th scope="col">Audit ID</th>
                <th scope="col">Started At</th>
                <th scope="col">Completed At</th>
                <th scope="col" className="so-onpage__num">Pages Discovered</th>
                <th scope="col" className="so-onpage__num" title="Unique pages fetched in that audit">Pages Fetched</th>
                <th scope="col" className="so-onpage__num">Issues</th>
                <th scope="col" className="so-onpage__num">Status</th>
              </tr>
            </thead>
            <tbody>
              {items.map((j) => (
                <tr key={j.jobId}>
                  <td title={j.jobId} className="so-crawl__audit-id">{j.auditCode ?? j.jobId.slice(0, 8).toUpperCase()}</td>
                  <td>{formatDateTime(j.startedAt ?? j.requestedAt)}</td>
                  <td>{j.completedAt ? formatDateTime(j.completedAt) : <><span aria-hidden="true">—</span><span className="visually-hidden">Not completed</span></>}</td>
                  <td className="so-onpage__num">{formatNumber(j.pagesDiscovered)}</td>
                  {/* FE-CRAWL-LIMIT-001: each run's own figure */}
                  <td className="so-onpage__num">{pagesOfLimit(crawlPageView(j).fetched ?? j.pagesCrawled, j.pageLimit ?? null)}</td>
                  <td className="so-onpage__num">{formatNumber(j.issuesFound)}</td>
                  <td className="so-onpage__num"><span className={`so-onpage__pill so-onpage__pill--${j.status.toLowerCase()}`}>{crawlStatusLabel(j.status)}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </CrawlCard>
  );
}
