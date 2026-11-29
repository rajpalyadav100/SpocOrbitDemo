import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Download, Layers, Play, RefreshCw } from '../../components/icons';
import { useAppSelector } from '../../app/hooks';
import { getCrawlHistory } from '../../api/crawlApi';
import { exportTechnicalSeo, getTechnicalSummary, getTechnicalTrends, listTechnicalRuns, runRuleEngine } from '../../api/technicalSeoApi';
import { newIdempotencyKey } from '../verification/lib';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, withWebsite } from './lib';
import { saveBlob } from './metadata/lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditSelector } from './pageFacts/AuditSelector';
import { useRequest } from './pageFacts/hooks';
import { RecentAuditRuns, RuleTrendChart } from './technical/AuditHistory';
import { TechnicalTabs } from './technical/DataTabs';
import { RulesDialog } from './technical/RulesDialog';
import { TechnicalAnalytics, TechnicalStatCards } from './technical/TechnicalSummary';
import {
  EXPORT_UNAVAILABLE_TEXT, FAILED_EVALUATION_TEXT, TECH_TAB_PARAM_KEYS, canEditRules, evaluationLabel, exportParamsFromUrl, isEvaluating, isTechTab,
  technicalErrorMessage, technicalExportErrorMessage, type TechTab,
} from './technical/lib';

const POLL_MS = 8000;

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so audits come from the crawl history.
const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

