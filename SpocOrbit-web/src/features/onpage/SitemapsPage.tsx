import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Download, Play, RefreshCw } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { exportSitemaps, getSitemapComparison, getSitemapSummary, listSitemaps } from '../../api/sitemapApi';
import type { SmTabKey } from '../../types/sitemap';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditSelector } from './pageFacts/AuditSelector';
import { useRequest } from './pageFacts/hooks';
import { canChangeStatus } from './linksImages/lib';
import { saveBlob } from './metadata/lib';
import { SitemapCharts, SitemapSidePanels, SitemapStatCards } from './sitemap/SitemapSummary';
import { TopIssues } from './sitemap/TopIssues';
import { SitemapTabs } from './sitemap/SitemapTabs';
import {
  EXPORT_UNAVAILABLE_TEXT, SM_TAB_PARAM_KEYS, exportParamsFromUrl, isReady, isRunning, isSmTab, primarySitemap, processingNotice, sitemapExportErrorMessage, stateLabel,
} from './sitemap/lib';
import { useSitemapRun } from './sitemap/useSitemapActions';

const POLL_MS = 8000;
const MAX_FILES = 100;

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so audits come from the crawl history.
const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

/** FE-ON-008: On-Page SEO -> Sitemaps. Page-local data (no Redux slice); website/audit/tab/filters live in the URL. */
export function SitemapsPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const [params, setParams] = useSearchParams();

  /** Merges a patch into the query string; `undefined` removes a key. */
  const update = useCallback(
    (patch: Record<string, string | undefined>, replace = false) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }, { replace }),
    [setParams],
  );

  const audits = useWebsiteData(websiteId, fetchAudits);
  const items = audits.data?.items ?? [];
  const urlAudit = params.get('auditId');
  // The URL's audit, else the latest completed one, else the latest.
  const audit = items.find((i) => i.jobId.toLowerCase() === urlAudit?.toLowerCase()) ?? items.find((i) => i.status === 'Completed') ?? items[0];
  const auditId = audit?.jobId;

  useEffect(() => {
    if (auditId && urlAudit !== auditId) update({ auditId }, true);
  }, [auditId, urlAudit, update]);

  // `version` refetches the summary, comparison and the active table after Refresh or a new run; the selection is untouched.
  const [version, setVersion] = useState(0);
  // The key holds website + audit, so a new selection drops the previous run's numbers instead of showing them as current.
  const summary = useRequest(websiteId && auditId ? `${websiteId}|${auditId}|${version}` : null, (signal) => getSitemapSummary(websiteId!, auditId!, signal));
  const data = summary.data && summary.data.auditId.toLowerCase() === auditId?.toLowerCase() ? summary.data : null;
  const reloadSummary = summary.reload;
  const running = isRunning(data?.processingStatus);
  const ready = isReady(data?.processingStatus);
  const hasSitemaps = (data?.sitemapCount ?? 0) > 0;

  // The comparison and the file list are their own endpoints; they are requested only once there are results.
  const comparison = useRequest(websiteId && auditId && ready ? `${websiteId}|${auditId}|${version}` : null, (signal) => getSitemapComparison(websiteId!, auditId!, signal));
  const comparisonData = comparison.data && comparison.data.auditId.toLowerCase() === auditId?.toLowerCase() ? comparison.data : null;
  // All files (the backend caps a page at 100): the primary sitemap and the file chooser of the URL tabs.
  const files = useRequest(websiteId && auditId && ready && hasSitemaps ? `${websiteId}|${auditId}|${version}` : null, (signal) => listSitemaps(websiteId!, auditId!, { pageNumber: 1, pageSize: MAX_FILES }, signal));
  const fileList = files.data?.items ?? [];

  const tabParam = params.get('tab');
  const tab: SmTabKey = isSmTab(tabParam) ? tabParam : 'sitemaps';
  const clear = Object.fromEntries(SM_TAB_PARAM_KEYS.map((k) => [k, undefined]));
  const selectTab = (t: SmTabKey) => update({ ...clear, tab: t });

  // After a run is requested the summary is re-read; the polling below follows it to the end.
  const [tableVersion, setTableVersion] = useState(0);
  const onRunDone = useCallback(() => reloadSummary(true), [reloadSummary]);
  const runApi = useSitemapRun(websiteId, auditId, onRunDone);
  const clearMessage = runApi.clear;

  // GAP-06: the server builds the file from the selected website, audit, tab, file and the active filters; the visible rows are never exported.
  const [exporting, setExporting] = useState(false);
  const [exportMessage, setExportMessage] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);
  const exportInFlight = useRef(false);
  const exportParams = exportParamsFromUrl(tab, params, fileList);
  const requestExport = async () => {
    if (!websiteId || !auditId || !exportParams || exportInFlight.current) return;
    exportInFlight.current = true;
    setExporting(true);
    setExportMessage(null);
    try {
      const file = await exportSitemaps(websiteId, auditId, exportParams);
      saveBlob(file.blob, file.filename);
      setExportMessage({ kind: 'success', text: `Export ready: ${file.filename}.` });
    } catch (e) {
      setExportMessage({ kind: 'error', text: sitemapExportErrorMessage(e) });
    } finally {
      exportInFlight.current = false;
      setExporting(false);
    }
  };

  useEffect(() => {
    clearMessage();
    setExportMessage(null);
  }, [auditId, clearMessage]);

  // While a run is queued/running, refresh the summary. Stops on any terminal status.
  useEffect(() => {
    if (!running) return;
    const poll = setInterval(() => reloadSummary(true), POLL_MS);
    return () => clearInterval(poll);
  }, [running, reloadSummary]);

  // When a run finishes, the tables show the new results.
  const wasRunning = useRef(false);
  useEffect(() => {
    if (wasRunning.current && !running) {
      setTableVersion((v) => v + 1);
      setVersion((v) => v + 1);
    }
    wasRunning.current = running;
  }, [running]);

  const refreshAll = () => {
    clearMessage();
    audits.reload();
    setVersion((v) => v + 1);
  };

  const verified = website?.verificationStatus === 'Verified';
  const auditCompleted = audit?.status === 'Completed';
  const canRun = canChangeStatus(roles ?? []);
  const loadingSummary = summary.loading && !data;
  const runButton = (
    <Button
      variant="primary"
      className="so-onpage__btn so-onpage__btn--primary"
      disabled={!auditId || runApi.busy || running || !auditCompleted || !verified || !canRun}
      title={!canRun ? 'You do not have permission to run the analysis' : !verified ? 'Verify ownership of this website first' : !auditCompleted ? 'The analysis runs on completed audits' : undefined}
      onClick={() => void runApi.run()}
    >
      <Play size={12} />{runApi.busy ? 'Starting…' : running ? 'Analysis in progress' : 'Run Analysis'}
    </Button>
  );
  const notice = data && !running ? processingNotice(data.processingStatus, data.failedRules) : null;

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Sitemap & Indexability Validation' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-pf__head">
              <h2 className="so-pf__title">Sitemap &amp; Indexability Validation</h2>
              <p className="so-text-muted mb-0">Discover, parse and validate sitemaps, and compare sitemap URLs with canonical and crawl data to find errors, conflicts and indexability issues.</p>
            </div>

            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => update({ auditId: id, ...clear })} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll} disabled={!auditId || summary.loading}>
                  <RefreshCw size={16} />Refresh
                </Button>
                {runButton}
                <Button className="so-onpage__btn" onClick={() => void requestExport()} disabled={!auditId || exporting || !ready || !hasSitemaps || !exportParams}
                  title={exportParams ? undefined : EXPORT_UNAVAILABLE_TEXT}>
                  <Download size={16} />{exporting ? 'Preparing…' : 'Export CSV'}
                </Button>
              </div>
            </div>

            <p className="visually-hidden" role="status" aria-live="polite">{loadingSummary ? 'Loading sitemaps.' : data && running ? `Validation ${stateLabel(data.processingStatus)}.` : ''}</p>
            {runApi.message && <Alert variant={runApi.message.kind}>{runApi.message.text}</Alert>}
            {exportMessage && <Alert variant={exportMessage.kind}>{exportMessage.text}</Alert>}

            {audits.loading && !audits.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}
            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}

            {audits.data && items.length === 0 && (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No completed audit available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before validating sitemaps.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            )}

            {audit && (
              <>
                {!auditCompleted && <Alert variant="info">This audit is {(audit.status ?? 'not completed').toLowerCase()}. The analysis runs on completed audits.</Alert>}
                {!verified && <Alert variant="info">Verify ownership of this website before running the analysis.</Alert>}
                {data && running && <Alert variant="info">The validation is {data.processingStatus === 'Pending' ? 'queued' : 'running'}. Results update automatically.</Alert>}
                {notice && <Alert variant={notice.kind}>{notice.text}</Alert>}
                {summary.error && <Alert variant="error">{summary.error} <Button type="button" onClick={() => summary.reload()}>Retry</Button></Alert>}
                {loadingSummary && <div className="so-skeleton" role="status" aria-label="Loading sitemaps" />}

                {data?.processingStatus === 'NotEvaluated' && (
                  <Card>
                    <div className="so-empty">
                      <div className="so-empty__title">This audit has not been validated yet</div>
                      <div className="so-text-muted mb-2">Run the analysis to discover and validate the sitemaps.</div>
                      {runButton}
                    </div>
                  </Card>
                )}

                {data && ready && !hasSitemaps && (
                  <Card>
                    <div className="so-empty">
                      <div className="so-empty__title">No sitemap was discovered</div>
                      <div className="so-text-muted">No sitemap was found in robots.txt or at the common locations for this website. Add a sitemap and run the analysis again.</div>
                    </div>
                  </Card>
                )}

                {data && (ready || data.sitemapCount > 0) && hasSitemaps && (
                  <div className="so-sm__layout">
                    <div className="so-sm__main">
                      <SitemapStatCards summary={data} />
                      <SitemapCharts summary={data} comparison={comparisonData} comparisonLoading={comparison.loading && !comparisonData} comparisonError={comparison.error} />
                      {files.error && <Alert variant="error">{files.error} <Button type="button" onClick={() => files.reload()}>Retry</Button></Alert>}
                      {fileList.length > 0 && (
                        <SitemapTabs
                          key={`${audit.jobId}:${version}`}
                          active={tab}
                          onSelect={selectTab}
                          summary={data}
                          sitemaps={fileList}
                          tableVersion={tableVersion}
                          websiteId={website.id}
                          auditId={audit.jobId}
                          params={params}
                          update={update}
                        />
                      )}
                      {/* The Issues tab is the full list, so the card is shown under the other tabs only. */}
                      {tab !== 'issues' && <TopIssues key={audit.jobId} websiteId={website.id} auditId={audit.jobId} total={data.issueCount} version={`${version}:${tableVersion}`} from={params.toString()} />}
                    </div>
                    <aside className="so-sm__aside" aria-label="Sitemap summary and insights">
                      <SitemapSidePanels summary={data} comparison={comparisonData} primary={primarySitemap(fileList)} />
                    </aside>
                  </div>
                )}
              </>
            )}
          </>
        )}
      </WebsiteGate>
    </div>
  );
}
