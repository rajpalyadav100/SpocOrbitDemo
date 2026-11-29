import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Play, RefreshCw } from '../../components/icons';
import { httpStatusOf, newIdempotencyKey } from '../verification/lib';
import { getCrawlHistory } from '../../api/crawlApi';
import { getExtractionSummary, getPageFactsOverview, startExtraction } from '../../api/pageFactsApi';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditSelector } from './pageFacts/AuditSelector';
import { useRequest } from './pageFacts/hooks';
import { ExtractionCoverage, ExtractionStatCards, OtherElementsCard, PageFactsOverviewCard } from './pageFacts/PageFactsSummary';
import { PageFactsTabs } from './pageFacts/PageFactsTabs';
import { TAB_PARAM_KEYS, extractionErrorMessage, isFactsTab, isRunActive, runStatusLabel, type FactsTab } from './pageFacts/lib';

const POLL_MS = 8000;

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so runs come from the crawl history.
const fetchRuns = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

/** DG-ON-003-FE: On-Page SEO -> Page Facts. Page-local data (no Redux slice); website/audit/tab/filters live in the URL. */
export function PageFactsPage() {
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

  const runs = useWebsiteData(websiteId, fetchRuns);
  const items = runs.data?.items ?? [];
  const urlAudit = params.get('auditId');
  const audit = items.find((i) => i.jobId.toLowerCase() === urlAudit?.toLowerCase()) ?? items[0];
  const auditId = audit?.jobId;

  // Latest audit by default; write the resolved one to the URL so it survives reload and sharing.
  useEffect(() => {
    if (auditId && urlAudit !== auditId) update({ auditId }, true);
  }, [auditId, urlAudit, update]);

  const summaryKey = websiteId && auditId ? `${websiteId}|${auditId}` : null;
  const summary = useRequest(summaryKey, () => getExtractionSummary(websiteId!, auditId!));
  const overview = useRequest(summaryKey, () => getPageFactsOverview(websiteId!, auditId!));
  // For the change pills on the stat cards: the nearest older run of this website that actually has extraction data
  // (up to 8 older runs are tried; runs that were never extracted or fail to load are skipped). None found = no pills.
  const at = items.findIndex((i) => i.jobId === auditId);
  const olderIds = at >= 0 ? items.slice(at + 1, at + 9).map((i) => i.jobId) : [];
  const previous = useRequest(websiteId && olderIds.length > 0 ? `prev|${websiteId}|${olderIds.join(',')}` : null, async () => {
    for (const id of olderIds) {
      try {
        const s = await getExtractionSummary(websiteId!, id);
        if (s.status !== 'NotStarted' && s.totalPages - s.pendingPages > 0) return s;
      } catch {
        /* an older run that cannot be read is skipped */
      }
    }
    return null;
  });
  const run = summary.data;
  const active = isRunActive(run?.status);

  const tabParam = params.get('tab');
  const tab: FactsTab = isFactsTab(tabParam) ? tabParam : 'pages';
  const selectTab = (t: FactsTab) => update({ tab: t, ...Object.fromEntries(TAB_PARAM_KEYS.map((k) => [k, undefined])) });

  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  // Bumped to reload the tab data after a refresh or when an extraction finishes.
  const [version, setVersion] = useState(0);
  const inFlight = useRef(false);
  // One key per start attempt: a retry after a failure reuses it so the server can de-duplicate.
  const keyRef = useRef<string | null>(null);

  useEffect(() => {
    setNotice(null);
    setActionError(null);
    keyRef.current = null;
  }, [auditId]);

  // While an extraction is queued/running: refresh the summary and overview. Stops on any terminal status.
  const reloadSummary = summary.reload;
  const reloadOverview = overview.reload;
  useEffect(() => {
    if (!active) return;
    const poll = setInterval(() => { reloadSummary(true); reloadOverview(true); }, POLL_MS);
    return () => clearInterval(poll);
  }, [active, reloadSummary, reloadOverview]);

  // When an extraction finishes, the tables show the new results.
  const wasActive = useRef(false);
  useEffect(() => {
    if (wasActive.current && !active) setVersion((v) => v + 1);
    wasActive.current = active;
  }, [active]);

  const refreshAll = () => {
    setNotice(null);
    setActionError(null);
    runs.reload();
    summary.reload();
    overview.reload();
    setVersion((v) => v + 1);
  };

  // The backend decides eligibility (409 when the audit is not completed or an extraction is already queued).
  const requestStart = async (retryFailedOnly = false) => {
    if (!websiteId || !auditId || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setNotice(null);
    setActionError(null);
    keyRef.current ??= newIdempotencyKey();
    try {
      const result = await startExtraction(websiteId, auditId, keyRef.current, retryFailedOnly);
      keyRef.current = null;
      // The status shown is the one the backend returned.
      setNotice(
        result.status === 'NothingToExtract'
          ? result.message
          : `Extraction request accepted. Status: ${runStatusLabel(result.status)}. ${result.eligiblePages.toLocaleString()} of ${result.totalPages.toLocaleString()} pages queued.`,
      );
      summary.reload(true);
      overview.reload(true);
    } catch (e) {
      setActionError(extractionErrorMessage(e));
      // Already running: pick up its status instead of leaving the page stale.
      if (httpStatusOf(e) === 409) summary.reload(true);
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  };

  const loadingSummary = summary.loading && !summary.data;
  const startButton = (
    <Button
      variant="primary"
      className="so-onpage__btn so-onpage__btn--primary"
      disabled={!auditId || busy || active}
      onClick={() => void requestStart()}
    >
      <Play size={12} />{busy ? 'Starting…' : active ? 'Extraction in progress' : 'Start Extraction'}
    </Button>
  );

  const liveText = loadingSummary ? 'Loading extraction summary.' : active && run ? `Extraction ${runStatusLabel(run.status)}.` : '';

  return (
    <div className="so-onpage so-crawl so-pf">
      <OnPageHeader websiteId={websiteId} />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-pf__head">
              <h2 className="so-pf__title">HTML Extraction &amp; Normalized Page Facts</h2>
              <p className="so-text-muted mb-0">Extract and analyze key page elements (title, meta, headings, links, images, structured data, etc.) from crawled pages.</p>
            </div>

            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => update({ auditId: id, page: undefined })} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll} disabled={!auditId || summary.loading || overview.loading}>
                  <RefreshCw size={16} />Refresh
                </Button>
                {startButton}
              </div>
            </div>

            <p className="visually-hidden" role="status" aria-live="polite">{liveText}</p>
            {notice && <Alert variant="success">{notice}</Alert>}
            {actionError && <Alert variant="error">{actionError}</Alert>}

            {runs.loading && !runs.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}
            {runs.error && (
              <Alert variant="error">{runs.error} <Button type="button" onClick={() => runs.reload()}>Retry</Button></Alert>
            )}

            {runs.data && items.length === 0 && (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No audit runs available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before extracting page facts.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            )}

            {audit && (
              <>
                {summary.error && (
                  <Alert variant="error">{summary.error} <Button type="button" onClick={() => summary.reload()}>Retry</Button></Alert>
                )}
                {run && run.failedPages > 0 && (
                  <Alert variant="error">
                    {run.failedPages.toLocaleString()} {run.failedPages === 1 ? 'page' : 'pages'} failed extraction and {run.failedPages === 1 ? 'is' : 'are'} not counted as extracted. Filter the Pages tab by Status: Failed to review.{' '}
                    <Button type="button" disabled={busy || active} onClick={() => void requestStart(true)}>Retry failed pages</Button>
                  </Alert>
                )}

                {run?.status === 'NotStarted' ? (
                  <Card>
                    <div className="so-empty">
                      <div className="so-empty__title">No extracted page facts yet</div>
                      <div className="so-text-muted mb-2">Start extraction to read titles, headings, links, images and structured data from this audit. Only completed audits can be extracted.</div>
                      {startButton}
                    </div>
                  </Card>
                ) : (
                  <>
                    <ExtractionStatCards summary={run} previous={previous.data} loading={loadingSummary} />
                    <div className="so-crawl__row so-crawl__row--three">
                      <ExtractionCoverage summary={run} loading={loadingSummary} error={summary.data ? null : summary.error} />
                      <PageFactsOverviewCard overview={overview.data} loading={overview.loading && !overview.data} error={overview.data ? null : overview.error} />
                      <OtherElementsCard overview={overview.data} loading={overview.loading && !overview.data} error={overview.data ? null : overview.error} />
                    </div>
                    {run && (
                      <PageFactsTabs
                        key={`${audit.jobId}:${version}`}
                        active={tab}
                        onSelect={selectTab}
                        websiteId={website.id}
                        auditId={audit.jobId}
                        params={params}
                        update={update}
                      />
                    )}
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
