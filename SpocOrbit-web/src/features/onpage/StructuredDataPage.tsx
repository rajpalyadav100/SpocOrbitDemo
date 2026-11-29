import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Download, Play, RefreshCw } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { exportStructuredData, getStructuredDataSummary } from '../../api/structuredDataApi';
import type { SdTabKey } from '../../types/structuredData';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditSelector } from './pageFacts/AuditSelector';
import { useRequest } from './pageFacts/hooks';
import { canChangeStatus } from './linksImages/lib';
import { saveBlob } from './metadata/lib';
import { StructuredDataCharts, StructuredDataSidePanels, StructuredDataStatCards } from './structuredData/StructuredDataSummary';
import { StructuredDataTabs } from './structuredData/StructuredDataTabs';
import { SD_TAB_PARAM_KEYS, exportParamsFromUrl, isReady, isRunning, isSdTab, processingNotice, sdExportErrorMessage, sdLabel } from './structuredData/lib';
import { useStructuredDataIssueStatus, useStructuredDataRun } from './structuredData/useStructuredDataActions';

const POLL_MS = 8000;

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so audits come from the crawl history.
const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

/** FE-ON-009: On-Page SEO -> Structured Data. Page-local data (no Redux slice); website/audit/tab/filters live in the URL. */
export function StructuredDataPage() {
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

  // `version` refetches the summary after Refresh; `tableVersion` reloads the active table after a run or a status change.
  const [version, setVersion] = useState(0);
  const [tableVersion, setTableVersion] = useState(0);
  // The key holds website + audit, so a new selection drops the previous run's numbers instead of showing them as current.
  const summary = useRequest(websiteId && auditId ? `${websiteId}|${auditId}|${version}` : null, (signal) => getStructuredDataSummary(websiteId!, auditId!, signal));
  const data = summary.data && summary.data.auditId.toLowerCase() === auditId?.toLowerCase() ? summary.data : null;
  const reloadSummary = summary.reload;
  const running = isRunning(data?.status);
  const ready = isReady(data?.status);

  const tabParam = params.get('tab');
  const tab: SdTabKey = isSdTab(tabParam) ? tabParam : 'issues';
  const clear = Object.fromEntries(SD_TAB_PARAM_KEYS.map((k) => [k, undefined]));
  const selectTab = (t: SdTabKey) => update({ ...clear, tab: t });

  const onRunDone = useCallback(() => reloadSummary(true), [reloadSummary]);
  const runApi = useStructuredDataRun(websiteId, auditId, onRunDone);
  const onStatusDone = useCallback(() => {
    reloadSummary(true);
    setTableVersion((v) => v + 1);
  }, [reloadSummary]);
  const statusApi = useStructuredDataIssueStatus(websiteId, auditId, onStatusDone);
  const clearRun = runApi.clear;
  const clearStatus = statusApi.clear;

  // GAP-07: CSV export state. The ref keeps a double click to one request; the message belongs to the audit it was made for.
  const [exporting, setExporting] = useState(false);
  const [exportMessage, setExportMessage] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);
  const exportInFlight = useRef(false);

  useEffect(() => {
    clearRun();
    clearStatus();
    setExportMessage(null);
  }, [auditId, clearRun, clearStatus]);

  // While an analysis is queued/running, refresh the summary. Stops on any terminal status.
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
    clearRun();
    clearStatus();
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
  const processing = data && !running ? processingNotice(data.status, data.failedPages) : null;

  // GAP-07: the server builds the file from the selected website, audit, tab and the active filters; the visible rows are never exported.
  const exportParams = exportParamsFromUrl(tab, params, (data?.schemaTypes ?? []).map((t) => t.key));
  const requestExport = async () => {
    if (!websiteId || !auditId || !exportParams || exportInFlight.current) return;
    exportInFlight.current = true;
    setExporting(true);
    setExportMessage(null);
    try {
      const file = await exportStructuredData(websiteId, auditId, exportParams);
      saveBlob(file.blob, file.filename);
      setExportMessage({ kind: 'success', text: `Export ready: ${file.filename}.` });
    } catch (e) {
      setExportMessage({ kind: 'error', text: sdExportErrorMessage(e) });
    } finally {
      exportInFlight.current = false;
      setExporting(false);
    }
  };
  const exportTitle = !ready ? 'Export is available once the analysis has finished' : !exportParams ? 'This tab has no CSV export; switch to Issues or Schema Entities' : undefined;

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Structured Data' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-pf__head">
              <h2 className="so-pf__title">Structured Data</h2>
              <p className="so-text-muted mb-0">Detect, parse and validate structured data (JSON-LD and microdata) across your website. Results describe the markup only and do not guarantee a Google rich result.</p>
            </div>

            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => update({ auditId: id, ...clear })} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll} disabled={!auditId || summary.loading}>
                  <RefreshCw size={16} />Refresh
                </Button>
                {runButton}
                <Button
                  className="so-onpage__btn"
                  disabled={!auditId || !ready || !exportParams || exporting}
                  title={exportTitle}
                  onClick={() => void requestExport()}
                >
                  <Download size={16} />{exporting ? 'Preparing…' : 'Export CSV'}
                </Button>
              </div>
            </div>
            {website.verificationStatus && <p className="so-text-muted so-small">Website verification: {website.verificationStatus}</p>}

            <p className="visually-hidden" role="status" aria-live="polite">{loadingSummary ? 'Loading structured data.' : data && running ? `Analysis ${sdLabel(data.status)}.` : ''}</p>
            {runApi.message && <Alert variant={runApi.message.kind}>{runApi.message.text}</Alert>}
            {statusApi.message && <Alert variant={statusApi.message.kind}>{statusApi.message.text}</Alert>}
            {exportMessage && <Alert variant={exportMessage.kind}>{exportMessage.text}</Alert>}

            {audits.loading && !audits.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}
            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}

            {audits.data && items.length === 0 && (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No completed audit available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before reviewing structured data.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            )}

            {audit && (
              <>
                {!auditCompleted && <Alert variant="info">This audit is {(audit.status ?? 'not completed').toLowerCase()}. The analysis runs on completed audits.</Alert>}
                {!verified && <Alert variant="info">Verify ownership of this website before running the analysis.</Alert>}
                {data && running && <Alert variant="info">The analysis is {data.status === 'Pending' ? 'queued' : 'running'}. Results update automatically.</Alert>}
                {processing && <Alert variant={processing.kind}>{processing.text}</Alert>}
                {summary.error && <Alert variant="error">{summary.error} <Button type="button" onClick={() => summary.reload()}>Retry</Button></Alert>}
                {loadingSummary && <div className="so-skeleton" role="status" aria-label="Loading structured data" />}

                {data?.status === 'NotEvaluated' && (
                  <Card>
                    <div className="so-empty">
                      <div className="so-empty__title">This audit has not been analyzed yet</div>
                      <div className="so-text-muted mb-2">Run the analysis to detect and validate structured data.</div>
                      {runButton}
                    </div>
                  </Card>
                )}

                {data && ready && (
                  <div className="so-sm__layout">
                    <div className="so-sm__main">
                      <StructuredDataStatCards summary={data} />
                      <StructuredDataCharts summary={data} />
                      <StructuredDataTabs
                        key={`${audit.jobId}:${version}`}
                        active={tab}
                        onSelect={selectTab}
                        summary={data}
                        canWrite={canRun}
                        statusApi={statusApi}
                        tableVersion={tableVersion}
                        websiteId={website.id}
                        auditId={audit.jobId}
                        params={params}
                        update={update}
                      />
                    </div>
                    <aside className="so-sm__aside" aria-label="Structured data summary and insights">
                      <StructuredDataSidePanels summary={data} />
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
