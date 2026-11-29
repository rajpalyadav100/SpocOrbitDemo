import { useEffect, useState, type FormEvent } from 'react';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { Field } from '../../../../components/Field';
import { createFixPlanItem, updateFixPlanItem } from '../../../../api/performanceFixApi';
import type { FixPlanDetail, FixPlanItem } from '../../../../types/performanceFix';
import { SelectField, TextAreaField } from '../../recommendations/formControls';
import { usePerfAction } from '../usePerfAction';
import { fixErrorMessage, FIX_METRIC_OPTIONS, FIX_PRIORITY_OPTIONS, FIX_STATUS_OPTIONS, toItemInput, validateItem, type ItemErrors, type ItemValues } from './lib';

// FE-ON-012-F2.4: add / edit one checklist item. Related recommendations are limited to this plan's page. Server validation errors are shown as returned.
// Edits send the item's ETag; a concurrent change comes back as a conflict message and the caller reloads the latest checklist.

interface Props {
  websiteId: string;
  plan: FixPlanDetail;
  /** Null = add. */
  item: FixPlanItem | null;
  onDirtyChange: (dirty: boolean) => void;
  onSaved: () => void;
  onClose: () => void;
}

const initial = (item: FixPlanItem | null): ItemValues => ({
  title: item?.title ?? '', recommendationId: item?.recommendationId ?? '', metric: item?.metric ?? 'Other', priority: item?.priority ?? 'Medium', effort: item?.effort ?? 'Medium',
  instructions: item?.instructions ?? '', assignedUserId: item?.assignedUserId ?? '', status: item?.status ?? 'Pending', notes: item?.notes ?? '',
});

export function ChecklistItemForm({ websiteId, plan, item, onDirtyChange, onSaved, onClose }: Props) {
  const [values, setValues] = useState<ItemValues>(() => initial(item));
  const [errors, setErrors] = useState<ItemErrors>({});
  const action = usePerfAction(undefined, fixErrorMessage);
  const set = <K extends keyof ItemValues>(k: K, v: ItemValues[K]) => { setValues((p) => ({ ...p, [k]: v })); onDirtyChange(true); };
  useEffect(() => () => onDirtyChange(false), [onDirtyChange]);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    const found = validateItem(values);
    setErrors(found);
    if (Object.keys(found).length > 0) return;
    const ok = await action.run(async () => {
      if (item) await updateFixPlanItem(websiteId, plan.id, item.id, toItemInput(values), item.eTag);
      else await createFixPlanItem(websiteId, plan.id, toItemInput(values));
    }, item ? 'Task updated.' : 'Task added.');
    if (ok) { onDirtyChange(false); onSaved(); }
  };

  return (
    <Card>
      <h3 className="so-card__title" id="so-fp-item-title">{item ? 'Edit Task' : 'Add Task'}</h3>
      <form noValidate onSubmit={(e) => void submit(e)} aria-labelledby="so-fp-item-title" className="so-fp__form">
        {action.error && <Alert variant="error">{action.error}</Alert>}
        <Field label="Task Title" name="itemTitle" value={values.title} required error={errors.title} onChange={(e) => set('title', e.target.value)} />
        <div className="so-fp__formgrid">
          <SelectField label="Related Recommendation" name="itemRec" value={values.recommendationId} blank="None" options={plan.recommendations.map((r) => ({ value: r.id, label: r.title }))}
            onChange={(v) => {
              const rec = plan.recommendations.find((r) => r.id === v);
              setValues((p) => ({ ...p, recommendationId: v, ...(rec ? { metric: rec.metric, priority: rec.priority } : {}) }));
              onDirtyChange(true);
            }} />
          <SelectField label="Related Metric" name="itemMetric" value={values.metric} options={FIX_METRIC_OPTIONS} onChange={(v) => set('metric', v as ItemValues['metric'])} />
          <SelectField label="Priority" name="itemPriority" value={values.priority} options={FIX_PRIORITY_OPTIONS} onChange={(v) => set('priority', v as ItemValues['priority'])} />
          <SelectField label="Effort Estimate" name="itemEffort" value={values.effort} options={FIX_PRIORITY_OPTIONS} onChange={(v) => set('effort', v as ItemValues['effort'])} />
          <SelectField label="Status" name="itemStatus" value={values.status} options={FIX_STATUS_OPTIONS} error={errors.status} onChange={(v) => set('status', v as ItemValues['status'])} />
          {plan.assignmentSupported && (
            <SelectField label="Assigned User" name="itemAssignee" value={values.assignedUserId} blank="Unassigned" options={plan.assignableUsers.map((u) => ({ value: u.id, label: u.name }))}
              onChange={(v) => set('assignedUserId', v)} />
          )}
        </div>
        <TextAreaField label="Implementation Instructions" name="itemInstructions" value={values.instructions} rows={4} maxLength={4000} error={errors.instructions} onChange={(v) => set('instructions', v)} />
        <TextAreaField label="Implementation Notes" name="itemNotes" value={values.notes} rows={3} maxLength={2000} error={errors.notes} onChange={(v) => set('notes', v)} />
        <div className="so-rec__btnrow">
          <Button type="submit" variant="primary" disabled={action.busy}>{action.busy ? 'Saving…' : 'Save'}</Button>
          <Button type="button" onClick={onClose} disabled={action.busy}>Cancel</Button>
        </div>
      </form>
    </Card>
  );
}
