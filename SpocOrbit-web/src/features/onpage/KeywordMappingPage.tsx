import { useCallback, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { RefreshCw } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getKeywordMappingSummary } from '../../api/keywordMappingApi';
import type { KmTabKey } from '../../types/keywordMapping';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditSelector } from './pageFacts/AuditSelector';
import { useRequest } from './pageFacts/hooks';
import { canChangeStatus } from './linksImages/lib';
import { KeywordMappingTabs } from './keywordMapping/KeywordMappingTabs';
import { KM_TAB_PARAM_KEYS, isKmTab } from './keywordMapping/lib';

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so audits come from the crawl history.
const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

/** FE-ON-010: On-Page SEO -> Keyword Mapping & Cannibalization. Page-local data (no Redux slice); website, audit, tab and filters live in the URL. */
export function KeywordMappingPage() {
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

  // `version` refetches the summary; `tableVersion` reloads the active table after a mapping change.
  const [version, setVersion] = useState(0);
  const [tableVersion, setTableVersion] = useState(0);
  // The key holds website + audit, so a new selection drops the previous run's numbers instead of showing them as current.
  const summary = useRequest(websiteId && auditId ? `${websiteId}|${auditId}|${version}` : null, (signal) => getKeywordMappingSummary(websiteId!, auditId!, signal));
  const data = summary.data && summary.data.auditId.toLowerCase() === auditId?.toLowerCase() ? summary.data : null;
  const reloadSummary = summary.reload;

  const tabParam = params.get('tab');
  const tab: KmTabKey = isKmTab(tabParam) ? tabParam : 'overview';
  const clear = Object.fromEntries(KM_TAB_PARAM_KEYS.map((k) => [k, undefined]));
  const selectTab = (t: KmTabKey) => update({ ...clear, tab: t });

  // After a saved or removed mapping the backend's numbers and rows are re-read; nothing is patched locally.
  const onChanged = useCallback(() => {
    reloadSummary(true);
    setTableVersion((v) => v + 1);
  }, [reloadSummary]);

  const refreshAll = () => {
    audits.reload();
    setVersion((v) => v + 1);
    setTableVersion((v) => v + 1);
  };

  const canWrite = canChangeStatus(roles ?? []);
  const loadingSummary = summary.loading && !data;

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km">
      <OnPageHeader
        websiteId={websiteId}
        title="Keyword Mapping & Cannibalization"
        description="Manage target keywords for pages and identify keyword cannibalization candidates."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Keyword Mapping' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => update({ auditId: id, ...clear })} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refreshAll} disabled={!auditId || summary.loading}>
                  <RefreshCw size={16} />Refresh
                </Button>
              </div>
            </div>

            <p className="visually-hidden" role="status" aria-live="polite">{loadingSummary ? 'Loading keyword mapping.' : ''}</p>

            {audits.loading && !audits.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}
            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}

            {audits.data && items.length === 0 && (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No completed audit available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before mapping keywords to pages.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            )}

            {audit && (
              <>
                {summary.error && <Alert variant="error">{summary.error} <Button type="button" onClick={() => summary.reload()}>Retry</Button></Alert>}
                {loadingSummary && <div className="so-skeleton" role="status" aria-label="Loading keyword mapping" />}
                {data && (
                  <KeywordMappingTabs
                    key={audit.jobId}
                    active={tab}
                    onSelect={selectTab}
                    summary={data}
                    websiteUrl={website.url}
                    canWrite={canWrite}
                    tableVersion={tableVersion}
                    onChanged={onChanged}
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
      </WebsiteGate>
    </div>
  );
}