/** DG-ON-004-FE: On-Page SEO -> Technical SEO & Indexability. Page-local data (no Redux slice); website/audit/tab/filters live in the URL. */
export function TechnicalSeoPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles ?? []);
  const canEdit = canEditRules(roles);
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
  // The URL's audit, else the latest completed one (rules run on completed audits), else the latest.
  const audit = items.find((i) => i.jobId.toLowerCase() === urlAudit?.toLowerCase()) ?? items.find((i) => i.status === 'Completed') ?? items[0];
  const auditId = audit?.jobId;

  useEffect(() => {
    if (auditId && urlAudit !== auditId) update({ auditId }, true);
  }, [auditId, urlAudit, update]);

  const summaryKey = websiteId && auditId ? `${websiteId}|${auditId}` : null;
  const summary = useRequest(summaryKey, () => getTechnicalSummary(websiteId!, auditId!));
  const run = summary.data;
  const evaluating = isEvaluating(run?.status);

  // Audit history and trend are per website; `version` refetches them after a refresh or when an evaluation finishes.
  const [version, setVersion] = useState(0);
  const runs = useRequest(websiteId ? `runs|${websiteId}|${version}` : null, () => listTechnicalRuns(websiteId!, 5));
  const trends = useRequest(websiteId ? `trends|${websiteId}|${version}` : null, () => getTechnicalTrends(websiteId!, 6));

  const tabParam = params.get('tab');
  const tab: TechTab = isTechTab(tabParam) ? tabParam : 'rules';
  const clear = Object.fromEntries(TECH_TAB_PARAM_KEYS.map((k) => [k, undefined]));
  const selectTab = (t: TechTab) => update({ ...clear, tab: t });
  // Category bar -> Rule Results filtered to that category.
  const selectCategory = (category: string) => update({ ...clear, tab: 'rules', category });

  const [busy, setBusy] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [showRules, setShowRules] = useState(false);
  const inFlight = useRef(false);
  const exportInFlight = useRef(false);
  // One key per attempt: a retry after a failure reuses it so the server can de-duplicate.
  const keyRef = useRef<string | null>(null);

  useEffect(() => {
    setNotice(null);
    setActionError(null);
    keyRef.current = null;
  }, [auditId]);

  // While an evaluation is queued/running, refresh the summary. Stops on any terminal status.
  const reloadSummary = summary.reload;
  useEffect(() => {
    if (!evaluating) return;
    const poll = setInterval(() => reloadSummary(true), POLL_MS);
    return () => clearInterval(poll);
  }, [evaluating, reloadSummary]);

  // When an evaluation finishes, the tables, history and trend show the new results.
  const wasEvaluating = useRef(false);
  useEffect(() => {
    if (wasEvaluating.current && !evaluating) setVersion((v) => v + 1);
    wasEvaluating.current = evaluating;
  }, [evaluating]);

  const refreshAll = () => {
    setNotice(null);
    setActionError(null);
    audits.reload();
    summary.reload();
    setVersion((v) => v + 1);
  };

  const verified = website?.verificationStatus === 'Verified';
  const auditCompleted = audit?.status === 'Completed';

  // The backend decides eligibility (409 when the audit is not completed or an evaluation is already queued).
  const requestRun = async () => {
    if (!websiteId || !auditId || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setNotice(null);
    setActionError(null);
    keyRef.current ??= newIdempotencyKey();
    try {
      const result = await runRuleEngine(websiteId, auditId, keyRef.current);
      keyRef.current = null;
      setNotice(`Rule evaluation request accepted. Status: ${evaluationLabel(result.status)}.`);
      summary.reload(true);
    } catch (e) {
      setActionError(technicalErrorMessage(e));
      summary.reload(true);
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  };

  // GAP-05: the server builds the file from the selected website, audit, tab and the active filters; the visible rows are never exported.
  const categories = run?.categories.map((c) => c.category) ?? [];
  const exportParams = exportParamsFromUrl(tab, params, categories);
  const requestExport = async () => {
    if (!websiteId || !auditId || !exportParams || exportInFlight.current) return;
    exportInFlight.current = true;
    setExporting(true);
    setNotice(null);
    setActionError(null);
    try {
      const file = await exportTechnicalSeo(websiteId, auditId, exportParams);
      saveBlob(file.blob, file.filename);
      setNotice(`Export ready: ${file.filename}.`);
    } catch (e) {
      setActionError(technicalExportErrorMessage(e));
    } finally {
      exportInFlight.current = false;
      setExporting(false);
    }
  };

  const loadingSummary = summary.loading && !summary.data;
  const liveText = loadingSummary ? 'Loading technical SEO results.' : run && evaluating ? `Rule evaluation ${evaluationLabel(run.status)}.` : '';
  const runButton = (
    <Button
      variant="primary"
      className="so-onpage__btn so-onpage__btn--primary"
      disabled={!auditId || busy || evaluating || !auditCompleted || !verified}
      onClick={() => void requestRun()}
    >
      <Play size={12} />{busy ? 'Starting…' : evaluating ? 'Evaluation in progress' : 'Run Rule Engine'}
    </Button>
  );

  return (
    <div className="so-onpage so-crawl so-pf so-tech">
      <OnPageHeader websiteId={websiteId} />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-pf__head">
              <h2 className="so-pf__title">Technical SEO &amp; Indexability Rule Engine</h2>
              <p className="so-text-muted mb-0">Run rule-based checks to identify technical SEO and indexability issues with evidence and remediation.</p>
            </div>

            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => update({ auditId: id, page: undefined })} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll} disabled={!auditId || summary.loading}>
                  <RefreshCw size={16} />Refresh
                </Button>
                {runButton}
                <Button className="so-onpage__btn" onClick={() => setShowRules(true)}><Layers size={16} />Rules</Button>
                <Button className="so-onpage__btn" onClick={() => void requestExport()} disabled={!auditId || exporting || run?.status !== 'Completed' || !exportParams}
                  title={exportParams ? undefined : EXPORT_UNAVAILABLE_TEXT}>
                  <Download size={16} />{exporting ? 'Preparing…' : 'Export CSV'}
                </Button>
              </div>
            </div>

            <p className="visually-hidden" role="status" aria-live="polite">{liveText}</p>
            {!verified && <Alert variant="info">Verify ownership of this website before running the rule engine.</Alert>}
            {notice && <Alert variant="success">{notice}</Alert>}
            {actionError && <Alert variant="error">{actionError}</Alert>}

            {audits.loading && !audits.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}
            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}

            {audits.data && items.length === 0 && (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No completed audit available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before running the technical SEO rules.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            )}

            {audit && (
              <>
                {audit.status !== 'Completed' && <Alert variant="info">This audit is {(audit.status ?? 'not completed').toLowerCase()}. The rule engine runs on completed audits.</Alert>}
                {summary.error && <Alert variant="error">{summary.error} <Button type="button" onClick={() => summary.reload()}>Retry</Button></Alert>}
                {run && evaluating && <Alert variant="info">Rule evaluation is {run.status === 'Queued' ? 'queued' : 'running'}. Results update automatically.</Alert>}
                {run?.status === 'Failed' && <Alert variant="error">{FAILED_EVALUATION_TEXT}</Alert>}

                {loadingSummary && <div className="so-skeleton" role="status" aria-label="Loading technical SEO results" />}

                {run?.status === 'NotEvaluated' && (
                  <Card>
                    <div className="so-empty">
                      <div className="so-empty__title">Rules have not been evaluated for this audit</div>
                      <div className="so-text-muted mb-2">Run the rule engine to find technical SEO and indexability issues.</div>
                      {runButton}
                    </div>
                  </Card>
                )}

                {run?.status === 'Completed' && (
                  <>
                    <TechnicalStatCards summary={run} loading={loadingSummary} />
                    <TechnicalAnalytics summary={run} loading={loadingSummary} error={null} onCategory={selectCategory} />
                    <TechnicalTabs
                      key={`${audit.jobId}:${version}`}
                      active={tab}
                      onSelect={selectTab}
                      rulesCount={run.rulesEvaluated}
                      categories={run.categories.map((c) => c.category)}
                      websiteId={website.id}
                      auditId={audit.jobId}
                      params={params}
                      update={update}
                    />
                  </>
                )}

                <div className="so-crawl__row so-tech__history">
                  <RecentAuditRuns runs={runs.data} loading={runs.loading && !runs.data} error={runs.data ? null : runs.error} selectedAuditId={auditId} onSelect={(id) => update({ auditId: id, ...clear })} />
                  <RuleTrendChart points={trends.data} loading={trends.loading && !trends.data} error={trends.data ? null : trends.error} />
                </div>
              </>
            )}

            {showRules && <RulesDialog websiteId={website.id} canEdit={canEdit} onClose={() => setShowRules(false)} onChanged={() => setVersion((v) => v + 1)} />}
          </>
        )}
      </WebsiteGate>
    </div>
  );
}
