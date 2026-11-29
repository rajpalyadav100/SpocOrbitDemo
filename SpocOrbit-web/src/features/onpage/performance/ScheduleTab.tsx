import { useEffect, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { ChipInput } from '../../../components/ChipInput';
import { Field } from '../../../components/Field';
import { ProgressBar } from '../../../components/ProgressBar';
import { PERF_SCHEDULE_ENABLED, getPerformanceSchedule, listPerformancePages, savePerformanceSchedule } from '../../../api/performanceApi';
import type { PerfSchedule } from '../../../types/performance';
import { formatDateTime, pagePath } from '../lib';
import { useRequest } from '../pageFacts/hooks';
import { timezones } from '../auditSchedule/lib';
import { CheckboxField, SelectField } from '../recommendations/formControls';
import { PerfSkeleton } from './PerfBits';
import { REPORT_TYPE_LABEL, perfLabel, validateSchedule, type ScheduleErrors } from './lib';
import { usePerfAction } from './usePerfAction';

// FE-ON-012-F1.7: scheduled performance audits and reports. Shown only when the backend supports it; frequencies, recipients and audit limits are
// the server's plan limits, and the form refuses a value outside them. Sending itself happens on the server.

const DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const REPORT_TYPES = Object.keys(REPORT_TYPE_LABEL);

export function ScheduleTab({ websiteId, auditId, websiteName, onDirtyChange }: { websiteId: string; auditId?: string; websiteName: string; onDirtyChange: (dirty: boolean) => void }) {
  // DG-ON-012: a null key skips the request, so no 404 while the backend has no schedule route.
  const req = useRequest(PERF_SCHEDULE_ENABLED ? `psched|${websiteId}` : null, (signal) => getPerformanceSchedule(websiteId, signal));
  const [saved, setSaved] = useState<PerfSchedule | null>(null);
  const [draft, setDraft] = useState<PerfSchedule | null>(null);
  const [errors, setErrors] = useState<ScheduleErrors>({});
  const action = usePerfAction();
  const needPages = draft?.pageScope === 'Selected';
  const pages = useRequest(needPages ? `psched-pages|${websiteId}|${auditId ?? ''}` : null, (signal) => listPerformancePages(websiteId, { auditId, pageNumber: 1, pageSize: 50 }, signal));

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

  if (!PERF_SCHEDULE_ENABLED) {
    return <Card><div className="so-empty"><div className="so-empty__title">Scheduling is not available yet</div><div className="so-text-muted">Scheduled performance audits will appear here once the service supports them.</div></div></Card>;
  }
  if (req.loading && !draft) return <PerfSkeleton label="Loading schedule" />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!draft) return null;
  if (!draft.supported) {
    return <Card><div className="so-empty"><div className="so-empty__title">Scheduling is not available</div><div className="so-text-muted">Scheduled performance audits are not supported for this website or plan.</div></div></Card>;
  }

  const set = <K extends keyof PerfSchedule>(key: K, value: PerfSchedule[K]) => setDraft((d) => (d ? { ...d, [key]: value } : d));
  const readOnly = !draft.canEdit || action.busy;
  const lim = draft.auditLimit;
  const limitPercent = lim.used !== null && lim.limit ? (lim.used / lim.limit) * 100 : null;

  const submit = async () => {
    const e = validateSchedule(draft);
    setErrors(e);
    if (Object.keys(e).length > 0) return;
    await action.run(async () => {
      const result = await savePerformanceSchedule(websiteId, draft);
      setSaved(result);
      setDraft(result);
    }, 'Schedule saved.');
  };

  return (
    <form noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }}>
      {!draft.canEdit && <Alert variant="info">You can view this schedule but you do not have permission to change it.</Alert>}
      {action.error && <Alert variant="error">{action.error}</Alert>}

      <Card>
        <h3 className="so-card__title">Report Schedule</h3>
        <CheckboxField label="Enable scheduled audit" name="psch-enabled" checked={draft.enabled} onChange={(v) => set('enabled', v)} disabled={readOnly} />
        <div className="so-rec__row2">
          <SelectField label="Frequency" name="psch-freq" value={draft.frequency} error={errors.frequency} disabled={readOnly || !draft.enabled}
            options={draft.allowedFrequencies.map((f) => ({ value: f, label: perfLabel(f) }))} onChange={(v) => set('frequency', v as PerfSchedule['frequency'])} />
          {draft.frequency === 'Weekly' && (
            <SelectField label="Day of week" name="psch-day" value={String(draft.dayOfWeek)} disabled={readOnly || !draft.enabled}
              options={DAYS.map((d, i) => ({ value: String(i), label: d }))} onChange={(v) => set('dayOfWeek', Number(v))} />
          )}
        </div>
        <div className="so-rec__row2">
          <Field label="Time" name="psch-time" type="time" value={draft.time} error={errors.time} disabled={readOnly || !draft.enabled} onChange={(e) => set('time', e.target.value)} />
          <SelectField label="Timezone" name="psch-tz" value={draft.timezone} error={errors.timezone} disabled={readOnly || !draft.enabled}
            options={timezones(draft.timezone).map((t) => ({ value: t, label: t }))} onChange={(v) => set('timezone', v)} />
        </div>
        <div className="so-rec__row2">
          <div className="mb-3"><span className="so-label d-block">Website</span><div>{websiteName}</div></div>
          <SelectField label="Page scope" name="psch-scope" value={draft.pageScope} disabled={readOnly || !draft.enabled}
            options={[{ value: 'All', label: 'All crawled pages' }, { value: 'Selected', label: 'Selected page' }]}
            onChange={(v) => { set('pageScope', v as PerfSchedule['pageScope']); if (v === 'All') set('pageId', null); }} />
        </div>
        {needPages && (
          <SelectField label="Selected page" name="psch-page" value={draft.pageId ?? ''} blank="Choose a page" error={errors.pageId} disabled={readOnly || !draft.enabled}
            hint={pages.loading ? 'Loading pages…' : pages.error ?? undefined}
            options={(pages.data?.items ?? []).map((p) => ({ value: p.pageId, label: pagePath(p.url) }))} onChange={(v) => set('pageId', v || null)} />
        )}
        <SelectField label="Report type" name="psch-type" value={draft.reportType} disabled={readOnly || !draft.enabled}
          options={REPORT_TYPES.map((t) => ({ value: t, label: REPORT_TYPE_LABEL[t] }))} onChange={(v) => set('reportType', v as PerfSchedule['reportType'])} />
        <ChipInput label="Recipients" name="psch-recipients" values={draft.recipients} onChange={(v) => set('recipients', v)} error={errors.recipients} disabled={readOnly || !draft.enabled}
          placeholder="name@example.com" hint={draft.maxRecipients !== null ? `Up to ${draft.maxRecipients} recipients on your plan.` : 'Press Enter or comma to add.'} />
        <CheckboxField label="Include Core Web Vitals summary" name="psch-cwv" checked={draft.includeCwvSummary} onChange={(v) => set('includeCwvSummary', v)} disabled={readOnly || !draft.enabled} />
        <CheckboxField label="Include page-level details" name="psch-details" checked={draft.includePageDetails} onChange={(v) => set('includePageDetails', v)} disabled={readOnly || !draft.enabled} />
      </Card>

      <div className="so-pp__two">
        <Card>
          <h3 className="so-card__title">Run Times</h3>
          <dl className="so-rec__facts">
            <div className="so-rec__fact"><dt>Next run</dt><dd>{draft.enabled ? formatDateTime(draft.nextRunAt) : 'Not scheduled'}</dd></div>
            <div className="so-rec__fact"><dt>Last run</dt><dd>{formatDateTime(draft.lastRunAt)}</dd></div>
          </dl>
        </Card>
        <Card>
          <h3 className="so-card__title">Audit Limits</h3>
          <p>{lim.used === null || lim.limit === null ? <span className="so-pp__na">Unavailable</span> : `${lim.used.toLocaleString()} of ${lim.limit.toLocaleString()} audits used on your plan.`}</p>
          {limitPercent !== null && <ProgressBar label="Audit allowance used" percent={limitPercent} valueText={`${Math.round(limitPercent)} percent of the audit allowance used`} />}
          <p className="so-small so-text-muted">Only the frequencies included in your plan are offered.</p>
        </Card>
      </div>

      <div className="so-rec__btnrow">
        <Button type="submit" variant="primary" disabled={readOnly || !dirty}>{action.busy ? 'Saving…' : 'Save Schedule'}</Button>
        <Button type="button" disabled={action.busy || !dirty} onClick={() => { setDraft(saved); setErrors({}); }}>Cancel</Button>
      </div>
    </form>
  );
}
