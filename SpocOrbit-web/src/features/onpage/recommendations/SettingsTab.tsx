import { useEffect, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Field } from '../../../components/Field';
import { getRecommendationSettings, saveRecommendationSettings } from '../../../api/recommendationsApi';
import type { RecPriority, RecSettings, RecStatus } from '../../../types/recommendations';
import { useRequest } from '../pageFacts/hooks';
import { CheckboxField, SelectField } from './formControls';
import { REC_PRIORITIES, REC_STATUSES, opts } from './lib';
import { useAssignees } from './useAssignees';
import { useRecAction } from './useRecAction';

// FE-ON-011.8: recommendation and AI settings. The limits and the model list come from the server (plan ceiling, AI Gateway); no provider keys or secrets exist here.
// The form reports unsaved changes to the page so leaving the tab asks first.

interface Errors { maxAiPerDay?: string; temperature?: string; allowedModels?: string }

function validate(s: RecSettings): Errors {
  const e: Errors = {};
  if (!Number.isInteger(s.maxAiPerDay) || s.maxAiPerDay < 0) e.maxAiPerDay = 'Enter a whole number, 0 or more.';
  else if (s.maxAiPerDayLimit !== null && s.maxAiPerDay > s.maxAiPerDayLimit) e.maxAiPerDay = `Your plan allows at most ${s.maxAiPerDayLimit} per day.`;
  if (!(s.temperature >= 0 && s.temperature <= 1)) e.temperature = 'Enter a value between 0 and 1.';
  if (s.enableAi && s.allowedModels.length === 0) e.allowedModels = 'Select at least one model.';
  return e;
}

export function SettingsTab({ websiteId, onDirtyChange }: { websiteId: string; onDirtyChange: (dirty: boolean) => void }) {
  const req = useRequest(`settings|${websiteId}`, (signal) => getRecommendationSettings(websiteId, signal));
  const [saved, setSaved] = useState<RecSettings | null>(null);
  const [draft, setDraft] = useState<RecSettings | null>(null);
  const [errors, setErrors] = useState<Errors>({});
  const action = useRecAction();
  const assignees = useAssignees(saved?.supportsAssignee ?? false);

  useEffect(() => {
    if (req.data) {
      setSaved(req.data);
      setDraft(req.data);
    }
  }, [req.data]);

  const dirty = !!saved && !!draft && JSON.stringify(saved) !== JSON.stringify(draft);
  useEffect(() => {
    onDirtyChange(dirty);
    return () => onDirtyChange(false);
  }, [dirty, onDirtyChange]);

  if (req.loading && !draft) return <div className="so-skeleton" role="status" aria-label="Loading settings" />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!draft) return null;

  const set = <K extends keyof RecSettings>(key: K, value: RecSettings[K]) => setDraft((d) => (d ? { ...d, [key]: value } : d));
  const readOnly = !draft.canEdit || action.busy;

  const submit = async () => {
    const e = validate(draft);
    setErrors(e);
    if (Object.keys(e).length > 0) return;
    await action.run(async () => {
      const result = await saveRecommendationSettings(websiteId, draft);
      setSaved(result);
      setDraft(result);
    }, 'Settings saved.');
  };

  return (
    <form noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }}>
      {!draft.canEdit && <Alert variant="info">You can view these settings but you do not have permission to change them.</Alert>}
      {action.error && <Alert variant="error">{action.error}</Alert>}

      <Card>
        <h3 className="so-card__title">General Settings</h3>
        <CheckboxField label="Enable rule-based recommendations" name="setRules" checked={draft.enableRules} onChange={(v) => set('enableRules', v)} disabled={readOnly} />
        <CheckboxField label="Enable AI-assisted suggestions" name="setAi" checked={draft.enableAi} onChange={(v) => set('enableAi', v)} disabled={readOnly} />
        <div className="so-rec__row2">
          <SelectField label="Default recommendation status" name="setStatus" value={draft.defaultStatus} options={opts(REC_STATUSES)} onChange={(v) => set('defaultStatus', v as RecStatus)} disabled={readOnly} />
          <SelectField label="Default priority for new recommendations" name="setPriority" value={draft.defaultPriority} options={opts(REC_PRIORITIES)} onChange={(v) => set('defaultPriority', v as RecPriority)} disabled={readOnly} />
        </div>
        {draft.supportsAssignee && (
          <SelectField label="Default assignee" name="setAssignee" value={draft.defaultAssigneeId ?? ''} blank="Unassigned" options={assignees}
            onChange={(v) => set('defaultAssigneeId', v || null)} disabled={readOnly} />
        )}
        {draft.supportsFixTask && <CheckboxField label="Create Fix Task by default" name="setFixTask" checked={draft.createFixTaskByDefault} onChange={(v) => set('createFixTaskByDefault', v)} disabled={readOnly} />}
        <CheckboxField label="Show AI usage on recommendation pages" name="setShowUsage" checked={draft.showAiUsage} onChange={(v) => set('showAiUsage', v)} disabled={readOnly} />
      </Card>

      <Card>
        <h3 className="so-card__title">AI Configuration</h3>
        <Field label="Maximum AI usage per day" name="setMaxAi" type="number" value={String(draft.maxAiPerDay)} error={errors.maxAiPerDay} disabled={readOnly}
          hint={draft.maxAiPerDayLimit !== null ? `Plan limit: ${draft.maxAiPerDayLimit} per day.` : undefined} onChange={(e) => set('maxAiPerDay', e.target.value === '' ? Number.NaN : Number(e.target.value))} />
        <fieldset className="so-km__group" disabled={readOnly}>
          <legend className="so-km__legend">Allowed AI models</legend>
          {draft.availableModels.length === 0 && <p className="so-text-muted">Unavailable: no models were returned.</p>}
          {draft.availableModels.map((m) => (
            <CheckboxField key={m} label={m} name={`setModel-${m}`} checked={draft.allowedModels.includes(m)}
              onChange={(v) => set('allowedModels', v ? [...draft.allowedModels, m] : draft.allowedModels.filter((x) => x !== m))} disabled={readOnly} />
          ))}
          {errors.allowedModels && <div className="so-field-error" role="alert">{errors.allowedModels}</div>}
        </fieldset>
        <Field label="Temperature (0 to 1)" name="setTemp" type="number" value={String(draft.temperature)} error={errors.temperature} disabled={readOnly}
          onChange={(e) => set('temperature', e.target.value === '' ? Number.NaN : Number(e.target.value))} />
        <CheckboxField label="Include page facts in prompts" name="setFacts" checked={draft.includePageFacts} onChange={(v) => set('includePageFacts', v)} disabled={readOnly} />
      </Card>

      <div className="so-rec__btnrow">
        <Button type="submit" variant="primary" disabled={readOnly || !dirty}>{action.busy ? 'Saving…' : 'Save Settings'}</Button>
        <Button type="button" disabled={action.busy || !dirty} onClick={() => { setDraft(saved); setErrors({}); }}>Reset Changes</Button>
      </div>
    </form>
  );
}
