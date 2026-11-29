import { useCallback, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { ArrowLeft, ExternalLink } from '../../components/icons';
import { getPerformancePage } from '../../api/performanceApi';
import { ONPAGE_PATH, pagePath, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { useSelectedWebsite } from './hooks';
import { canChangeStatus } from './linksImages/lib';
import { useRequest } from './pageFacts/hooks';
import { safeHttpUrl } from './pageFacts/lib';
import { RecTabs } from './recommendations/RecTabs';
import { ReauditControl } from './performance/fixplan/ReauditControl';
import { comparisonPath, fixPlansPath, improvementHistoryPath, pageRecsPath } from './performance/fixplan/lib';
import { DetailHistory, DetailIssues, DetailMetrics, DetailOverview, detailContext } from './performance/PageDetailPanels';
import { PerfSkeleton } from './performance/PerfBits';
import { RecommendationsPanel } from './performance/RecommendationsPanel';
import { PERF_DETAIL_TABS, PERF_TAB_PARAM_KEYS, isPerfDetailTab, performancePath, type PerfDetailTabKey } from './performance/lib';

/**
 * FE-ON-012-F1.4: one page's performance. Website, audit and page are in the URL, so Back to Pages and every tab keep the same context.
 * Re-run Audit measures this page only; nothing here changes website content.
 */
export function PerformanceDetailPage() {
  const { pageId = '' } = useParams();
  const { websites, status, error: websitesError, website, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const [params, setParams] = useSearchParams();
  const auditId = params.get('auditId') ?? undefined;
  const tabParam = params.get('tab');
  const tab: PerfDetailTabKey = isPerfDetailTab(tabParam) ? tabParam : 'overview';
  const [version, setVersion] = useState(0);

  /** Merges a patch into the query string; `undefined` removes a key. Changing the tab drops the filters the previous tab owned. */
  const update = useCallback(
    (patch: Record<string, string | undefined>, replace = false) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        if ('tab' in patch) for (const k of PERF_TAB_PARAM_KEYS) next.delete(k);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined || (k === 'tab' && v === 'overview')) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }, { replace }),
    [setParams],
  );

  const onFinished = useCallback(() => setVersion((v) => v + 1), []);

  const req = useRequest(websiteId ? `pdetail|${websiteId}|${pageId}|${auditId ?? ''}|${version}` : null, (signal) => getPerformancePage(websiteId!, pageId, auditId, signal), true);
  const detail = req.data;
  const canWrite = canChangeStatus(roles ?? []);
  const external = detail ? safeHttpUrl(detail.url) : null;

  const tabs = PERF_DETAIL_TABS.map((t) => ({
    key: t.key,
    label: detail && t.key === 'issues' ? `Issues (${detail.issueCount})` : detail && t.key === 'recommendations' ? `Recommendations (${detail.recommendationCount})` : t.label,
  }));

  const backTo = websiteId ? performancePath(websiteId, auditId, 'pages') : '/on-page-seo/performance';

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km so-rec so-pp">
      <OnPageHeader
        websiteId={websiteId}
        title={detail ? `Page Performance – ${pagePath(detail.url)}` : 'Page Performance'}
        description="Core Web Vitals, issues, recommendations and history for this page."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
          { label: 'Page Detail' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-onpage__toolbar so-pp__toolbar">
              <Link to={backTo} className="btn so-btn so-onpage__btn"><ArrowLeft size={16} />Back to Pages</Link>
              {detail && external && <a href={external} target="_blank" rel="noopener noreferrer" className="so-pp__ext" title={detail.url}>{detail.url} <ExternalLink size={14} aria-hidden="true" /><span className="visually-hidden"> (opens in a new tab)</span></a>}
              {detail && <span className="so-small so-text-muted">{detailContext(detail)}</span>}
              <div className="so-onpage__actions">
                {/* DG-ON-012-F2: fix-plan workflow for this page. Links keep the website and audit in the URL. */}
                <Link to={pageRecsPath(pageId, website.id, auditId)} className="btn so-btn so-onpage__btn">Create Fix Plan</Link>
                <Link to={fixPlansPath(website.id, auditId, { pageId })} className="btn so-btn so-onpage__btn">Fix Plans</Link>
                <Link to={comparisonPath(pageId, website.id, auditId)} className="btn so-btn so-onpage__btn">Compare</Link>
                <Link to={improvementHistoryPath(pageId, website.id, auditId)} className="btn so-btn so-onpage__btn">Improvement History</Link>
                {detail && (
                  <ReauditControl websiteId={website.id} pageId={pageId} pageUrl={detail.url} canWrite={canWrite} onFinished={onFinished}
                    baseline={{ auditId, device: detail.device, source: detail.source, measurementType: detail.measurementType }} />
                )}
              </div>
            </div>

            {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}
            {req.loading && !detail && <PerfSkeleton label="Loading page performance" />}

            {detail && (
              <RecTabs label="Page performance detail" idPrefix="perfd" tabs={tabs} active={tab} onSelect={(t) => update({ tab: t })}>
                {tab === 'overview' && <DetailOverview detail={detail} />}
                {tab === 'metrics' && <DetailMetrics websiteId={website.id} auditId={auditId} pageId={pageId} version={version} />}
                {tab === 'issues' && <DetailIssues websiteId={website.id} auditId={auditId} pageId={pageId} version={version} />}
                {tab === 'recommendations' && <RecommendationsPanel websiteId={website.id} auditId={auditId} pageId={pageId} params={params} update={update} version={version} canWrite={canWrite} />}
                {tab === 'history' && <DetailHistory websiteId={website.id} auditId={auditId} pageId={pageId} version={version} />}
              </RecTabs>
            )}
          </>
        )}
      </WebsiteGate>
    </div>
  );
}
