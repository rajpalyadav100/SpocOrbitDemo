import { useRef, useState, type FormEvent } from 'react';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { Field } from '../../../../components/Field';
import { listPerformanceAudits } from '../../../../api/performanceApi';
import { createFixPlan } from '../../../../api/performanceFixApi';
import { newIdempotencyKey } from '../../../../api/verificationApi';
import type { PerfRecommendation } from '../../../../types/performance';
import type { FixPlanDetail } from '../../../../types/performanceFix';
import { pagePath } from '../../lib';
import { useRequest } from '../../pageFacts/hooks';
import { SelectField, TextAreaField } from '../../recommendations/formControls';
import { auditLabel } from '../lib';
import { usePerfAction } from '../usePerfAction';
import { PRIORITY_ORDER, countBy, parseTargetScore, toCreateRequest, validateCreatePlan, type CreatePlanErrors } from './lib';

// FE-ON-012-F2.2: Create Fix Plan. The plan belongs to ONE page and ONE baseline audit. Only recommendations of that page can be in it
// (checked again before submit). Creating a plan records tasks only; it never changes the website or deploys anything.

interface Props {
  websiteId: string;
  websiteName: string;
  pageId: string;
  pageUrl: string;
  currentScore: number | null;
  auditId?: string;
  selected: PerfRecommendation[];
  onRemove: (id: string) => void;
  onCancel: () => void;
  onCreated: (plan: FixPlanDetail) => void;
}

export function CreateFixPlanForm({ websiteId, websiteName, pageId, pageUrl, currentScore, auditId, selected, onRemove, onCancel, onCreated }: Props) {
  const audits = useRequest(`fpaudits|${websiteId}`, () => listPerformanceAudits(websiteId));
  const usable = (audits.data ?? []).filter((a) => a.status === 'Completed' || a.status === 'Partial');
  const [name, setName] = useState('');
  const [baseline, setBaseline] = useState(auditId ?? '');
  const [target, setTarget] = useState('');
  const [description, setDescription] = useState('');
  const [errors, setErrors] = useState<CreatePlanErrors>({});
  const key = useRef(newIdempotencyKey());
  const action = usePerfAction();

  const baselineId = baseline || usable[0]?.id || '';
  const baselineAudit = usable.find((a) => a.id === baselineId);
  const targetValue = parseTargetScore(target).value;
  const ids = selected.map((r) => r.id);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const values = { name, baselineAuditId: baselineId, targetScore: target, description, recommendationIds: ids };
    const found = validateCreatePlan(values);
    if (selected.some((r) => r.pageId !== pageId)) found.recommendations = 'A selected recommendation belongs to a different page. Remove it and try again.';
    setErrors(found);
    if (Object.keys(found).length > 0) return;
    await action.run(async () => {
      const plan = await createFixPlan(websiteId, toCreateRequest(values, pageId), key.current);
      key.current = newIdempotencyKey();
      onCreated(plan);
    }, 'Fix plan created.');
  };

  const priorities = countBy(selected.map((r) => r.priority), PRIORITY_ORDER);
  const efforts = countBy(selected.map((r) => r.effort), PRIORITY_ORDER);

  return (
    <Card>
      <h3 className="so-card__title" id="so-fp-create-title">Create Fix Plan</h3>
      <form noValidate onSubmit={(e) => void submit(e)} aria-labelledby="so-fp-create-title" className="so-fp__form">
        {action.error && <Alert variant="error">{action.error}</Alert>}
        <div className="so-fp__formgrid">
          <Field label="Plan Name" name="planName" value={name} required error={errors.name} onChange={(e) => setName(e.target.value)} />
          <Field label="Target Performance Score (optional)" name="planTarget" type="number" value={target} error={errors.targetScore} hint="Whole number from 0 to 100." onChange={(e) => setTarget(e.target.value)} />
          <Field label="Page URL" name="planPageUrl" value={pageUrl} disabled onChange={() => undefined} />
          <Field label="Website" name="planWebsite" value={websiteName} disabled onChange={() => undefined} />
        </div>
        <SelectField label="Baseline Audit" name="planBaseline" value={baselineId} error={errors.baselineAuditId} disabled={audits.loading}
          options={usable.map((a) => ({ value: a.id, label: auditLabel(a) }))} blank={usable.length === 0 ? 'No completed audits' : undefined} onChange={setBaseline} />
        <TextAreaField label="Description (optional)" name="planDescription" value={description} rows={3} maxLength={1000} error={errors.description} onChange={setDescription} />

        <fieldset className="so-fp__selected" aria-describedby={errors.recommendations ? 'planRecs-error' : undefined}>
          <legend className="so-label">Selected Recommendations ({selected.length})</legend>
          {selected.length === 0 && <p className="so-text-muted mb-0">No recommendations selected. Tick “Select for Fix Plan” on at least one recommendation above.</p>}
          {selected.map((r) => (
            <label key={r.id} className="so-rec__check d-flex gap-2">
              <input type="checkbox" checked onChange={() => onRemove(r.id)} /> <span>{r.title} <span className="so-text-muted so-small">({r.metric} · {r.priority} priority)</span></span>
            </label>
          ))}
          {errors.recommendations && <div id="planRecs-error" className="so-field-error" role="alert">{errors.recommendations}</div>}
        </fieldset>

        <section className="so-fp__review" aria-label="Fix plan review">
          <h4 className="so-pp__subtitle">Fix Plan Review</h4>
          <dl className="so-rec__facts">
            <div className="so-rec__fact"><dt>Selected page</dt><dd title={pageUrl}>{pagePath(pageUrl)}</dd></div>
            <div className="so-rec__fact"><dt>Current score</dt><dd>{currentScore === null ? <span className="so-pp__na">Unavailable</span> : currentScore}</dd></div>
            <div className="so-rec__fact"><dt>Baseline audit</dt><dd>{baselineAudit ? auditLabel(baselineAudit) : 'Not selected'}</dd></div>
            <div className="so-rec__fact"><dt>Recommendations</dt><dd>{selected.length}</dd></div>
            <div className="so-rec__fact"><dt>Priority distribution</dt><dd>{priorities.map((p) => `${p.key}: ${p.count}`).join(' · ')}</dd></div>
            <div className="so-rec__fact"><dt>Estimated effort</dt><dd>{efforts.map((p) => `${p.key}: ${p.count}`).join(' · ')}</dd></div>
            {targetValue !== null && <div className="so-rec__fact"><dt>Target score</dt><dd>{targetValue}</dd></div>}
          </dl>
        </section>

        <div className="so-rec__btnrow">
          <Button type="submit" variant="primary" disabled={action.busy}>{action.busy ? 'Saving…' : 'Create Fix Plan'}</Button>
          <Button type="button" onClick={onCancel} disabled={action.busy}>Cancel</Button>
        </div>
      </form>
    </Card>
  );
}
