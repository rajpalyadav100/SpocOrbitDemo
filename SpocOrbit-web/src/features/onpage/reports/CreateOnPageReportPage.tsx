import { useRef, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Field } from '../../../components/Field';
import { listAuditHistory } from '../../../api/auditMonitoringApi';
import { createOnPageReport, getOnPageReportConfiguration, listOnPageReportTypes, validateOnPageReport } from '../../../api/onPageReportApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { OprFormat, OprSectionKey } from '../../../types/onPageReport';
import { useSelectedWebsite } from '../hooks';
import { ONPAGE_PATH, formatDateTime, withWebsite } from '../lib';
import { OnPageHeader } from '../components/OnPageHeader';
import { WebsiteGate } from '../components/WebsiteGate';
import { WebsiteSelector } from '../components/WebsiteSelector';
import { useRequest } from '../pageFacts/hooks';
import { CheckboxField, SelectField } from '../recommendations/formControls';
import { auditCode } from '../auditMonitoring/lib';
import { CATEGORY_MAX, FORMAT_LABEL, NAME_MAX, isCustom, reportErrorMessage, reportPath, reportsPath, toRequest, validateForm, type FormErrors } from './lib';

interface Draft { name: string; auditRunId: string; reportType: string; sections: OprSectionKey[] | null; format: OprFormat | ''; severity: string; category: string }
const EMPTY: Draft = { name: '', auditRunId: '', reportType: '', sections: null, format: '', severity: '', category: '' };

/**
 * FE-ON-014-F1.2: create a report. Report types, sections and formats are the server's (`types` / `configuration`); the server validates the
 * request again (`validate`) before it is created (answers 202). One Idempotency-Key per form, so a retried submit cannot create a second report.
 * Severity and category are optional report filters applied by the server when the report is generated.
 */
