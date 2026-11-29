import { useEffect } from 'react';
import { Alert } from '../../../components/Alert';
import { useCrawlPostRuns } from '../hooks';
import { formatDateTime, isActivePostCrawlRun, postCrawlRunLabel } from '../lib';
import { PostCrawlModuleList } from './PostCrawlModuleList';

const POLL_MS = 8000;

interface Props {
  websiteId: string;
  jobId: string;
  /** Accessible name of the module list (unique per page when several jobs are open). */
  label?: string;
}

/**
 * GAP-08: compact post-crawl results of one crawl job (Overview strip, expanded Crawl History row). It loads only while mounted
 * and polls silently until the run reaches a final status; unmounting stops the polling.
 */
export function JobPostRuns({ websiteId, jobId, label }: Props) {
  const { data, loading, error, reload } = useCrawlPostRuns(websiteId, jobId);
  const active = isActivePostCrawlRun(data?.runStatus);

  useEffect(() => {
    if (!active) return;
    const poll = setInterval(() => reload(true), POLL_MS);
    return () => clearInterval(poll);
  }, [active, reload]);

  if (loading && !data) return <p className="so-text-muted mb-0">Loading analyses…</p>;
  if (error) return <Alert variant="error">{error}</Alert>;
  if (!data || !data.runStatus || data.modules.length === 0) {
    return <p className="so-text-muted mb-0">No post-crawl analyses for this crawl.</p>;
  }

  return (
    <div className="so-crawl__postrun-strip">
      <p className="so-crawl__postrun-status" aria-live="polite">
        Status: <strong>{postCrawlRunLabel(data.runStatus)}</strong>
        {data.completedAt && <> · finished <time dateTime={data.completedAt}>{formatDateTime(data.completedAt)}</time></>}
      </p>
      <PostCrawlModuleList modules={data.modules} compact label={label} />
    </div>
  );
}
