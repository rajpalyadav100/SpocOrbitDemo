import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Play, RefreshCw } from '../../components/icons';
import { PaidFeatureNotice } from '../../components/PaidFeatureNotice';
import { PAID_FEATURE, usePlanFeature } from '../billing/usePlanFeature';
import { listPerformanceAudits } from '../../api/performanceApi';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { canChangeStatus } from './linksImages/lib';
import { RecTabs } from './recommendations/RecTabs';
import { useUnsavedGuard } from './recommendations/useUnsavedGuard';
import { AuditStatus, PerfAuditSelector, useAuditRun } from './performance/AuditRun';
import { CoreWebVitalsTab } from './performance/CoreWebVitalsTab';
import { OverviewTab } from './performance/OverviewTab';
import { PagesTab } from './performance/PagesTab';
import { PerfSkeleton } from './performance/PerfBits';
import { RecommendationsPanel } from './performance/RecommendationsPanel';
import { ReportsTab } from './performance/ReportsTab';
import { ScheduleTab } from './performance/ScheduleTab';
import { PerfSettingsTab } from './performance/SettingsTab';
import { PERF_TABS, PERF_TAB_PARAM_KEYS, isActiveAudit, isPerfTab, type PerfTabKey } from './performance/lib';

// Module-level so `useWebsiteData` gets a stable fetcher.
const fetchAudits = (websiteId: string) => listPerformanceAudits(websiteId);

/**
 * FE-ON-012-F1: On-Page SEO -> Page Performance & Core Web Vitals. Page-local data (no Redux slice). Website, audit, tab and every filter live in the
 * URL, so the context survives navigation to a page detail and back. Nothing here changes website content.
 */
export function PerformancePage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const [params, setParams] = useSearchParams();

  /** Merges a patch into the query string; `undefined` removes a key. */
  const update = useCallback(
    (patch: Record<string, string | undefined>, replace = false) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        // Changing the tab drops the filters the previous tab owned; website and audit stay.
        if ('tab' in patch) for (const k of PERF_TAB_PARAM_KEYS) next.delete(k);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined || (k === 'tab' && v === 'overview')) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }, { replace }),
    [setParams],
  );

  const audits = useWebsiteData(websiteId, fetchAudits);
  const items = audits.data ?? [];
  const urlAudit = params.get('auditId');
  // The URL's audit, else the latest finished one, else the latest.
  const audit = items.find((a) => a.id.toLowerCase() === urlAudit?.toLowerCase())
    ?? items.find((a) => a.status === 'Completed' || a.status === 'Partial') ?? items[0];
  const auditId = audit?.id;
  useEffect(() => {
    if (auditId && urlAudit !== auditId) update({ auditId }, true);
  }, [auditId, urlAudit, update]);

  const tabParam = params.get('tab');
  const tab: PerfTabKey = isPerfTab(tabParam) ? tabParam : 'overview';

  // Bumped after an audit or a write so every tab reads the backend again; nothing is patched locally.
  const [version, setVersion] = useState(0);
  const reloadAudits = audits.reload;
  const onFinished = useCallback((a: { id: string; status: string }) => {
    reloadAudits(true);
    setVersion((v) => v + 1);
    if (a.status !== 'Failed') update({ auditId: a.id }, true);
  }, [reloadAudits, update]);
  const run = useAuditRun(websiteId, items.find(isActiveAudit)?.id, onFinished);

  const [dirty, setDirty] = useState(false);
  const guard = useUnsavedGuard(dirty);
  const selectTab = (t: PerfTabKey) => guard.confirmThen(() => update({ tab: t }));

  const canWrite = canChangeStatus(roles ?? []);
  // PLAN-FREE-001: measurements use Google PageSpeed (paid); plans without it can still read earlier results.
  const perfLocked = usePlanFeature(PAID_FEATURE.performance).locked;
  const needsAudit = tab !== 'settings' && tab !== 'schedule';

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km so-rec so-pp">
      <OnPageHeader
        websiteId={websiteId}
        title="Page Performance & Core Web Vitals"
        description="Track page performance, Core Web Vitals and real user (field) metrics."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Page Performance' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={(id) => guard.confirmThen(() => selectWebsite(id))} />
              {audit && <PerfAuditSelector audits={items} value={audit.id} onChange={(id) => guard.confirmThen(() => update({ auditId: id }))} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={() => { audits.reload(); setVersion((v) => v + 1); }} disabled={audits.loading}><RefreshCw size={16} />Refresh</Button>
                {canWrite && !perfLocked && (
                  <Button variant="primary" className="so-onpage__btn so-onpage__btn--primary" disabled={run.busy || run.active} onClick={() => void run.start()}>
                    <Play size={16} />{run.busy ? 'Starting…' : run.active ? 'Audit running…' : 'Run Performance Audit'}
                  </Button>
                )}
              </div>
            </div>

            {perfLocked && (
              <PaidFeatureNotice title="Page performance testing">
                Performance tests use Google PageSpeed, a paid third-party service. Upgrade to run new tests; earlier results stay available here.
              </PaidFeatureNotice>
            )}
            <AuditStatus run={run} />
            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}
            {audits.loading && !audits.data && <PerfSkeleton label="Loading audit runs" />}

            {needsAudit && audits.data && items.length === 0 ? (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No performance data yet</div>
                  <div className="so-text-muted">{canWrite && !perfLocked ? 'Run a performance audit to measure page score and Core Web Vitals.' : 'No performance audit has been run for this website yet.'}</div>
                </div>
              </Card>
            ) : (
              (!needsAudit || audit) && (
                <RecTabs label="Page performance sections" idPrefix="perf" tabs={PERF_TABS} active={tab} onSelect={selectTab}>
                  {tab === 'overview' && <OverviewTab websiteId={website.id} auditId={auditId} params={params} update={update} version={version} canWrite={canWrite} />}
                  {tab === 'pages' && <PagesTab websiteId={website.id} auditId={auditId} params={params} update={update} version={version} canWrite={canWrite} />}
                  {tab === 'core-web-vitals' && <CoreWebVitalsTab websiteId={website.id} auditId={auditId} params={params} update={update} version={version} canWrite={canWrite} />}
                  {tab === 'recommendations' && <RecommendationsPanel websiteId={website.id} auditId={auditId} params={params} update={update} version={version} canWrite={canWrite} />}
                  {tab === 'reports' && <ReportsTab websiteId={website.id} auditId={auditId} websiteName={website.name} audits={items} params={params} update={update} version={version} canWrite={canWrite} />}
                  {tab === 'schedule' && <ScheduleTab websiteId={website.id} auditId={auditId} websiteName={website.name} onDirtyChange={setDirty} />}
                  {tab === 'settings' && <PerfSettingsTab websiteId={website.id} onDirtyChange={setDirty} />}
                </RecTabs>
              )
            )}
          </>
        )}
      </WebsiteGate>
      {guard.dialog}
    </div>
  );
}
