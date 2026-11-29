import { useRef, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Field } from '../../../components/Field';
import { Download } from '../../../components/icons';
import { newIdempotencyKey } from '../../../api/verificationApi';
import { PERF_REPORTS_ENABLED, downloadPerformanceReport, generatePerformanceReport, listPerformancePages, listPerformanceReports } from '../../../api/performanceApi';
import type { PerfAudit, PerfReport, PerfReportFormat, PerfReportRequest, PerfReportType } from '../../../types/performance';
import { formatDateTime, pagePath } from '../lib';
import { saveBlob } from '../metadata/lib';
import { useRequest } from '../pageFacts/hooks';
import { CheckboxField, SelectField } from '../recommendations/formControls';
import { PerfEmpty, PerfSkeleton } from './PerfBits';
import { FORMAT_LABEL, REPORT_TYPE_LABEL, auditLabel, perfErrorMessage, validateReport, type PerfTabProps, type ReportErrors } from './lib';
import { usePerfAction } from './usePerfAction';

// FE-ON-012-F1.6: performance reports. Report types and formats come from the server's report list; authorization for generate and download is the
// server's (`canGenerate` / `canDownload`). Optional page selection only applies to the Page Performance report.

interface Props extends PerfTabProps {
  websiteName: string;
  audits: PerfAudit[];
}

const PAGE_TYPES: ReadonlyArray<PerfReportType> = ['PagePerformance'];

