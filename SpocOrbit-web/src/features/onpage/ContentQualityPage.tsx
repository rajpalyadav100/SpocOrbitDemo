import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Download, Play, RefreshCw } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { exportContentQuality, getContentSummary, runContentAnalysis } from '../../api/contentQualityApi';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditSelector } from './pageFacts/AuditSelector';
import { useRequest } from './pageFacts/hooks';
import { analysisLabel, isAnalyzing, isReady, mdErrorMessage, saveBlob } from './metadata/lib';
import { ContentQualityAnalytics, ContentQualityStatCards } from './contentQuality/ContentQualitySummary';
import { ContentQualityTabs } from './contentQuality/ContentQualityTabs';
import { CQ_TAB_PARAM_KEYS, exportParamsFromUrl, isCqTab, type CqTab } from './contentQuality/lib';

const POLL_MS = 8000;

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so audits come from the crawl history.
const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

/** DG-ON-006-FE: On-Page SEO -> Content Quality & Page Relevance. Page-local data (no Redux slice); website/audit/tab/filters live in the URL. */
export function ContentQualityPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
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
  // The URL's audit, else the latest completed one (analysis runs on completed audits), else the latest.
  const audit = items.find((i) => i.jobId.toLowerCase() === urlAudit?.toLowerCase()) ?? items.find((i) => i.status === 'Completed') ?? items[0];
  const auditId = audit?.jobId;

  useEffect(() => {
    if (auditId && urlAudit !== auditId) update({ auditId }, true);
  }, [auditId, urlAudit, update]);

  // `version` refetches the summary and the active table after Refresh or when an analysis finishes; the selection is untouched.
  const [version, setVersion] = useState(0);
  // The key holds website + audit, so a new selection drops the previous run's numbers instead of showing them as current.
  const summary = useRequest(websiteId && auditId ? `${websiteId}|${auditId}|${version}` : null, () => getContentSummary(websiteId!, auditId!));
  const data = summary.data && summary.data.auditId.toLowerCase() === auditId?.toLowerCase() ? summary.data : null;
  const analyzing = isAnalyzing(data?.status);

  const tabParam = params.get('tab');
  const tab: CqTab = isCqTab(tabParam) ? tabParam : 'issues';
  const clear = Object.fromEntries(CQ_TAB_PARAM_KEYS.map((k) => [k, undefined]));
  const selectTab = (t: CqTab) => update({ ...clear, tab: t });
  // Content Issues by Category bar -> Issues filtered to that category.
  const selectCategory = (category: string) => update({ ...clear, tab: 'issues', category });

  const [busy, setBusy] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const runInFlight = useRef(false);
  const exportInFlight = useRef(false);

  useEffect(() => {
    setNotice(null);
    setActionError(null);
  }, [auditId]);

  // While an analysis is queued/running, refresh the summary. Stops on any terminal status.
  const reloadSummary = summary.reload;
  useEffect(() => {
    if (!analyzing) return;
    const poll = setInterval(() => reloadSummary(true), POLL_MS);
    return () => clearInterval(poll);
  }, [analyzing, reloadSummary]);

  // When an analysis finishes, the tables show the new results.
  const wasAnalyzing = useRef(false);
  useEffect(() => {
    if (wasAnalyzing.current && !analyzing) setVersion((v) => v + 1);
    wasAnalyzing.current = analyzing;
  }, [analyzing]);

  const refreshAll = () => {
    setNotice(null);
    setActionError(null);
    audits.reload();
    setVersion((v) => v + 1);
  };

  const verified = website?.verificationStatus === 'Verified';
  const auditCompleted = audit?.status === 'Completed';

  // The backend decides eligibility (409 when the audit is not completed). The ref blocks a second submit before the first re-renders.
  const requestRun = async () => {
    if (!websiteId || !auditId || runInFlight.current) return;
    runInFlight.current = true;
    setBusy(true);
    setNotice(null);
    setActionError(null);
    try {
      const result = await runContentAnalysis(websiteId, auditId);
      setNotice(`${result.alreadyInProgress ? 'An analysis is already in progress' : 'Analysis request accepted'}. Status: ${analysisLabel(result.status)}.`);
      summary.reload(true);
    } catch (e) {
      setActionError(mdErrorMessage(e));
      summary.reload(true);
    } finally {
      runInFlight.current = false;
      setBusy(false);
    }
  };

  const allowed = {
    categories: data?.categories.map((c) => c.category) ?? [],
    rules: data?.rules.map((r) => r.ruleCode) ?? [],
  };
  const exportParams = exportParamsFromUrl(tab, params, allowed);

  // The server builds the file from the selected website, audit and the active filters; the visible rows are never exported.
  const requestExport = async () => {
    if (!websiteId || !auditId || !exportParams || exportInFlight.current) return;
    exportInFlight.current = true;
    setExporting(true);
    setNotice(null);
    setActionError(null);
    try {
      const file = await exportContentQuality(websiteId, auditId, exportParams);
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
  const liveText = loadingSummary ? 'Loading content quality.' : data && analyzing ? `Analysis ${analysisLabel(data.status)}.` : '';
  const runButton = (
    <Button
      variant="primary"
      className="so-onpage__btn so-onpage__btn--primary"
      disabled={!auditId || busy || analyzing || !auditCompleted || !verified}
      onClick={() => void requestRun()}
    >
      <Play size={12} />{busy ? 'Starting…' : analyzing ? 'Analysis in progress' : 'Run Analysis'}
    </Button>
  );

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Content Quality & Page Relevance' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-pf__head">
              <h2 className="so-pf__title">Content Quality &amp; Page Relevance Signals</h2>
              <p className="so-text-muted mb-0">Analyze main content quality, similarity, and page relevance signals to find content gaps, thin pages, and improvement opportunities.</p>
            </div>

            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => update({ auditId: id, ...clear })} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll} disabled={!auditId || summary.loading}>
                  <RefreshCw size={16} />Refresh
                </Button>
                {runButton}
                <Button className="so-onpage__btn" onClick={() => void requestExport()} disabled={!auditId || exporting || !isReady(data?.status) || !exportParams}
                  title={exportParams ? undefined : 'Export is available for Issues and Pages'}>
                  <Download size={16} />{exporting ? 'Preparing…' : 'Export CSV'}
                </Button>
              </div>
            </div>

            <p className="visually-hidden" role="status" aria-live="polite">{liveText}</p>
            {!verified && <Alert variant="info">Verify ownership of this website before running the analysis.</Alert>}
            {notice && <Alert variant="success">{notice}</Alert>}
            {actionError && <Alert variant="error">{actionError}</Alert>}

            {audits.loading && !audits.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}
            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}

            {audits.data && items.length === 0 && (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No completed audit available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before running the content quality analysis.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            )}

            {audit && (
              <>
                {!auditCompleted && <Alert variant="info">This audit is {(audit.status ?? 'not completed').toLowerCase()}. The analysis runs on completed audits.</Alert>}
                {summary.error && <Alert variant="error">{summary.error} <Button type="button" onClick={() => summary.reload()}>Retry</Button></Alert>}
                {data && analyzing && <Alert variant="info">The analysis is {data.status === 'Pending' ? 'queued' : 'running'}. Results update automatically.</Alert>}
                {data?.status === 'CompletedWithErrors' && <Alert variant="info">Some rules could not be evaluated, so these results may be incomplete. Run the analysis again to retry them.</Alert>}

                {loadingSummary && <div className="so-skeleton" role="status" aria-label="Loading content quality" />}

                {data?.status === 'NotEvaluated' && (
                  <Card>
                    <div className="so-empty">
                      <div className="so-empty__title">This audit has not been analyzed yet</div>
                      <div className="so-text-muted mb-2">Run the analysis to review content quality, similarity and page relevance.</div>
                      {runButton}
                    </div>
                  </Card>
                )}

                {isReady(data?.status) && data && (
                  <>
                    {(data.pagesNotAnalyzed ?? 0) > 0 && <p className="so-text-muted so-small">{data.pagesNotAnalyzed!.toLocaleString()} pages were not analyzed (failed, skipped, redirected or not extracted yet) and are not counted as thin content.</p>}
                    <ContentQualityStatCards summary={data} />
                    <ContentQualityAnalytics summary={data} onCategory={selectCategory} />
                    <ContentQualityTabs
                      key={`${audit.jobId}:${version}`}
                      active={tab}
                      onSelect={selectTab}
                      summary={data}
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
