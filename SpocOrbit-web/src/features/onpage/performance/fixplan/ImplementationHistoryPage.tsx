import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { getFixPlan, listFixPlanHistory } from '../../../../api/performanceFixApi';
import { ONPAGE_PATH, formatDateTime, formatDateTimeLong, withWebsite } from '../../lib';
import { FactsPagination, FilterSelect } from '../../pageFacts/Controls';
import { useRequest } from '../../pageFacts/hooks';
import { PerfEmpty, PerfSkeleton } from '../PerfBits';
import { dateOf, perfPageNumber, performancePath } from '../lib';
import { BackLink, FixStatusChip } from './FixPlanBits';
import { FixPlanShell, type FixPlanContext } from './FixPlanShell';
import { ReauditControl } from './ReauditControl';
import { FIX_PAGE_SIZE, FIX_STATUS_LABEL, FIX_STATUS_OPTIONS, comparisonPath, fixPlanPath, fixPlansPath, isFixStatus } from './lib';

// FE-ON-012-F2.6: who changed which task of this plan, and when. Filters (status, user, dates, recommendation) and paging live in the URL.
// The same history is shown as a table and as a timeline; both read the one server response.

export function ImplementationHistoryPage() {
  const { planId = '' } = useParams();
  return (
    <FixPlanShell
      title="Implementation History"
      description="Status changes and notes for this fix plan."
      crumbs={(websiteId, auditId) => [
        { label: 'Monitoring' },
        { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
        { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
        { label: 'Fix Plans', to: websiteId ? fixPlansPath(websiteId, auditId) : undefined },
        { label: 'Implementation History' },
      ]}
    >
      {(ctx) => <Body planId={planId} {...ctx} />}
    </FixPlanShell>
  );
}

function Body({ planId, websiteId, auditId, canWrite, params, update }: { planId: string } & FixPlanContext) {
  const [version, setVersion] = useState(0);
  const planReq = useRequest(`fphplan|${websiteId}|${planId}|${version}`, (signal) => getFixPlan(websiteId, planId, signal), true);
  const rawStatus = params.get('status');
  const status = isFixStatus(rawStatus) ? rawStatus : undefined;
  const userId = params.get('user') ?? undefined;
  const recommendationId = params.get('rec') ?? undefined;
  const from = dateOf(params.get('from'));
  const to = dateOf(params.get('to'));
  const page = perfPageNumber(params);
  const invalidRange = !!from && !!to && from > to;
  const req = useRequest(invalidRange ? null : `fph|${websiteId}|${planId}|${params.toString()}|${version}`, (signal) =>
    listFixPlanHistory(websiteId, planId, { status, userId, recommendationId, from, to, pageNumber: page, pageSize: FIX_PAGE_SIZE }, signal), true);
  const d = req.data;
  const plan = planReq.data;
  const filtered = !!(status || userId || recommendationId || from || to);

  return (
    <>
      <div className="so-onpage__toolbar">
        <BackLink to={fixPlanPath(planId, websiteId, auditId)}>Back to Fix Plan</BackLink>
        {plan && (
          <div className="so-onpage__actions">
            <Link to={comparisonPath(plan.pageId, websiteId, auditId, { planId: plan.id, baselineAuditId: plan.baselineAuditId })} className="btn so-btn so-onpage__btn">Compare Performance</Link>
            <ReauditControl websiteId={websiteId} pageId={plan.pageId} pageUrl={plan.pageUrl} planId={plan.id} canWrite={canWrite && (plan.canEdit || plan.canChangeStatus)} onFinished={() => setVersion((v) => v + 1)}
              baseline={{ auditId: plan.baselineAuditId, label: plan.baselineAuditLabel, device: plan.device, source: plan.source, measurementType: plan.measurementType }} />
          </div>
        )}
      </div>

      <Card>
        <div className="so-pp__filters">
          <FilterSelect label="Status" value={status ?? ''} options={[{ value: '', label: 'All' }, ...FIX_STATUS_OPTIONS]} onChange={(v) => update({ status: v || undefined, page: undefined })} />
          <FilterSelect label="User" value={userId ?? ''} options={[{ value: '', label: 'All' }, ...(d?.users ?? []).map((u) => ({ value: u.id, label: u.name }))]} onChange={(v) => update({ user: v || undefined, page: undefined })} />
          <FilterSelect label="Recommendation" value={recommendationId ?? ''} options={[{ value: '', label: 'All' }, ...(d?.recommendations ?? []).map((r) => ({ value: r.id, label: r.title }))]} onChange={(v) => update({ rec: v || undefined, page: undefined })} />
          <label className="so-pf__filter"><span>From:</span><input type="date" value={from ?? ''} max={to} onChange={(e) => update({ from: e.target.value || undefined, page: undefined })} /></label>
          <label className="so-pf__filter"><span>To:</span><input type="date" value={to ?? ''} min={from} onChange={(e) => update({ to: e.target.value || undefined, page: undefined })} /></label>
          {filtered && <Button type="button" onClick={() => update({ status: undefined, user: undefined, rec: undefined, from: undefined, to: undefined, page: undefined })}>Clear filters</Button>}
        </div>
        {invalidRange && <Alert variant="error">The start date must be on or before the end date.</Alert>}
        {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}
        {req.loading && !d && <PerfSkeleton label="Loading implementation history" />}
        {d && d.items.length === 0 && <PerfEmpty title="No implementation history">{filtered ? 'No changes match these filters.' : 'Changes to this plan’s tasks will appear here.'}</PerfEmpty>}

        {d && d.items.length > 0 && (
          <>
            <ol className="so-fp__timeline" aria-label="Timeline of changes">
              {d.items.map((h) => (
                <li key={h.id} className="so-fp__tl-item">
                  <time dateTime={h.at}>{formatDateTimeLong(h.at)}</time>
                  <div><strong>{h.taskTitle}</strong> — {h.previousStatus ? `${FIX_STATUS_LABEL[h.previousStatus]} → ` : 'Set to '}<FixStatusChip status={h.newStatus} /> by {h.changedBy}</div>
                </li>
              ))}
            </ol>
            <div className="so-table-scroll">
              <table className="so-table so-a11y-table" aria-label="Implementation history">
                <thead><tr><th scope="col">Date</th><th scope="col">Task</th><th scope="col">Recommendation</th><th scope="col">Previous status</th><th scope="col">New status</th><th scope="col">Changed by</th><th scope="col">Notes</th></tr></thead>
                <tbody>
                  {d.items.map((h) => (
                    <tr key={h.id}>
                      <td data-label="Date">{formatDateTime(h.at)}</td>
                      <td data-label="Task">{h.taskTitle}</td>
                      <td data-label="Recommendation">{h.recommendationTitle ?? '—'}</td>
                      <td data-label="Previous status">{h.previousStatus ? FIX_STATUS_LABEL[h.previousStatus] : '—'}</td>
                      <td data-label="New status"><FixStatusChip status={h.newStatus} /></td>
                      <td data-label="Changed by">{h.changedBy}</td>
                      <td data-label="Notes">{h.notes ?? '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <FactsPagination page={page} pageSize={d.pageSize} totalCount={d.totalCount} noun="history entries" onPage={(n) => update({ page: n === 1 ? undefined : String(n) })} />
          </>
        )}
      </Card>
    </>
  );
}