export function ReportsTab({ websiteId, auditId, websiteName, audits, version }: Props) {
  const [reloadKey, setReloadKey] = useState(0);
  // DG-ON-012: a null key skips the request, so no 404 while the backend has no report route.
  const list = useRequest(PERF_REPORTS_ENABLED ? `preports|${websiteId}|${version}|${reloadKey}` : null, (signal) => listPerformanceReports(websiteId, signal), true);
  const [form, setForm] = useState<PerfReportRequest>({ reportType: 'PagePerformance', auditId, includeCoreWebVitals: true, includePageMetrics: true, includeIssuesAndRecommendations: true, format: 'Pdf' });
  const [errors, setErrors] = useState<ReportErrors>({});
  const [downloadError, setDownloadError] = useState<string | null>(null);
  const [downloading, setDownloading] = useState<string | null>(null);
  const key = useRef(newIdempotencyKey());
  const action = usePerfAction(() => setReloadKey((k) => k + 1));
  const needPage = PAGE_TYPES.includes(form.reportType);
  const pages = useRequest(needPage ? `preport-pages|${websiteId}|${form.auditId ?? ''}` : null, (signal) => listPerformancePages(websiteId, { auditId: form.auditId, pageNumber: 1, pageSize: 50 }, signal));

  const d = PERF_REPORTS_ENABLED ? list.data : { items: [], reportTypes: [], formats: [], canGenerate: false, canDownload: false, supported: false };
  const set = <K extends keyof PerfReportRequest>(k: K, v: PerfReportRequest[K]) => setForm((f) => ({ ...f, [k]: v }));
  const types = d?.reportTypes ?? [];
  const formats = d?.formats ?? [];

  const submit = async () => {
    const e = validateReport(form);
    setErrors(e);
    if (Object.keys(e).length > 0) return;
    const body: PerfReportRequest = needPage ? form : { ...form, pageId: undefined };
    if (await action.run(async () => { await generatePerformanceReport(websiteId, body, key.current); key.current = newIdempotencyKey(); }, 'Report requested. It will appear below when ready.')) setErrors({});
  };

  const download = async (r: PerfReport) => {
    setDownloading(r.id);
    setDownloadError(null);
    try {
      const { blob, filename } = await downloadPerformanceReport(websiteId, r.id);
      saveBlob(blob, filename);
    } catch (e) {
      setDownloadError(perfErrorMessage(e));
    } finally {
      setDownloading(null);
    }
  };

  return (
    <div className="so-pp__two">
      <Card>
        <h3 className="so-card__title">Generate Report</h3>
        {list.loading && !d && <PerfSkeleton label="Loading report options" />}
        {list.error && <Alert variant="error">{list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button></Alert>}
        {d && d.supported === false && <PerfEmpty title="Reports are not available yet">Performance reports are not enabled for this workspace yet. They will appear here once the service supports them.</PerfEmpty>}
        {d && d.supported !== false && !d.canGenerate && <Alert variant="info">You do not have permission to generate reports.</Alert>}
        {d && d.supported !== false && (
          <form noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }}>
            {action.error && <Alert variant="error">{action.error}</Alert>}
            <SelectField label="Report Type" name="prep-type" value={form.reportType} error={errors.reportType} disabled={!d.canGenerate || action.busy}
              options={types.map((t) => ({ value: t, label: REPORT_TYPE_LABEL[t] ?? t }))} onChange={(v) => set('reportType', v as PerfReportType)} />
            <div className="mb-3"><span className="so-label d-block">Website</span><div>{websiteName}</div></div>
            <SelectField label="Audit Run" name="prep-audit" value={form.auditId ?? ''} blank="Latest audit" disabled={!d.canGenerate || action.busy}
              options={audits.map((a) => ({ value: a.id, label: auditLabel(a) }))} onChange={(v) => set('auditId', v || undefined)} />
            <div className="so-rec__row2">
              <Field label="From" name="prep-from" type="date" value={form.from ?? ''} disabled={!d.canGenerate || action.busy} onChange={(e) => set('from', e.target.value || undefined)} />
              <Field label="To" name="prep-to" type="date" value={form.to ?? ''} error={errors.dateRange} disabled={!d.canGenerate || action.busy} onChange={(e) => set('to', e.target.value || undefined)} />
            </div>
            {needPage && (
              <SelectField label="Selected page (optional)" name="prep-page" value={form.pageId ?? ''} blank="All pages" disabled={!d.canGenerate || action.busy}
                hint={pages.loading ? 'Loading pages…' : pages.error ?? undefined}
                options={(pages.data?.items ?? []).map((p) => ({ value: p.pageId, label: pagePath(p.url) }))} onChange={(v) => set('pageId', v || undefined)} />
            )}
            <fieldset className="so-km__group" disabled={!d.canGenerate || action.busy}>
              <legend className="so-km__legend">Include</legend>
              <CheckboxField label="Core Web Vitals (LCP, INP, CLS)" name="prep-cwv" checked={form.includeCoreWebVitals} onChange={(v) => set('includeCoreWebVitals', v)} />
              <CheckboxField label="Page-level metrics" name="prep-metrics" checked={form.includePageMetrics} onChange={(v) => set('includePageMetrics', v)} />
              <CheckboxField label="Issues and recommendations" name="prep-issues" checked={form.includeIssuesAndRecommendations} onChange={(v) => set('includeIssuesAndRecommendations', v)} />
            </fieldset>
            <SelectField label="Export format" name="prep-format" value={form.format} error={errors.format} disabled={!d.canGenerate || action.busy}
              options={formats.map((f) => ({ value: f, label: FORMAT_LABEL[f] ?? f }))} onChange={(v) => set('format', v as PerfReportFormat)} />
            <Button type="submit" variant="primary" disabled={!d.canGenerate || action.busy || types.length === 0}>{action.busy ? 'Generating…' : 'Generate Report'}</Button>
          </form>
        )}
      </Card>

      <Card>
        <h3 className="so-card__title">Generated Reports</h3>
        {downloadError && <Alert variant="error">{downloadError}</Alert>}
        {d && d.supported !== false && d.items.length === 0 && <PerfEmpty title="No reports">Generated performance reports appear here.</PerfEmpty>}
        {d && d.items.length > 0 && (
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Generated performance reports">
              <thead><tr><th scope="col">Report</th><th scope="col">Created</th><th scope="col">Type</th><th scope="col">Status</th><th scope="col">Action</th></tr></thead>
              <tbody>
                {d.items.map((r) => (
                  <tr key={r.id}>
                    <td>{r.name}</td>
                    <td>{formatDateTime(r.createdAt)}</td>
                    <td>{REPORT_TYPE_LABEL[r.type] ?? r.type} · {FORMAT_LABEL[r.format] ?? r.format}</td>
                    <td>{r.status}</td>
                    <td>
                      {r.status === 'Ready' && d.canDownload
                        ? <Button type="button" disabled={downloading === r.id} onClick={() => void download(r)} aria-label={`Download ${r.name}`}><Download size={16} />{downloading === r.id ? 'Downloading…' : 'Download'}</Button>
                        : <span className="so-text-muted">{r.status === 'Ready' ? 'Not permitted' : '—'}</span>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
    </div>
  );
}
