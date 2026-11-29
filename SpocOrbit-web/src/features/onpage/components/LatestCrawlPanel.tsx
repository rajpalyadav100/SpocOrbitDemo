import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { ArrowRight, Ban, Check, CircleX, Info } from '../../../components/icons';
import type { CrawlJob } from '../../../types/crawl';
import { CRAWL_HISTORY_PATH, crawlPageView, formatDateTimeLong, formatNumber, pagesOfLimit, withWebsite } from '../lib';
import { PlanLimitNotice } from './PlanLimitNotice';

interface Props {
  websiteId: string;
  job: CrawlJob | null;
  loading: boolean;
  error: string | null;
  /** Total issues from the overview; only meaningful when it belongs to `job`. */
  totalIssues: number | null;
}

const pages = (n: number) => `${formatNumber(n)} page${n === 1 ? '' : 's'}`;

/** Latest crawl state banner. The text sits in a polite live region so status changes are announced. */
export function LatestCrawlPanel({ websiteId, job, loading, error, totalIssues }: Props) {
  if (loading) return <div className="so-skeleton" role="status" aria-label="Loading crawl status" />;
  if (error) return <Alert variant="error">{error}</Alert>;

  // FE-CRAWL-LIMIT-001: this job's own fetched count and plan limit (never a total across crawls).
  const view = crawlPageView(job);
  const fetched = view.fetched ?? 0;
  let tone = 'info';
  let icon: ReactNode = <Info size={15} />;
  let title = 'No previous crawl';
  let sub = 'No crawl has been completed for this website. Start one to see SEO results.';

  if (job?.status === 'Pending') {
    tone = 'active'; icon = <span className="so-spinner" />;
    title = 'Crawl queued';
    sub = 'Waiting for a crawl worker to pick this up…';
  } else if (job?.status === 'Running') {
    tone = 'active'; icon = <span className="so-spinner" />;
    title = 'Crawl running';
    sub = `${pages(fetched)} fetched so far`;
  } else if (job?.status === 'Completed') {
    tone = 'ok'; icon = <Check size={15} strokeWidth={3} />;
    title = 'Last crawl completed';
    sub = [formatDateTimeLong(job.completedAt), `Pages fetched in this crawl: ${pagesOfLimit(fetched, view.limit)}`, totalIssues !== null ? `${formatNumber(totalIssues)} issues found` : null]
      .filter(Boolean).join(' • ');
  } else if (job?.status === 'Failed') {
    tone = 'bad'; icon = <CircleX size={15} strokeWidth={3} />;
    title = 'Last crawl failed';
    sub = job.error ?? `Requested ${formatDateTimeLong(job.requestedAt)}`;
  } else if (job?.status === 'Cancelled') {
    tone = 'muted'; icon = <Ban size={15} />;
    title = 'Last crawl cancelled';
    sub = `Requested ${formatDateTimeLong(job.requestedAt)}`;
  }

  const finished = job?.status === 'Completed' || job?.status === 'Cancelled';

  return (
    <>
    <div className="so-onpage__banner">
      <div className="so-onpage__banner-main" role="status" aria-live="polite">
        <span className={`so-onpage__banner-icon so-onpage__banner-icon--${tone}`} aria-hidden="true">{icon}</span>
        <span>
          <strong className="so-onpage__banner-title">{title}</strong>
          <span className="so-onpage__banner-sub">{sub}</span>
        </span>
      </div>
      <Link to={withWebsite(CRAWL_HISTORY_PATH, websiteId)} className="so-onpage__link">
        View Crawl History <ArrowRight size={15} />
      </Link>
    </div>
    {finished && <PlanLimitNotice view={view} />}
    </>
  );
}
