import { useCallback, useState, type FormEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { Field } from '../../../../components/Field';
import { getFixPlan, getFixPlanProgress, updateFixPlan, updateFixPlanItemStatus } from '../../../../api/performanceFixApi';
import type { FixItemStatus, FixPlanDetail, FixPlanItem } from '../../../../types/performanceFix';
import { ONPAGE_PATH, formatDateTime, formatDateTimeLong, pagePath, withWebsite } from '../../lib';
import { useRequest } from '../../pageFacts/hooks';
import { safeHttpUrl } from '../../pageFacts/lib';
import { TextAreaField } from '../../recommendations/formControls';
import { useUnsavedGuard } from '../../recommendations/useUnsavedGuard';
import { PerfEmpty, PerfSkeleton, PriorityChip } from '../PerfBits';
import { performanceDetailPath, performancePath } from '../lib';
import { usePerfAction } from '../usePerfAction';
import { ChecklistItemForm } from './ChecklistItemForm';
import { BackLink, FixStatusChip, PlanProgressSummary } from './FixPlanBits';
import { FixPlanShell, type FixPlanContext } from './FixPlanShell';
import { ReauditControl } from './ReauditControl';
import { FIX_STATUS_LABEL, FIX_STATUS_OPTIONS, comparisonPath, fixErrorMessage, fixItemPath, fixPlanPath, fixPlansPath, pageRecsPath, parseTargetScore, isFixStatus } from './lib';

// FE-ON-012-F2.3 / F2.4 / F2.7: one fix plan: summary, server-calculated progress, the checklist, and the plan actions.
// Progress and checklist are read from the backend after every change. Status changes send the item's ETag; a concurrent change is reported, never overwritten.

export function FixPlanDetailPage() {
  const { planId = '' } = useParams();
  return (
    <FixPlanShell
      title="Fix Plan"
      description="Checklist and progress for this page's performance improvements."
      crumbs={(websiteId, auditId) => [
        { label: 'Monitoring' },
        { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
        { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
        { label: 'Fix Plans', to: websiteId ? fixPlansPath(websiteId, auditId) : undefined },
        { label: 'Fix Plan Detail' },
      ]}
    >
      {(ctx) => <Body planId={planId} {...ctx} />}
    </FixPlanShell>
  );
}

function PlanEditForm({ websiteId, plan, onSaved, onClose }: { websiteId: string; plan: FixPlanDetail; onSaved: () => void; onClose: () => void }) {
  const [name, setName] = useState(plan.name);
  const [target, setTarget] = useState(plan.targetScore === null ? '' : String(plan.targetScore));
  const [description, setDescription] = useState(plan.description ?? '');
  const [errors, setErrors] = useState<{ name?: string; target?: string }>({});
  const action = usePerfAction(onSaved);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const t = parseTargetScore(target);
    const found = { name: name.trim() ? (name.trim().length > 120 ? 'Use 120 characters or fewer.' : undefined) : 'Enter a plan name.', target: t.error };
    setErrors(found);
    if (found.name || found.target) return;
    if (await action.run(() => updateFixPlan(websiteId, plan.id, { name: name.trim(), targetScore: t.value, description: description.trim() || null }), 'Fix plan updated.')) onClose();
  };

  return (
    <Card>
      <h3 className="so-card__title" id="so-fp-plan-edit">Edit Plan</h3>
      <form noValidate onSubmit={(e) => void submit(e)} aria-labelledby="so-fp-plan-edit" className="so-fp__form">
        {action.error && <Alert variant="error">{action.error}</Alert>}
        <Field label="Plan Name" name="editPlanName" value={name} required error={errors.name} onChange={(e) => setName(e.target.value)} />
        <Field label="Target Performance Score (optional)" name="editPlanTarget" type="number" value={target} error={errors.target} onChange={(e) => setTarget(e.target.value)} />
        <TextAreaField label="Description (optional)" name="editPlanDescription" value={description} rows={3} maxLength={1000} onChange={setDescription} />
        <div className="so-rec__btnrow">
          <Button type="submit" variant="primary" disabled={action.busy}>{action.busy ? 'Saving…' : 'Save'}</Button>
          <Button type="button" onClick={onClose} disabled={action.busy}>Cancel</Button>
        </div>
      </form>
    </Card>
  );
}

function Body({ planId, websiteId, auditId }: { planId: string } & FixPlanContext) {
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((v) => v + 1), []);
  const planReq = useRequest(`fplan|${websiteId}|${planId}|${version}`, (signal) => getFixPlan(websiteId, planId, signal), true);
  const progressReq = useRequest(`fpprog|${websiteId}|${planId}|${version}`, (signal) => getFixPlanProgress(websiteId, planId, signal), true);
  const plan = planReq.data;
  const progress = progressReq.data ?? plan;

  const [editor, setEditor] = useState<{ item: FixPlanItem | null } | null>(null);
  const [editingPlan, setEditingPlan] = useState(false);
  const [dirty, setDirty] = useState(false);
  const guard = useUnsavedGuard(dirty);
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [bulk, setBulk] = useState<FixItemStatus>('InProgress');
  const change = usePerfAction(undefined, fixErrorMessage);

  const setStatus = async (item: FixPlanItem, status: FixItemStatus) => {
    if (status === item.status) return;
    await change.run(() => updateFixPlanItemStatus(websiteId, planId, item.id, { status }, item.eTag), `“${item.title}” set to ${FIX_STATUS_LABEL[status]}.`);
    reload(); // success: show the new state; failure (e.g. a conflict): show the latest server state
  };
  const applyBulk = async () => {
    const targets = plan?.items.filter((i) => selected.has(i.id) && i.status !== bulk) ?? [];
    await change.run(async () => { for (const i of targets) await updateFixPlanItemStatus(websiteId, planId, i.id, { status: bulk }, i.eTag); }, 'Selected tasks updated.');
    setSelected(new Set());
    reload();
  };

  const toggle = (id: string) => setSelected((prev) => { const n = new Set(prev); if (n.has(id)) n.delete(id); else n.add(id); return n; });
  const external = plan ? safeHttpUrl(plan.pageUrl) : null;
  const canChange = !!plan?.canChangeStatus;

  return (
    <>
      <div className="so-onpage__toolbar">
        <BackLink to={fixPlansPath(websiteId, auditId)}>Back to Fix Plans</BackLink>
        {plan && (
          <div className="so-onpage__actions">
            {plan.canEdit && <Button type="button" className="so-onpage__btn" onClick={() => setEditingPlan(true)} disabled={editingPlan}>Edit Plan</Button>}
            {plan.canEdit && <Link to={pageRecsPath(plan.pageId, websiteId, auditId, { planId: plan.id })} className="btn so-btn so-onpage__btn">Add Recommendation</Link>}
            <Link to={fixPlanPath(plan.id, websiteId, auditId, 'history')} className="btn so-btn so-onpage__btn">View History</Link>
            <Link to={comparisonPath(plan.pageId, websiteId, auditId, { planId: plan.id, baselineAuditId: plan.baselineAuditId })} className="btn so-btn so-onpage__btn">Compare Performance</Link>
            <ReauditControl websiteId={websiteId} pageId={plan.pageId} pageUrl={plan.pageUrl} planId={plan.id} canWrite={plan.canEdit || plan.canChangeStatus} onFinished={reload}
              baseline={{ auditId: plan.baselineAuditId, label: plan.baselineAuditLabel, device: plan.device, source: plan.source, measurementType: plan.measurementType }} />
          </div>
        )}
      </div>

      {planReq.error && <Alert variant="error">{planReq.error} <Button type="button" onClick={() => planReq.reload()}>Retry</Button></Alert>}
      {planReq.loading && !plan && <PerfSkeleton label="Loading fix plan" />}

      {plan && (
        <>
          <Card>
            <div className="so-pp__cardhead"><h3 className="so-card__title">{plan.name}</h3><span className="so-pp__chip so-pp__chip--none">{plan.status}</span></div>
            {plan.description && <p className="so-rec__text">{plan.description}</p>}
            <dl className="so-rec__facts">
              <div className="so-rec__fact"><dt>Page URL</dt><dd>{external ? <a href={external} target="_blank" rel="noopener noreferrer" title={plan.pageUrl}>{pagePath(plan.pageUrl)}<span className="visually-hidden"> (opens in a new tab)</span></a> : plan.pageUrl}</dd></div>
              <div className="so-rec__fact"><dt>Website</dt><dd>{plan.websiteName}</dd></div>
              <div className="so-rec__fact"><dt>Baseline score</dt><dd>{plan.baselineScore ?? <span className="so-pp__na">Unavailable</span>}</dd></div>
              <div className="so-rec__fact"><dt>Target score</dt><dd>{plan.targetScore ?? 'No target set'}</dd></div>
              <div className="so-rec__fact"><dt>Baseline audit</dt><dd>{plan.baselineAuditLabel}</dd></div>
              <div className="so-rec__fact"><dt>Created by</dt><dd>{plan.createdBy}</dd></div>
              <div className="so-rec__fact"><dt>Created</dt><dd>{formatDateTimeLong(plan.createdAt)}</dd></div>
            </dl>
            <Link to={performanceDetailPath(plan.pageId, websiteId, auditId)}>View page performance</Link>
          </Card>

          {progress && <Card><h3 className="so-card__title">Progress</h3><PlanProgressSummary progress={progress} /></Card>}

          {editingPlan && <PlanEditForm websiteId={websiteId} plan={plan} onSaved={reload} onClose={() => setEditingPlan(false)} />}
          {editor && (
            <ChecklistItemForm websiteId={websiteId} plan={plan} item={editor.item} onDirtyChange={setDirty} onSaved={() => { setEditor(null); reload(); }} onClose={() => guard.confirmThen(() => setEditor(null))} />
          )}

          <Card>
            <div className="so-pp__cardhead">
              <h3 className="so-card__title">Implementation Checklist</h3>
              {plan.canEdit && <Button type="button" variant="primary" onClick={() => guard.confirmThen(() => setEditor({ item: null }))}>Add Task</Button>}
            </div>
            {change.error && <Alert variant="error">{change.error}</Alert>}
            <div className="visually-hidden" aria-live="polite" role="status">{change.busy ? 'Updating task status…' : ''}</div>

            {plan.items.length === 0 ? (
              <PerfEmpty title="No checklist items">{plan.canEdit ? 'Add a task, or add recommendations from the page’s recommendation list.' : 'This plan has no tasks yet.'}</PerfEmpty>
            ) : (
              <>
                {canChange && selected.size > 0 && (
                  <div className="so-fp__selbar">
                    <span><strong>{selected.size}</strong> selected</span>
                    <label className="so-pf__filter"><span>Set status:</span>
                      <select value={bulk} onChange={(e) => isFixStatus(e.target.value) && setBulk(e.target.value)}>{FIX_STATUS_OPTIONS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}</select>
                    </label>
                    <Button type="button" variant="primary" disabled={change.busy} onClick={() => void applyBulk()}>Apply</Button>
                  </div>
                )}
                <div className="so-table-scroll">
                  <table className="so-table so-a11y-table" aria-label="Implementation checklist">
                    <thead>
                      <tr>
                        <th scope="col"><input type="checkbox" aria-label="Select all tasks" disabled={!canChange}
                          checked={selected.size === plan.items.length} onChange={(e) => setSelected(e.target.checked ? new Set(plan.items.map((i) => i.id)) : new Set())} /></th>
                        <th scope="col">Implementation task</th><th scope="col">Recommendation</th><th scope="col">Metric</th><th scope="col">Priority</th><th scope="col">Effort</th>
                        {plan.assignmentSupported && <th scope="col">Assigned</th>}
                        <th scope="col">Status</th><th scope="col">Updated</th><th scope="col">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      {plan.items.map((i) => (
                        <tr key={i.id}>
                          <td data-label="Select"><input type="checkbox" aria-label={`Select task ${i.title}`} disabled={!canChange} checked={selected.has(i.id)} onChange={() => toggle(i.id)} /></td>
                          <td data-label="Task">{i.title}{i.notes && <div className="so-small so-text-muted">Notes: {i.notes}</div>}</td>
                          <td data-label="Recommendation">{i.recommendationTitle ?? '—'}</td>
                          <td data-label="Metric">{i.metric}</td>
                          <td data-label="Priority"><PriorityChip value={i.priority} /></td>
                          <td data-label="Effort">{i.effort}</td>
                          {plan.assignmentSupported && <td data-label="Assigned">{i.assignedUserName ?? 'Unassigned'}</td>}
                          <td data-label="Status">
                            {canChange ? (
                              <select className="so-fp__status-select" aria-label={`Status for ${i.title}`} value={i.status} disabled={change.busy} onChange={(e) => isFixStatus(e.target.value) && void setStatus(i, e.target.value)}>
                                {FIX_STATUS_OPTIONS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
                              </select>
                            ) : <FixStatusChip status={i.status} />}
                          </td>
                          <td data-label="Updated">{formatDateTime(i.updatedAt)}</td>
                          <td data-label="Actions" className="so-table__actions">
                            <Link to={fixItemPath(plan.id, i.id, websiteId, auditId)} aria-label={`Implementation guide for ${i.title}`}>Guide</Link>{' '}
                            {i.recommendationId && <Link to={pageRecsPath(plan.pageId, websiteId, auditId)} aria-label={`View recommendation for ${i.title}`}>Recommendation</Link>}{' '}
                            {plan.canEdit && <Button type="button" onClick={() => guard.confirmThen(() => setEditor({ item: i }))} aria-label={`Edit task ${i.title}`}>Edit</Button>}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </Card>
        </>
      )}
      {guard.dialog}
    </>
  );
}
