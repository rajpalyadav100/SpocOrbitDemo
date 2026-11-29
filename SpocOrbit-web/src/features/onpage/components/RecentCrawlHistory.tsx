import { Fragment, useState } from 'react';
import { Link } from 'react-router-dom';
import { Card } from '../../../components/Card';
import { Alert } from '../../../components/Alert';
import { ArrowRight, ChevronDown, ChevronRight } from '../../../components/icons';
import type { CrawlJob } from '../../../types/crawl';
import { CRAWL_HISTORY_PATH, crawlPageView, crawlStatusLabel, formatDateTime, formatNumber, pagesOfLimit, withWebsite } from '../lib';
import { JobPostRuns } from './JobPostRuns';

interface Props {
  websiteId: string;
  jobs: CrawlJob[];
  loading: boolean;
  error: string | null;
  /** The API has no per-crawl issue counts; only the crawl the overview describes can show one. */
  issueTotal: { jobId: string; total: number } | null;
  title?: string;
  /** Show only the newest N jobs and a "View all" link (Overview). Omit to list everything (Crawl History). */
  limit?: number;
}

export function RecentCrawlHistory({ websiteId, jobs, loading, error, issueTotal, title = 'Recent Crawl History', limit }: Props) {
  const rows = limit ? jobs.slice(0, limit) : jobs;
  // FE-CRAWL-LIMIT-001: each row is its own job's figures; the column appears only when the API reports it for some job.
  const showSkipped = rows.some((j) => j.skippedByPlanLimit !== undefined);
  // GAP-08: on Crawl History (no limit) each row can be expanded to show that job's post-crawl analyses, loaded on demand.
  const showAnalyses = !limit;
  const [expanded, setExpanded] = useState<ReadonlySet<string>>(new Set());
  const toggle = (id: string) =>
    setExpanded((s) => {
      const next = new Set(s);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  const columns = 4 + (showSkipped ? 1 : 0) + (showAnalyses ? 1 : 0);
  const na = <><span aria-hidden="true">—</span><span className="visually-hidden">Not available</span></>;
  return (
    <Card>
      <div className="so-onpage__card-head">
        <h3 className="so-card__title mb-0">{title}</h3>
        {limit && <Link to={withWebsite(CRAWL_HISTORY_PATH, websiteId)} className="so-onpage__link">View all <ArrowRight size={14} /></Link>}
      </div>
      {loading ? (
        <p className="so-text-muted mb-0">Loading crawls…</p>
      ) : error ? (
        <Alert variant="error">{error}</Alert>
      ) : rows.length === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No crawls yet</div><div className="so-text-muted">Start a crawl to see its history here.</div></div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table so-onpage__table so-onpage__table--roomy" aria-label={title}>
            <thead>
              <tr>
                <th scope="col">Crawl Date &amp; Time</th>
                <th scope="col" className="so-onpage__num" title="Unique pages fetched in that crawl">Pages Fetched</th>
                {showSkipped && <th scope="col" className="so-onpage__num" title="Eligible URLs skipped because the plan's page limit was reached">Skipped (plan limit)</th>}
                <th scope="col" className="so-onpage__num">Issues Found</th>
                <th scope="col" className="so-onpage__num">Status</th>
                {showAnalyses && <th scope="col" className="so-onpage__num">Analyses</th>}
              </tr>
            </thead>
            <tbody>
              {rows.map((j) => {
                const v = crawlPageView(j);
                const open = expanded.has(j.id);
                const detailId = `so-crawl-postruns-${j.id}`;
                return (
                <Fragment key={j.id}>
                <tr>
                  <td>{formatDateTime(j.completedAt ?? j.requestedAt)}</td>
                  <td className="so-onpage__num">{v.fetched === null ? na : pagesOfLimit(v.fetched, v.limit)}</td>
                  {showSkipped && <td className="so-onpage__num">{v.skippedByLimit === null ? na : formatNumber(v.skippedByLimit)}</td>}
                  <td className="so-onpage__num">
                    {issueTotal?.jobId === j.id ? formatNumber(issueTotal.total) : <><span aria-hidden="true">—</span><span className="visually-hidden">Not available</span></>}
                  </td>
                  <td className="so-onpage__num"><span className={`so-onpage__pill so-onpage__pill--${j.status.toLowerCase()}`}>{crawlStatusLabel(j.status)}</span></td>
                  {showAnalyses && (
                    <td className="so-onpage__num">
                      <button
                        type="button"
                        className="so-onpage__link so-crawl__toggle"
                        aria-expanded={open}
                        aria-controls={open ? detailId : undefined}
                        onClick={() => toggle(j.id)}
                      >
                        {open ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                        {open ? 'Hide' : 'Show'}
                        <span className="visually-hidden"> post-crawl analyses for the crawl of {formatDateTime(j.completedAt ?? j.requestedAt)}</span>
                      </button>
                    </td>
                  )}
                </tr>
                {showAnalyses && open && (
                  <tr id={detailId} className="so-crawl__postrun-row">
                    <td colSpan={columns}>
                      <JobPostRuns websiteId={websiteId} jobId={j.id} label={`Post-crawl analyses for crawl ${formatDateTime(j.completedAt ?? j.requestedAt)}`} />
                    </td>
                  </tr>
                )}
                </Fragment>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
