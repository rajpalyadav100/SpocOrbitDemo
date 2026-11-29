import { useEffect, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Field } from '../../../components/Field';
import { ProgressBar } from '../../../components/ProgressBar';
import { PERF_SETTINGS_ENABLED, getPerformanceSettings, savePerformanceSettings } from '../../../api/performanceApi';
import type { PerfSettings } from '../../../types/performance';
import { formatDateTime } from '../lib';
import { useRequest } from '../pageFacts/hooks';
import { CheckboxField, SelectField } from '../recommendations/formControls';
import { PerfSkeleton } from './PerfBits';
import { perfLabel, validateSettings, type SettingsErrors } from './lib';
import { usePerfAction } from './usePerfAction';

// FE-ON-012-F1.8: performance settings. Limits and the provider status come from the server (plan ceilings); no provider key or secret exists here.
// The form reports unsaved changes to the page so leaving the tab asks first.

export function PerfSettingsTab({ websiteId, onDirtyChange }: { websiteId: string; onDirtyChange: (dirty: boolean) => void }) {
  // DG-ON-012: a null key skips the request, so no 404 while the backend has no settings route.
  const req = useRequest(PERF_SETTINGS_ENABLED ? `pset|${websiteId}` : null, (signal) => getPerformanceSettings(websiteId, signal));
  const [saved, setSaved] = useState<PerfSettings | null>(null);
  const [draft, setDraft] = useState<PerfSettings | null>(null);
  const [errors, setErrors] = useState<SettingsErrors>({});
  const action = usePerfAction();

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

  if (!PERF_SETTINGS_ENABLED) {
    return <Card><div className="so-empty"><div className="so-empty__title">Settings are not available yet</div><div className="so-text-muted">Performance settings will appear here once the service supports them.</div></div></Card>;
  }
  if (req.loading && !draft) return <PerfSkeleton label="Loading settings" />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!draft) return null;

  const set = <K extends keyof PerfSettings>(key: K, value: PerfSettings[K]) => setDraft((d) => (d ? { ...d, [key]: value } : d));
  const readOnly = !draft.canEdit || action.busy;
  const num = (v: string) => (v === '' ? Number.NaN : Number(v));
  const q = draft.provider;
  const quotaPercent = q.quotaUsed !== null && q.quotaLimit ? (q.quotaUsed / q.quotaLimit) * 100 : null;

  const submit = async () => {
    const e = validateSettings(draft);
    setErrors(e);
    if (Object.keys(e).length > 0) return;
    await action.run(async () => {
      const result = await savePerformanceSettings(websiteId, draft);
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
        <CheckboxField label="Enable Page Performance & Core Web Vitals" name="pset-enabled" checked={draft.enabled} onChange={(v) => set('enabled', v)} disabled={readOnly} />
        <CheckboxField label="Enable improvement recommendations" name="pset-recs" checked={draft.recommendationsEnabled} onChange={(v) => set('recommendationsEnabled', v)} disabled={readOnly} />
      </Card>

      <Card>
        <h3 className="so-card__title">Provider &amp; Quotas</h3>
        <dl className="so-rec__facts">
          <div className="so-rec__fact"><dt>Provider</dt><dd>{q.name}</dd></div>
          <div className="so-rec__fact"><dt>Status</dt><dd>{q.status === 'NotConfigured' ? 'Not configured' : q.status}</dd></div>
          <div className="so-rec__fact"><dt>Quota</dt><dd>{q.quotaUsed === null || q.quotaLimit === null ? <span className="so-pp__na">Unavailable</span> : `${q.quotaUsed.toLocaleString()} of ${q.quotaLimit.toLocaleString()} used`}</dd></div>
          <div className="so-rec__fact"><dt>Quota resets</dt><dd>{formatDateTime(q.quotaResetsAt)}</dd></div>
        </dl>
        {quotaPercent !== null && <ProgressBar label="Provider quota used" percent={quotaPercent} valueText={`${Math.round(quotaPercent)} percent of the provider quota used`} />}
        {q.status !== 'Connected' && <Alert variant="info">The performance provider is not connected right now. Audits may fail until it is available.</Alert>}
      </Card>

      <Card>
        <h3 className="so-card__title">Audit &amp; Crawl</h3>
        <div className="so-rec__row2">
          <SelectField label="Default device for audits" name="pset-device" value={draft.defaultDevice}
            options={[{ value: 'Both', label: 'Both (Mobile & Desktop)' }, { value: 'Mobile', label: 'Mobile' }, { value: 'Desktop', label: 'Desktop' }]}
            onChange={(v) => set('defaultDevice', v as PerfSettings['defaultDevice'])} disabled={readOnly} />
          <SelectField label="Default page scope" name="pset-scope" value={draft.defaultPageScope}
            options={[{ value: 'All', label: 'All crawled pages' }, { value: 'Selected', label: 'Selected pages' }]}
            onChange={(v) => set('defaultPageScope', v as PerfSettings['defaultPageScope'])} disabled={readOnly} />
        </div>
        <div className="so-rec__row2">
          <SelectField label="Default audit frequency" name="pset-freq" value={draft.defaultFrequency} error={errors.defaultFrequency}
            options={draft.allowedFrequencies.map((f) => ({ value: f, label: perfLabel(f) }))}
            onChange={(v) => set('defaultFrequency', v as PerfSettings['defaultFrequency'])} disabled={readOnly} />
          <Field label="Crawl limit per run" name="pset-limit" type="number" value={Number.isNaN(draft.crawlLimitPerRun) ? '' : String(draft.crawlLimitPerRun)} error={errors.crawlLimitPerRun} disabled={readOnly}
            hint={draft.crawlLimitMax !== null ? `Plan limit: ${draft.crawlLimitMax.toLocaleString()} pages.` : undefined} onChange={(e) => set('crawlLimitPerRun', num(e.target.value))} />
        </div>
      </Card>

      <Card>
        <h3 className="so-card__title">Notifications &amp; Retention</h3>
        <CheckboxField label="Send audit completion email" name="pset-email" checked={draft.emailOnComplete} onChange={(v) => set('emailOnComplete', v)} disabled={readOnly} />
        <Field label="Audit retention (days)" name="pset-retention" type="number" value={Number.isNaN(draft.retentionDays) ? '' : String(draft.retentionDays)} error={errors.retentionDays} disabled={readOnly}
          hint={draft.retentionMaxDays !== null ? `Plan limit: ${draft.retentionMaxDays} days.` : undefined} onChange={(e) => set('retentionDays', num(e.target.value))} />
      </Card>

      <div className="so-rec__btnrow">
        <Button type="submit" variant="primary" disabled={readOnly || !dirty}>{action.busy ? 'Saving…' : 'Save Settings'}</Button>
        <Button type="button" disabled={action.busy || !dirty} onClick={() => { setDraft(saved); setErrors({}); }}>Reset Changes</Button>
      </div>
    </form>
  );
}
