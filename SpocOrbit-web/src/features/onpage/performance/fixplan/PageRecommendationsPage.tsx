import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { getPerformancePage, listPerformancePageIssues } from '../../../../api/performanceApi';
import { createFixPlanItem } from '../../../../api/performanceFixApi';
import type { PerfRecommendation } from '../../../../types/performance';
import { ONPAGE_PATH, pagePath, withWebsite } from '../../lib';
import { useRequest } from '../../pageFacts/hooks';
import { PerfSkeleton, MetricCard, PriorityChip } from '../PerfBits';
import { RecommendationsPanel } from '../RecommendationsPanel';
import { performanceDetailPath, performancePath } from '../lib';
import { usePerfAction } from '../usePerfAction';
import { CreateFixPlanForm } from './CreateFixPlanForm';
import { BackLink } from './FixPlanBits';
import { FixPlanShell, type FixPlanContext } from './FixPlanShell';
import { fixPlanPath, fixPlansPath } from './lib';

// FE-ON-012-F2.1: recommendations of ONE page, with multi-select into a new fix plan (or, with `?planId=`, into an existing plan as tasks).
// A recommendation of another page can never enter the selection. Nothing here changes the website.

export function PageRecommendationsPage() {
  const { pageId = '' } = useParams();
  return (
    <FixPlanShell
      title="Improvement Recommendations"
      description="Page-specific fixes for this page. Select recommendations to build a fix plan."
      crumbs={(websiteId, auditId) => [
        { label: 'Monitoring' },
        { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
        { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
        { label: 'Recommendations' },
      ]}
    >
      {(ctx) => <Body pageId={pageId} {...ctx} />}
    </FixPlanShell>
  );
}

function Body({ pageId, website, websiteId, auditId, canWrite, params, update }: { pageId: string } & FixPlanContext) {
  const navigate = useNavigate();
  const planId = params.get('planId') ?? undefined;
  const page = useRequest(`fprec|${websiteId}|${pageId}|${auditId ?? ''}`, (signal) => getPerformancePage(websiteId, pageId, auditId, signal), true);
  const issues = useRequest(`fpissues|${websiteId}|${pageId}|${auditId ?? ''}`, (signal) => listPerformancePageIssues(websiteId, pageId, auditId, signal), true);
  const [selected, setSelected] = useState<Map<string, PerfRecommendation>>(new Map());
  const [creating, setCreating] = useState(false);
  const add = usePerfAction();
  const detail = page.data;

  const toggle = (rec: PerfRecommendation) => {
    if (rec.pageId !== pageId) return; // never let another page's recommendation in
    setSelected((prev) => {
      const next = new Map(prev);
      if (next.has(rec.id)) next.delete(rec.id);
      else next.set(rec.id, rec);
      return next;
    });
  };
  const remove = (id: string) => setSelected((prev) => { const next = new Map(prev); next.delete(id); return next; });
  const list = [...selected.values()];

  const addToPlan = () => add.run(async () => {
    // One task per recommendation, in the order selected; the server rejects a recommendation that does not belong to the plan's page.
    for (const r of list) {
      await createFixPlanItem(websiteId, planId!, {
        title: r.title, recommendationId: r.id, metric: r.metric, priority: r.priority, effort: r.effort,
        instructions: r.implementationGuidance, assignedUserId: null, status: 'Pending', notes: null,
      });
    }
    navigate(fixPlanPath(planId!, websiteId, auditId));
  }, 'Recommendations added to the fix plan.');

  return (
    <>
      <div className="so-onpage__toolbar">
        <BackLink to={performanceDetailPath(pageId, websiteId, auditId, 'recommendations')}>Back to Page</BackLink>
        <Link to={fixPlansPath(websiteId, auditId, { pageId })} className="btn so-btn so-onpage__btn">Fix Plans for this page</Link>
      </div>

      {page.error && <Alert variant="error">{page.error} <Button type="button" onClick={() => page.reload()}>Retry</Button></Alert>}
      {page.loading && !detail && <PerfSkeleton label="Loading page performance" />}
      {detail && (
        <Card>
          <h3 className="so-card__title" title={detail.url}>{pagePath(detail.url)}</h3>
          <p className="so-small so-text-muted">{detail.url}</p>
          <div className="so-pp__metrics">
            <MetricCard label="Performance Score" metric={detail.score} />
            <MetricCard label="LCP" metric={detail.lcp} />
            <MetricCard label="INP" metric={detail.inp} />
            <MetricCard label="CLS" metric={detail.cls} />
          </div>
          <h4 className="so-pp__subtitle">Related issues</h4>
          {issues.error && <Alert variant="error">{issues.error}</Alert>}
          {issues.data && issues.data.length === 0 && <p className="so-text-muted mb-0">No performance issues were detected for this page.</p>}
          {issues.data && issues.data.length > 0 && (
            <ul className="so-pp__list">{issues.data.map((i) => <li key={i.id}>{i.title} <span className="so-text-muted">({i.relatedMetric})</span> <PriorityChip value={i.priority} /></li>)}</ul>
          )}
        </Card>
      )}

      {canWrite && (
        <div className="so-fp__selbar" role="status" aria-live="polite">
          <span><strong>{list.length}</strong> recommendation{list.length === 1 ? '' : 's'} selected for this page</span>
          <span className="so-pp__actions">
            {list.length > 0 && <Button type="button" onClick={() => setSelected(new Map())}>Clear selection</Button>}
            {planId ? (
              <Button type="button" variant="primary" disabled={list.length === 0 || add.busy} onClick={() => void addToPlan()}>{add.busy ? 'Adding…' : 'Add to Fix Plan'}</Button>
            ) : (
              <Button type="button" variant="primary" disabled={list.length === 0 || creating} onClick={() => setCreating(true)}>Create Fix Plan</Button>
            )}
          </span>
        </div>
      )}
      {add.error && <Alert variant="error">{add.error}</Alert>}

      {creating && !planId && detail && (
        <CreateFixPlanForm
          websiteId={websiteId} websiteName={website.name} pageId={pageId} pageUrl={detail.url} currentScore={detail.score.value} auditId={auditId}
          selected={list} onRemove={remove} onCancel={() => setCreating(false)}
          onCreated={(plan) => navigate(fixPlanPath(plan.id, websiteId, auditId))}
        />
      )}

      <RecommendationsPanel websiteId={websiteId} auditId={auditId} pageId={pageId} params={params} update={update} version={0} canWrite={canWrite}
        selection={canWrite ? { ids: new Set(selected.keys()), onToggle: toggle } : undefined} />
    </>
  );
}
