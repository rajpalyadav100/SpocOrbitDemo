import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { CalendarClock, EllipsisVertical, Play, RefreshCw } from '../../components/icons';
import { cancelCrawl, getCrawlConfiguration, getCrawlHistory, getCrawlStatus, startCrawl } from '../../api/crawlApi';
import { getSeoOverview } from '../../api/seoApi';
import { newIdempotencyKey } from '../verification/lib';
import type { CrawlProgressPoint, CrawlSources } from '../../types/crawl';
import { useCrawlJobDetail, useCrawlPostRuns, useSelectedWebsite, useTechnicalAuditSummary, useWebsiteData } from './hooks';
import { CRAWL_HISTORY_PATH, ONPAGE_PATH, ONPAGE_SETTINGS_PATH, crawlErrorMessage, crawlIndexability, latestCompletedJobId, crawlPageView, crawlStatusLabel, isActiveCrawl, isActivePostCrawlRun, startBlockedReason, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { StartCrawlDialog } from './components/StartCrawlDialog';
import { CancelAuditDialog } from './components/CancelAuditDialog';
import { CrawlSourceToggles } from './components/CrawlSourceToggles';
import { CurrentAuditPanel } from './components/CurrentAuditPanel';
import { CrawlStatCards, type CrawlStat } from './components/CrawlStatCards';
import { CrawlConfigPanel } from './components/CrawlConfigPanel';
import { CrawlConfigDialog } from './components/CrawlConfigDialog';
import { DiscoverySourcesPanel } from './components/DiscoverySourcesPanel';
import { CrawlPolicyPanel } from './components/CrawlPolicyPanel';
import { CrawlBreakdownPanel } from './components/CrawlBreakdownPanel';
import { PostCrawlAnalysesPanel } from './components/PostCrawlAnalysesPanel';
import { CrawlProgressChart } from './components/CrawlProgressChart';
import { UrlStatusDonut } from './components/UrlStatusDonut';
import { IndexabilitySummary } from './components/IndexabilitySummary';
import { RecentAuditRuns } from './components/RecentAuditRuns';
import { AuditTrendChart } from './components/AuditTrendChart';

const POLL_MS = 8000;
const MAX_POINTS = 200;

// Module-level so `useWebsiteData` gets a stable fetcher.
const fetchRecentRuns = (websiteId: string) => getCrawlHistory(websiteId, 1, 5);

/** DG-ON-002-FE: On-Page SEO -> Crawl & Discovery. Page-local data (no new Redux slice); websites come from the existing slice. */
export function CrawlDiscoveryPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;

  const crawl = useWebsiteData(websiteId, getCrawlStatus);
  const history = useWebsiteData(websiteId, fetchRecentRuns);
  const overview = useWebsiteData(websiteId, getSeoOverview);
  const config = useWebsiteData(websiteId, getCrawlConfiguration);

  const latestJob = crawl.data?.latestJob ?? null;
  const detail = useCrawlJobDetail(websiteId, latestJob?.id);
  // GAP-08: the latest crawl's automatic post-crawl analyses; they keep running after the crawl itself has finished.
  const postRuns = useCrawlPostRuns(websiteId, latestJob?.id);
  const postRunActive = isActivePostCrawlRun(postRuns.data?.runStatus);
  const active = isActiveCrawl(latestJob?.status);
  const verified = website?.verificationStatus === 'Verified';
  // Design gap 1: indexability comes from the Technical SEO evaluation of the newest completed audit.
  const indexAuditId = latestCompletedJobId(history.data?.items ?? []);
  const indexability = useTechnicalAuditSummary(websiteId, indexAuditId);

  const [sources, setSources] = useState<CrawlSources | null>(null);
  const [points, setPoints] = useState<CrawlProgressPoint[]>([]);
  const [dialog, setDialog] = useState<'start' | 'cancel' | 'config' | null>(null);
  const [busy, setBusy] = useState(false);
  const [moreOpen, setMoreOpen] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [cancelRequestedFor, setCancelRequestedFor] = useState<string | null>(null);
  const [trendKey, setTrendKey] = useState('');
  const [nowMs, setNowMs] = useState(() => Date.now());
  // One key per start attempt: a retry after a failure reuses it so the server can de-duplicate.
  const keyRef = useRef<string | null>(null);

  // New website: drop messages, dialogs and the previous website's source selection.
  useEffect(() => {
    setNotice(null);
    setActionError(null);
    setDialog(null);
    setMoreOpen(false);
    setCancelRequestedFor(null);
    setSources(null);
    keyRef.current = null;
  }, [websiteId]);

  // Default sources come from the saved configuration.
  const savedSources = config.data?.sources;
  useEffect(() => {
    if (savedSources) setSources({ ...savedSources });
  }, [savedSources]);

  // The backend has no progress time-series, so the chart collects the server-reported counts seen on each poll.
  useEffect(() => {
    setPoints([]);
  }, [websiteId, latestJob?.id]);
  const counts = detail.data?.counts ?? null;
  useEffect(() => {
    if (!counts) return;
    setPoints((p) => {
      const last = p[p.length - 1];
      if (last && last.discovered === counts.discovered && last.crawled === counts.crawled) return p;
      return [...p, { at: new Date().toISOString(), discovered: counts.discovered, crawled: counts.crawled }].slice(-MAX_POINTS);
    });
  }, [counts]);

  // While a crawl is queued/running: refresh status + job detail, and tick the elapsed clock. Stops on any terminal status.
  const reloadCrawl = crawl.reload;
  const reloadDetail = detail.reload;
  useEffect(() => {
    if (!active) return;
    const poll = setInterval(() => { reloadCrawl(true); reloadDetail(true); }, POLL_MS);
    const tick = setInterval(() => setNowMs(Date.now()), 1000);
    return () => { clearInterval(poll); clearInterval(tick); };
  }, [active, reloadCrawl, reloadDetail]);

  // GAP-08: poll the post-crawl run until it reaches a final status.
  const reloadPostRuns = postRuns.reload;
  useEffect(() => {
    if (!postRunActive) return;
    const poll = setInterval(() => reloadPostRuns(true), POLL_MS);
    return () => clearInterval(poll);
  }, [postRunActive, reloadPostRuns]);

  // When a crawl finishes, refresh everything that depends on its results.
  const wasActive = useRef(false);
  const reloadOverview = overview.reload;
  const reloadHistory = history.reload;
  const reloadIndexability = indexability.reload;
  useEffect(() => {
    if (wasActive.current && !active) {
      reloadOverview(true);
      reloadHistory(true);
      reloadDetail(true);
      reloadPostRuns(true); // GAP-08: the post-crawl run is scheduled when the crawl completes
      reloadIndexability(true);
      setTrendKey(String(Date.now()));
    }
    wasActive.current = active;
  }, [active, reloadOverview, reloadHistory, reloadDetail, reloadPostRuns, reloadIndexability]);

  const refreshAll = () => {
    setNotice(null);
    setActionError(null);
    crawl.reload(); history.reload(); overview.reload(); config.reload(); detail.reload(); postRuns.reload(); indexability.reload();
    setTrendKey(String(Date.now()));
  };

  const requestStart = () => {
    setNotice(null);
    const blocked = startBlockedReason({ verified, sources, seedUrlCount: config.data?.seedUrls.length ?? 0 });
    if (blocked) { setActionError(blocked); return; }
    setActionError(null);
    setDialog('start');
  };

  const confirmStart = async () => {
    if (!websiteId || busy) return;
    setBusy(true);
    setActionError(null);
    keyRef.current ??= newIdempotencyKey();
    try {
      const job = await startCrawl(websiteId, keyRef.current, sources ? { sources } : {});
      keyRef.current = null;
      setDialog(null);
      // The status shown is the one the backend returned.
      setNotice(`Audit request accepted. Status: ${crawlStatusLabel(job.status)}.`);
      crawl.reload(true); history.reload(true);
    } catch (e) {
      setDialog(null);
      setActionError(crawlErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  const confirmCancel = async () => {
    if (!websiteId || !latestJob || busy) return;
    setBusy(true);
    setActionError(null);
    try {
      await cancelCrawl(websiteId, latestJob.id);
      setCancelRequestedFor(latestJob.id);
      setDialog(null);
      setNotice('Cancellation requested.');
      crawl.reload(true); history.reload(true); detail.reload(true);
    } catch (e) {
      setDialog(null);
      setActionError(crawlErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  // Change vs the previous completed audit, from the backend's history figures (only when the newest run is the one shown).
  const items = history.data?.items ?? [];
  const previousRun = latestJob && items[0]?.jobId === latestJob.id ? items.slice(1).find((i) => i.status === 'Completed') ?? null : null;
  const deltaVs = (current: number | null, previous: number | undefined): CrawlStat['delta'] =>
    current === null || previous === undefined || previous <= 0 ? null : { percent: ((current - previous) / previous) * 100, upIsGood: true };
  const discovered = counts?.discovered ?? latestJob?.pagesDiscovered ?? null;
  // FE-CRAWL-LIMIT-001: the selected job's own fetched count (never the history rows added up).
  const fetched = counts?.crawled ?? crawlPageView(latestJob).fetched;
  const previousFetched = previousRun ? crawlPageView(previousRun).fetched ?? undefined : undefined;

  const stats: CrawlStat[] = [
    { label: 'Pages Discovered', description: 'URLs discovered in this crawl', value: discovered, delta: deltaVs(discovered, previousRun?.pagesDiscovered) },
    { label: 'Pages Fetched', description: 'Unique pages fetched in this crawl', value: fetched, delta: deltaVs(fetched, previousFetched) },
    { label: 'Errors', description: 'Error-severity SEO findings', value: overview.data?.summary?.errors ?? null },
    { label: 'Warnings', description: 'Warning-severity SEO findings', value: overview.data?.summary?.warnings ?? null },
    { label: 'Info', description: 'Informational SEO findings', value: overview.data?.summary?.info ?? null },
  ];

  return (
    <div className="so-onpage so-crawl">
      <OnPageHeader
        websiteId={websiteId}
        title="Crawl Orchestration & Safe URL Discovery"
        description="Discover, crawl and audit your website URLs with secure, policy-based crawling."
        crumbs={[{ label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Crawl & Discovery' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites}>
        {website && (
          <>
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {sources && <CrawlSourceToggles value={sources} disabled={busy || active} onChange={setSources} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll}><RefreshCw size={16} />Refresh</Button>
                <Button
                  variant="primary"
                  className="so-onpage__btn so-onpage__btn--primary"
                  disabled={!verified || active || busy}
                  onClick={requestStart}
                  title={!verified ? 'Verify this website before starting an audit' : undefined}
                >
                  <Play size={12} />{active ? 'Audit in progress' : 'Start Audit'}
                </Button>
                {/* GAP-09: schedules are changed on the On-Page SEO Settings page only (PUT crawl-settings). */}
                <Link to={withWebsite(ONPAGE_SETTINGS_PATH, website.id)} className="btn so-btn so-onpage__btn"><CalendarClock size={16} />Schedule</Link>
                <div className="so-crawl__more">
                  <Button className="so-onpage__btn" aria-label="More actions" aria-expanded={moreOpen} onClick={() => setMoreOpen((o) => !o)}>
                    <EllipsisVertical size={16} />
                  </Button>
                  {moreOpen && (
                    <ul className="so-crawl__menu">
                      <li><Link to={withWebsite(CRAWL_HISTORY_PATH, website.id)} onClick={() => setMoreOpen(false)}>View crawl history</Link></li>
                      {active && latestJob && cancelRequestedFor !== latestJob.id && (
                        <li><button type="button" onClick={() => { setMoreOpen(false); setDialog('cancel'); }}>Cancel audit</button></li>
                      )}
                    </ul>
                  )}
                </div>
              </div>
            </div>

            {!verified && (
              <Alert variant="info">
                This website is {website.verificationStatus.toLowerCase()}. Verify ownership before starting an audit. <Link to="/websites">Verify this website</Link>
              </Alert>
            )}
            {notice && <Alert variant="success">{notice}</Alert>}
            {actionError && <Alert variant="error">{actionError}</Alert>}

            <div className="so-crawl__top">
              <CurrentAuditPanel
                job={latestJob}
                progressPercent={detail.data ? detail.data.progressPercent : null}
                loading={crawl.loading && !crawl.data}
                error={crawl.error}
                nowMs={nowMs}
                cancelRequested={!!latestJob && cancelRequestedFor === latestJob.id}
                onCancel={() => setDialog('cancel')}
              />
              <CrawlStatCards stats={stats} loading={overview.loading && !overview.data} />
            </div>

            {/* FE-CRAWL-LIMIT-001: the selected crawl's page breakdown and plan page limit. GAP-08: its post-crawl analyses. */}
            <div className="so-crawl__row so-crawl__row--two">
              <CrawlBreakdownPanel
                detail={latestJob ? detail.data : null}
                loading={(crawl.loading && !crawl.data) || (detail.loading && !detail.data)}
                error={detail.error}
              />
              <PostCrawlAnalysesPanel
                data={latestJob ? postRuns.data : null}
                loading={(crawl.loading && !crawl.data) || (postRuns.loading && !postRuns.data)}
                error={postRuns.error}
              />
            </div>

            <div className="so-crawl__row so-crawl__row--three">
              <CrawlConfigPanel config={config.data} pageLimit={detail.data?.pageLimit ?? latestJob?.pageLimit} loading={config.loading} error={config.error} onEdit={() => setDialog('config')} />
              <DiscoverySourcesPanel config={config.data} websiteUrl={website.url} loading={config.loading} error={config.error} />
              <CrawlPolicyPanel config={config.data} loading={config.loading} error={config.error} />
            </div>

            <div className="so-crawl__row so-crawl__row--three">
              <CrawlProgressChart points={points} loading={detail.loading && !detail.data} />
              <UrlStatusDonut counts={counts} loading={detail.loading && !detail.data} error={detail.error} />
              <IndexabilitySummary
                items={crawlIndexability(indexability.data)}
                loading={(history.loading && !history.data) || (indexability.loading && !indexability.data)}
                error={indexability.error}
                note={indexAuditId && latestJob && indexAuditId !== latestJob.id ? 'From the latest completed audit.' : null}
              />
            </div>

            <div className="so-crawl__row so-crawl__row--two">
              <RecentAuditRuns websiteId={website.id} items={history.data?.items ?? []} loading={history.loading} error={history.error} />
              <AuditTrendChart websiteId={website.id} refreshKey={trendKey} />
            </div>

            {dialog === 'start' && (
              <StartCrawlDialog websiteName={website.name} busy={busy} onConfirm={() => void confirmStart()} onCancel={() => setDialog(null)} />
            )}
            {dialog === 'cancel' && <CancelAuditDialog busy={busy} onConfirm={() => void confirmCancel()} onClose={() => setDialog(null)} />}
            {dialog === 'config' && config.data && (
              <CrawlConfigDialog
                websiteId={website.id}
                config={config.data}
                onClose={() => setDialog(null)}
                onSaved={() => { setDialog(null); setNotice('Crawl configuration saved.'); config.reload(); }}
              />
            )}
          </>
        )}
      </WebsiteGate>
    </div>
  );
}