export function CreateOnPageReportPage() {
  const navigate = useNavigate();
  const { websites, status, error, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const types = useRequest('opr-types', (signal) => listOnPageReportTypes(signal));
  const config = useRequest('opr-config', (signal) => getOnPageReportConfiguration(signal));
  const audits = useRequest(websiteId ? `opr-audits|${websiteId}` : null, (signal) => listAuditHistory(websiteId!, { pageNumber: 1, pageSize: 50, status: 'Completed' }, signal));

  const [draft, setDraft] = useState<Draft>(EMPTY);
  const [errors, setErrors] = useState<FormErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [warnings, setWarnings] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const key = useRef(newIdempotencyKey());

  const typeList = types.data ?? [];
  const auditList = audits.data?.items ?? [];
  const type = typeList.find((t) => t.type === draft.reportType) ?? typeList[0];
  // Effective values: what the user chose when it is still valid, otherwise the first offered option.
  const auditRunId = auditList.some((a) => a.snapshotId === draft.auditRunId) ? draft.auditRunId : (auditList[0]?.snapshotId ?? '');
  const formats = (type?.formats ?? []).filter((f) => !config.data || config.data.formats.includes(f));
  const format = draft.format && formats.includes(draft.format) ? draft.format : (formats[0] ?? '');
  const sections = draft.sections ?? type?.defaultSections ?? [];
  const sectionOptions = (config.data?.sections ?? []).filter((s) => type?.sections.includes(s.key));
  const set = (patch: Partial<Draft>) => setDraft((d) => ({ ...d, ...patch }));

  const toggleSection = (k: OprSectionKey, on: boolean) => set({ sections: on ? [...sections, k] : sections.filter((s) => s !== k) });

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (busy || !website || !type) return;
    const form = { name: draft.name, auditRunId, reportType: type.type, sections, format, severity: draft.severity, category: draft.category };
    const found = validateForm(form, type);
    setErrors(found);
    setFormError(null);
    setWarnings([]);
    if (Object.keys(found).length > 0) return;
    const request = toRequest(website.id, form, type);
    setBusy(true);
    try {
      // An invalid configuration is rejected with a 4xx (shown below); a valid one may still carry warnings.
      const result = await validateOnPageReport(request);
      if (!result.valid) {
        setFormError('This report configuration is not valid.');
        return;
      }
      setWarnings(result.warnings);
      const created = await createOnPageReport(request, key.current);
      key.current = newIdempotencyKey();
      navigate(reportPath(created.id, website.id));
    } catch (err) {
      setFormError(reportErrorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  const loadError = types.error ?? config.error ?? audits.error;
  const denied = config.data && !config.data.entitled;

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Create On-Page Report"
        description="Generate a comprehensive or custom On-Page SEO report."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Reports', to: reportsPath(websiteId) }, { label: 'Create Report' }]}
      />
      <WebsiteGate status={status} error={error} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <Card>
            {loadError && <Alert variant="error">{loadError}</Alert>}
            {denied && <Alert variant="error">Your plan does not include On-Page reports. Upgrade your plan to generate them.</Alert>}
            {(types.loading || config.loading) && !loadError && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading report options" />}
            {!denied && type && config.data && (
              <form className="so-am__form" noValidate onSubmit={(e) => void submit(e)}>
                {formError && <Alert variant="error">{formError}</Alert>}
                {warnings.length > 0 && <div className="so-am__warn" role="status">{warnings.join(' ')}</div>}

                <Field label="Report name" name="reportName" value={draft.name} error={errors.name} required
                  hint={`${draft.name.length} / ${NAME_MAX}`} onChange={(e) => set({ name: e.target.value })} />

                <div className="so-am__selects">
                  <WebsiteSelector websites={websites} value={website.id} onChange={(id) => { selectWebsite(id); set({ auditRunId: '' }); }} />
                  <SelectField label="Audit run" name="auditRunId" value={auditRunId} error={errors.auditRunId} disabled={audits.loading}
                    hint={!audits.loading && auditList.length === 0 ? 'This website has no completed audit yet.' : undefined}
                    blank={auditList.length === 0 ? 'No completed audits' : undefined}
                    options={auditList.map((a) => ({ value: a.snapshotId, label: `${a.name || auditCode(a.snapshotId)} · ${formatDateTime(a.completedAt ?? a.startedAt)}` }))}
                    onChange={(v) => set({ auditRunId: v })} />
                </div>

                <fieldset className="so-am__field">
                  <legend className="so-label">Report type</legend>
                  {typeList.map((t) => (
                    <label key={t.type} className="so-rec__check d-block mb-2">
                      <input type="radio" name="reportType" value={t.type} checked={t.type === type.type}
                        onChange={() => set({ reportType: t.type, sections: null, format: '' })} /> <strong>{t.name}</strong>
                      <span className="so-text-muted so-small d-block">{t.description}</span>
                    </label>
                  ))}
                  {errors.reportType && <div className="so-field-error" role="alert">{errors.reportType}</div>}
                </fieldset>

                {isCustom(type) && (
                  <fieldset className="so-am__field" aria-describedby={errors.sections ? 'sections-error' : undefined}>
                    <legend className="so-label">Include sections</legend>
                    {sectionOptions.map((s) => (
                      <CheckboxField key={s.key} label={s.name} name={`section-${s.key}`} checked={sections.includes(s.key)} onChange={(on) => toggleSection(s.key, on)} />
                    ))}
                    {errors.sections && <div id="sections-error" className="so-field-error" role="alert">{errors.sections}</div>}
                  </fieldset>
                )}

                <div className="so-am__selects">
                  <SelectField label="Severity filter (optional)" name="severity" value={draft.severity} blank="All severities"
                    options={config.data.severities.map((s) => ({ value: s, label: s }))} onChange={(v) => set({ severity: v })} />
                  <Field label="Category filter (optional)" name="category" value={draft.category} error={errors.category}
                    hint={`${draft.category.length} / ${CATEGORY_MAX}`} onChange={(e) => set({ category: e.target.value })} />
                </div>

                <SelectField label="Export format" name="exportFormat" value={format} error={errors.format}
                  options={formats.map((f) => ({ value: f, label: FORMAT_LABEL[f] }))} onChange={(v) => set({ format: v as OprFormat })} />

                <div className="so-am__links">
                  <Link to={reportsPath(website.id)} className="btn so-btn">Cancel</Link>
                  <Button type="submit" variant="primary" disabled={busy}>{busy ? 'Generating…' : 'Generate Report'}</Button>
                </div>
              </form>
            )}
          </Card>
        )}
      </WebsiteGate>
    </div>
  );
}
