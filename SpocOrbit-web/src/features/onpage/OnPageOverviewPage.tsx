import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { ArrowRight, CalendarClock, Play, RefreshCw } from '../../components/icons';
import { getCrawlStatus, listCrawlJobs, startCrawl } from '../../api/crawlApi';
import { getSeoOverview } from '../../api/seoApi';
import { newIdempotencyKey } from '../verification/lib';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, crawlErrorMessage, formatDateTime, isActiveCrawl, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { LatestCrawlPanel } from './components/LatestCrawlPanel';
import { StartCrawlDialog } from './components/StartCrawlDialog';
import { OnPageMetricCards } from './components/OnPageMetricCards';
import { TopSeoIssuesTable } from './components/TopSeoIssuesTable';
import { IssuesBySeverityChart } from './components/IssuesBySeverityChart';
import { TopAffectedPages } from './components/TopAffectedPages';
import { RecentCrawlHistory } from './components/RecentCrawlHistory';
import { RecentIssues } from './components/RecentIssues';
import { CrawlCard } from './components/CrawlCard';
import { JobPostRuns } from './components/JobPostRuns';

const POLL_MS = 8000;

/** DG-ON-001-FE: On-Page SEO Overview. */
export function OnPageOverviewPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;

  const overview = useWebsiteData(websiteId, getSeoOverview);
  const crawl = useWebsiteData(websiteId, getCrawlStatus);
  const jobs = useWebsiteData(websiteId, listCrawlJobs);

  const [dialogOpen, setDialogOpen] = useState(false);
  const [starting, setStarting] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  // One key per start attempt: a retry after a failure reuses it so the server can de-duplicate.
  const keyRef = useRef<string | null>(null);

  const latestJob = crawl.data?.latestJob ?? null;
  const active = isActiveCrawl(latestJob?.status);

  useEffect(() => {
    setNotice(null);
    setActionError(null);
  }, [websiteId]);

  // Poll the crawl status only while a crawl is queued or running.
  const reloadCrawl = crawl.reload;
  useEffect(() => {
    if (!active) return;
    const t = setInterval(() => reloadCrawl(true), POLL_MS);
    return () => clearInterval(t);
  }, [active, reloadCrawl]);

  // When a crawl finishes, refresh the metrics and the job list.
  const wasActive = useRef(false);
  const reloadOverview = overview.reload;
  const reloadJobs = jobs.reload;
  useEffect(() => {
    if (wasActive.current && !active) {
      reloadOverview(true);
      reloadJobs(true);
    }
    wasActive.current = active;
  }, [active, reloadOverview, reloadJobs]);

  const refreshAll = () => {
    setNotice(null);
    setActionError(null);
    overview.reload();
    crawl.reload();
    jobs.reload();
  };

  const confirmStart = async () => {
    if (!websiteId || starting) return;
    setStarting(true);
    setActionError(null);
    setNotice(null);
    keyRef.current ??= newIdempotencyKey();
    try {
      await startCrawl(websiteId, keyRef.current);
      keyRef.current = null;
      setDialogOpen(false);
      setNotice('Crawl request accepted. The status below updates as the crawl progresses.');
      crawl.reload(true);
      jobs.reload(true);
    } catch (e) {
      setDialogOpen(false);
      setActionError(crawlErrorMessage(e));
    } finally {
      setStarting(false);
    }
  };

  const verified = website?.verificationStatus === 'Verified';
  const canStart = !!website && verified && !active && !starting;
  const summary = overview.data?.summary ?? null;
  const issueTotal = overview.data?.latestCrawl && summary ? { jobId: overview.data.latestCrawl.id, total: summary.totalIssues } : null;
  const panelTotal = issueTotal && latestJob && issueTotal.jobId === latestJob.id ? issueTotal.total : null;

  return (
    <div className="so-onpage">
      <OnPageHeader websiteId={websiteId} />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites}>
        {website && (
          <>
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__datebox" aria-label="Last crawl">
                <CalendarClock size={16} aria-hidden="true" />
                <span>Last crawl: {formatDateTime(crawl.data?.lastCrawlAt ?? null)}</span>
              </div>
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll}><RefreshCw size={16} />Refresh</Button>
                <Button
                  variant="primary"
                  className="so-onpage__btn so-onpage__btn--primary"
                  disabled={!canStart}
                  onClick={() => setDialogOpen(true)}
                  title={!verified ? 'Verify this website before starting a crawl' : undefined}
                >
                  <Play size={12} />{active ? 'Crawl in progress' : 'Start Crawl'}
                </Button>
              </div>
            </div>
            {!verified && (
              <Alert variant="info">
                This website is {website.verificationStatus.toLowerCase()}. Verify ownership before starting a crawl. <Link to="/websites">Verify this website</Link>
              </Alert>
            )}
            {notice && <Alert variant="success">{notice}</Alert>}
            {actionError && <Alert variant="error">{actionError}</Alert>}
            <LatestCrawlPanel websiteId={website.id} job={latestJob} loading={crawl.loading && !crawl.data} error={crawl.error} totalIssues={panelTotal} />
            {/* GAP-08: the latest crawl's post-crawl analyses. Keyed by status so the strip reloads when the crawl finishes and its run starts. */}
            {latestJob && (
              <CrawlCard
                title="Post-crawl analyses"
                loading={false}
                error={null}
                className="so-crawl__postrun-card"
                action={<Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="so-onpage__link">Details <ArrowRight size={14} /></Link>}
              >
                <JobPostRuns key={`${latestJob.id}:${latestJob.status}`} websiteId={website.id} jobId={latestJob.id} />
              </CrawlCard>
            )}

            {overview.error && <Alert variant="error">{overview.error} Use Refresh to try again.</Alert>}

            <OnPageMetricCards summary={summary} loading={overview.loading} />

            <div className="so-onpage__grid">
              <TopSeoIssuesTable websiteId={website.id} issues={overview.data?.topIssues ?? []} summary={summary} loading={overview.loading} />
              <IssuesBySeverityChart summary={summary} loading={overview.loading} />
              <TopAffectedPages websiteId={website.id} pages={overview.data?.topAffectedPages ?? []} summary={summary} loading={overview.loading} />
            </div>
            <div className="so-onpage__grid so-onpage__grid--two">
              <RecentCrawlHistory websiteId={website.id} jobs={jobs.data ?? []} loading={jobs.loading} error={jobs.error} issueTotal={issueTotal} limit={3} />
              <RecentIssues websiteId={website.id} topIssues={overview.data?.topIssues ?? []} foundAt={overview.data?.latestCrawl?.completedAt ?? null} summary={summary} loading={overview.loading} />
            </div>

            {dialogOpen && (
              <StartCrawlDialog websiteName={website.name} busy={starting} onConfirm={() => void confirmStart()} onCancel={() => setDialogOpen(false)} />
            )}
          </>
        )}
      </WebsiteGate>
    </div>
  );
}
