import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Download, Play, RefreshCw } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { exportLinksImages, getLinksImagesSummary, runLinksImagesAnalysis } from '../../api/linksImagesApi';
import type { UserRole } from '../../types';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditSelector } from './pageFacts/AuditSelector';
import { useRequest } from './pageFacts/hooks';
import { analysisLabel, isAnalyzing, isReady, mdErrorMessage, saveBlob } from './metadata/lib';
import { LinksImagesAnalytics, LinksImagesStatCards } from './linksImages/LinksImagesSummary';
import { LinksImagesTabs } from './linksImages/LinksImagesTabs';
import { LI_TAB_PARAM_KEYS, exportParamsFromUrl, isLiTab, type LiTabKey } from './linksImages/lib';
import { useIssueStatus } from './linksImages/useIssueStatus';

const POLL_MS = 8000;

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so audits come from the crawl history.
const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);
const NO_ROLES: ReadonlyArray<UserRole> = [];

/** DG-ON-007-FE: On-Page SEO -> Links & Images. Page-local data (no Redux slice); website/audit/tab/filters live in the URL. */
export function LinksImagesPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles) ?? NO_ROLES;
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

  // `version` refetches the summary and the active table after Refresh; the selection is untouched.
  const [version, setVersion] = useState(0);
  // After a status change only the counts and the table are reloaded (silently), so the page does not flash back to a skeleton.
  const [tableVersion, setTableVersion] = useState(0);
  // The key holds website + audit, so a new selection drops the previous run's numbers instead of showing them as current.
  const summary = useRequest(websiteId && auditId ? `${websiteId}|${auditId}|${version}` : null, (signal) => getLinksImagesSummary(websiteId!, auditId!, signal));
  const data = summary.data && summary.data.auditId.toLowerCase() === auditId?.toLowerCase() ? summary.data : null;
  const reloadSummary = summary.reload;
  // GAP-11: the cards' change figures come with the summary (computed by the backend), so there is no second request for the previous audit.
  const analyzing = isAnalyzing(data?.status);

  const tabParam = params.get('tab');
  const tab: LiTabKey = isLiTab(tabParam) ? tabParam : 'link-issues';
  const clear = Object.fromEntries(LI_TAB_PARAM_KEYS.map((k) => [k, undefined]));
  const selectTab = (t: LiTabKey) => update({ ...clear, tab: t });
  // A bar of the Link / Image Issues by Type panel opens that tab filtered to the rule.
  const selectRule = (t: LiTabKey, rule: string) => update({ ...clear, tab: t, rule });

  const onStatusDone = useCallback(() => {
    reloadSummary(true);
    setTableVersion((v) => v + 1);
  }, [reloadSummary]);
  const statusApi = useIssueStatus(websiteId, auditId, onStatusDone);
  const clearMessage = statusApi.clear;

  const [busy, setBusy] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const runInFlight = useRef(false);
  const exportInFlight = useRef(false);

  useEffect(() => {
    setNotice(null);
    setActionError(null);
    clearMessage();
  }, [auditId, clearMessage]);

  // While an analysis is queued/running, refresh the summary. Stops on any terminal status.
  useEffect(() => {
    if (!analyzing) return;
    const poll = setInterval(() => reloadSummary(true), POLL_MS);
    return () => clearInterval(poll);
  }, [analyzing, reloadSummary]);

  // When an analysis finishes, the tables show the new results.
  const wasAnalyzing = useRef(false);
  useEffect(() => {
    if (wasAnalyzing.current && !analyzing) setTableVersion((v) => v + 1);
    wasAnalyzing.current = analyzing;
  }, [analyzing]);

  const refreshAll = () => {
    setNotice(null);
    setActionError(null);
    clearMessage();
    audits.reload();
    setVersion((v) => v + 1);
  };

  const ready = isReady(data?.status);
  const verified = website?.verificationStatus === 'Verified';
  const auditCompleted = audit?.status === 'Completed';
  const exportParams = exportParamsFromUrl(tab, params);

  // The backend decides eligibility (409 when the audit is not completed). The ref blocks a second submit before the first re-renders.
  const requestRun = async () => {
    if (!websiteId || !auditId || runInFlight.current) return;
    runInFlight.current = true;
    setBusy(true);
    setNotice(null);
    setActionError(null);
    try {
      const result = await runLinksImagesAnalysis(websiteId, auditId);
      setNotice(`${result.alreadyInProgress ? 'An analysis is already in progress' : 'Analysis request accepted'}. Status: ${analysisLabel(result.status)}.`);
      reloadSummary(true);
    } catch (e) {
      setActionError(mdErrorMessage(e));
      reloadSummary(true);
    } finally {
      runInFlight.current = false;
      setBusy(false);
    }
  };

  // The server builds the file from the selected website, audit and the active filters; the visible rows are never exported.
  const requestExport = async () => {
    if (!websiteId || !auditId || !exportParams || exportInFlight.current) return;
    exportInFlight.current = true;
    setExporting(true);
    setNotice(null);
    setActionError(null);
    try {
      const file = await exportLinksImages(websiteId, auditId, exportParams);
      saveBlob(file.blob, file.filename);
      setNotice(`Export ready: ${file.filename}.`);
    } catch (e) {
      setActionError(mdErrorMessage(e));
    } finally {
      exportInFlight.current = false;
      setExporting(false);
    }
  };

  const loadingSummary = summary.loading && !data;
  const runButton = (
    <Button
      variant="primary"
      className="so-onpage__btn so-onpage__btn--primary"
      disabled={!auditId || busy || analyzing || !auditCompleted || !verified}
      title={!verified ? 'Verify ownership of this website first' : !auditCompleted ? 'The analysis runs on completed audits' : undefined}
      onClick={() => void requestRun()}
    >
      <Play size={12} />{busy ? 'Starting…' : analyzing ? 'Analysis in progress' : 'Run Analysis'}
    </Button>
  );

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Internal Link & Image Analysis' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-pf__head">
              <h2 className="so-pf__title">Internal Link &amp; Image Analysis</h2>
              <p className="so-text-muted mb-0">Analyze internal linking and images to find broken links, redirecting links, orphan pages, and image optimization opportunities.</p>
            </div>

            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => update({ auditId: id, ...clear })} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll} disabled={!auditId || summary.loading}>
                  <RefreshCw size={16} />Refresh
                </Button>
                {runButton}
                <Button className="so-onpage__btn" onClick={() => void requestExport()} disabled={!auditId || exporting || !ready}>
                  <Download size={16} />{exporting ? 'Preparing…' : 'Export CSV'}
                </Button>
              </div>
            </div>

            <p className="visually-hidden" role="status" aria-live="polite">{loadingSummary ? 'Loading links and images.' : data && analyzing ? `Analysis ${analysisLabel(data.status)}.` : ''}</p>
            {notice && <Alert variant="success">{notice}</Alert>}
            {actionError && <Alert variant="error">{actionError}</Alert>}
            {statusApi.message && <Alert variant={statusApi.message.kind}>{statusApi.message.text}</Alert>}

            {audits.loading && !audits.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}
            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}

            {audits.data && items.length === 0 && (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No completed audit available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before reviewing links and images.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            )}

            {audit && (
              <>
                {!auditCompleted && <Alert variant="info">This audit is {(audit.status ?? 'not completed').toLowerCase()}. The analysis runs on completed audits.</Alert>}
                {!verified && <Alert variant="info">Verify ownership of this website before running the analysis.</Alert>}
                {data && analyzing && <Alert variant="info">The analysis is {data.status === 'Pending' ? 'queued' : 'running'}. Results update automatically.</Alert>}
                {data?.status === 'CompletedWithErrors' && <Alert variant="info">Some rules could not be evaluated{data.failedRules?.length ? ` (${data.failedRules.join(', ')})` : ''}, so these results may be incomplete. Run the analysis again to retry them.</Alert>}
                {summary.error && <Alert variant="error">{summary.error} <Button type="button" onClick={() => summary.reload()}>Retry</Button></Alert>}
                {loadingSummary && <div className="so-skeleton" role="status" aria-label="Loading links and images" />}

                {data?.status === 'NotEvaluated' && (
                  <Card>
                    <div className="so-empty">
                      <div className="so-empty__title">This audit has not been analyzed yet</div>
                      <div className="so-text-muted mb-2">Run the analysis to review internal links and images.</div>
                      {runButton}
                    </div>
                  </Card>
                )}

                {data && ready && (
                  <>
                    <LinksImagesStatCards summary={data} />
                    <LinksImagesAnalytics summary={data} onRule={selectRule} />
                    <LinksImagesTabs
                      key={`${audit.jobId}:${version}`}
                      active={tab}
                      onSelect={selectTab}
                      summary={data}
                      roles={roles}
                      status={statusApi}
                      tableVersion={tableVersion}
                      websiteId={website.id}
                      auditId={audit.jobId}
                      params={params}
                      update={update}
                    />
                  </>
                )}
              </>
            )}
          </>
        )}
      </WebsiteGate>
    </div>
  );
}
