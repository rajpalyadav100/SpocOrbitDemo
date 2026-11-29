import { useCallback, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Plus, RefreshCw } from '../../components/icons';
import { newIdempotencyKey } from '../../api/verificationApi';
import { getCrawlHistory } from '../../api/crawlApi';
import { generateRuleRecommendations } from '../../api/recommendationsApi';
import type { RecTabKey } from '../../types/recommendations';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { CRAWL_DISCOVERY_PATH, ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { canChangeStatus } from './linksImages/lib';
import { AuditSelector } from './pageFacts/AuditSelector';
import { AiAssistantTab } from './recommendations/AiAssistantTab';
import { AiUsageTab } from './recommendations/AiUsageTab';
import { ConfirmDialog } from './recommendations/ConfirmDialog';
import { ListTab } from './recommendations/ListTab';
import { OverviewTab } from './recommendations/OverviewTab';
import { RecTabs } from './recommendations/RecTabs';
import { SettingsTab } from './recommendations/SettingsTab';
import { VersionsTab } from './recommendations/VersionsTab';
import { REC_TABS, REC_TAB_PARAM_KEYS, isRecTab, recNewPath } from './recommendations/lib';
import { useRecAction } from './recommendations/useRecAction';
import { useUnsavedGuard } from './recommendations/useUnsavedGuard';

// Module-level so `useWebsiteData` gets a stable fetcher. An audit is a crawl job, so audits come from the crawl history.
const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

/**
 * FE-ON-011: On-Page SEO -> Page Optimization Recommendations. Page-local data (no Redux slice); website, audit, tab and filters live in the URL.
 * Approving or dismissing a recommendation only changes its status in SpocOrbit; nothing here edits website content.
 */
export function RecommendationsPage() {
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

  const tabParam = params.get('tab');
  const tab: RecTabKey = isRecTab(tabParam) ? tabParam : 'overview';
  const clear = Object.fromEntries(REC_TAB_PARAM_KEYS.map((k) => [k, undefined]));

  // Bumped after any change so the overview, list and versions read the backend again; nothing is patched locally.
  const [version, setVersion] = useState(0);
  const onChanged = useCallback(() => setVersion((v) => v + 1), []);

  const [settingsDirty, setSettingsDirty] = useState(false);
  const guard = useUnsavedGuard(settingsDirty);
  const selectTab = (t: RecTabKey) => guard.confirmThen(() => update({ ...clear, tab: t }));

  const [generating, setGenerating] = useState(false);
  const [generateKey, setGenerateKey] = useState(() => newIdempotencyKey());
  const generate = useRecAction(onChanged);
  const confirmGenerate = async () => {
    if (!websiteId || !auditId) return;
    if (await generate.run(() => generateRuleRecommendations(websiteId, auditId, generateKey), 'Rule-based recommendations generated.')) {
      setGenerating(false);
      setGenerateKey(newIdempotencyKey());
    }
  };

  const canWrite = canChangeStatus(roles ?? []);
  const needsAudit = tab === 'overview' || tab === 'list';

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km so-rec">
      <OnPageHeader
        websiteId={websiteId}
        title="Page Optimization Recommendations"
        description="Actionable, rule-based and AI-assisted recommendations to improve page SEO."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Recommendations' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={(id) => guard.confirmThen(() => selectWebsite(id))} />
              {audit && <AuditSelector runs={items} value={audit.jobId} onChange={(id) => guard.confirmThen(() => update({ auditId: id, ...clear }))} />}
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={() => { audits.reload(); onChanged(); }} disabled={audits.loading}><RefreshCw size={16} />Refresh</Button>
                {canWrite && <Link to={recNewPath(website.id, auditId)} className="btn so-btn so-onpage__btn"><Plus size={16} />Create Recommendation</Link>}
                {canWrite && auditId && (
                  <Button variant="primary" className="so-onpage__btn so-onpage__btn--primary" onClick={() => { generate.clearError(); setGenerating(true); }}>Generate Recommendations</Button>
                )}
              </div>
            </div>

            {audits.error && <Alert variant="error">{audits.error} <Button type="button" onClick={() => audits.reload()}>Retry</Button></Alert>}
            {audits.loading && !audits.data && <div className="so-skeleton" role="status" aria-label="Loading audit runs" />}

            {needsAudit && audits.data && items.length === 0 ? (
              <Card>
                <div className="so-empty">
                  <div className="so-empty__title">No completed audit available</div>
                  <div className="so-text-muted mb-2">Complete a crawl before generating recommendations.</div>
                  <Link to={withWebsite(CRAWL_DISCOVERY_PATH, website.id)} className="btn so-btn so-btn-primary">Go to Crawl &amp; Discovery</Link>
                </div>
              </Card>
            ) : (
              (!needsAudit || audit) && (
                <RecTabs label="Recommendations" idPrefix="rec" tabs={REC_TABS} active={tab} onSelect={selectTab}>
                  {tab === 'overview' && <OverviewTab websiteId={website.id} auditId={auditId} version={version} onOpenUsage={() => selectTab('usage')} onGenerate={() => setGenerating(true)} />}
                  {tab === 'list' && <ListTab websiteId={website.id} auditId={auditId} params={params} update={update} tableVersion={version} canCreate={canWrite} canBulk={canWrite} onChanged={onChanged} />}
                  {tab === 'assistant' && <AiAssistantTab websiteId={website.id} auditId={auditId} onOpenUsage={() => selectTab('usage')} />}
                  {tab === 'versions' && <VersionsTab websiteId={website.id} auditId={auditId} params={params} update={update} version={version} onChanged={onChanged} />}
                  {tab === 'usage' && <AiUsageTab websiteId={website.id} params={params} update={update} />}
                  {tab === 'settings' && <SettingsTab websiteId={website.id} onDirtyChange={setSettingsDirty} />}
                </RecTabs>
              )
            )}
          </>
        )}
      </WebsiteGate>

      {generating && (
        <ConfirmDialog title="Generate recommendations?" confirmLabel="Generate" busyLabel="Generating…" busy={generate.busy} error={generate.error}
          onConfirm={() => void confirmGenerate()} onClose={() => setGenerating(false)}>
          <p>Rule-based recommendations are created from the selected audit. Existing recommendations are kept. Your live website is not changed.</p>
        </ConfirmDialog>
      )}
      {guard.dialog}
    </div>
  );
}
