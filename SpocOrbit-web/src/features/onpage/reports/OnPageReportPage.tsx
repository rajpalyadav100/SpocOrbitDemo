import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { cancelOnPageReport, createOnPageReport, getOnPageReport, getOnPageReportPreview, getOnPageReportStatus, listOnPageReportTypes } from '../../../api/onPageReportApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import { showToast } from '../../../components/Toast';
import type { OprFormat, OprSummaryData } from '../../../types/onPageReport';
import { ONPAGE_PATH, formatDateTime, withWebsite } from '../lib';
import { OnPageHeader } from '../components/OnPageHeader';
import { useRequest } from '../pageFacts/hooks';
import { RecTabs } from '../recommendations/RecTabs';
import { useUrlState } from '../auditMonitoring/hooks';
import { AvailabilityNotice, ReportStatusBadge } from './Bits';
import { ExportDialog } from './ExportDialog';
import { ReportProgress } from './ReportProgress';
import { ShareDialog } from './ShareDialog';
import { ReportSectionTable } from './ReportSectionTable';
import { ReportSummaryTab } from './ReportSummaryTab';
import { FORMAT_LABEL, exportsPath, isActiveStatus, orNa, reportErrorMessage, reportPath, reportsPath } from './lib';

const POLL_MS = 4000;

/**
 * FE-ON-014-F1.6 / F1.7: one report. While it is Queued / Processing / Finalizing the status is polled (paused while the tab is hidden) and the
 * progress view is shown; once Completed the preview loads and each section the server returned is a tab. Failed offers a retry (a new request, new key).
 */
export function OnPageReportPage() {
  const { reportId = '' } = useParams();
  const navigate = useNavigate();
  const { params, update } = useUrlState();
  const [retrying, setRetrying] = useState(false);
  const [retryError, setRetryError] = useState<string | null>(null);
  const [cancelling, setCancelling] = useState(false);
  const [sharing, setSharing] = useState(false);
  const [exportFormat, setExportFormat] = useState<OprFormat | null>(null);

  const detail = useRequest(reportId ? `opr-detail|${reportId}` : null, (signal) => getOnPageReport(reportId, signal));
  const statusReq = useRequest(reportId ? `opr-status|${reportId}` : null, (signal) => getOnPageReportStatus(reportId, signal));
  const types = useRequest('opr-types', (signal) => listOnPageReportTypes(signal));
  const info = statusReq.data;
  const completed = info?.status === 'Completed';
  const preview = useRequest(completed ? `opr-preview|${reportId}` : null, (signal) => getOnPageReportPreview(reportId, signal));

  const active = isActiveStatus(info?.status);
  const { reload } = statusReq;
  useEffect(() => {
    if (!active) return;
    const t = setInterval(() => { if (!document.hidden) reload(true); }, POLL_MS);
    return () => clearInterval(t);
  }, [active, reload]);

  const report = detail.data;
  const websiteId = report?.websiteId ?? params.get('websiteId') ?? undefined;
  const typeLabel = (type: string) => types.data?.find((t) => t.type === type)?.name ?? type;
  // FE-ON-014-F2: the formats the report type supports; both when the type list is not loaded.
  const exportFormats: OprFormat[] = types.data?.find((t) => t.type === report?.reportType)?.formats ?? ['Pdf', 'Csv'];

  const cancel = async () => {
    if (!report || cancelling) return;
    setCancelling(true);
    setRetryError(null);
    try {
      await cancelOnPageReport(report.id);
      reload();
    } catch (e) {
      setRetryError(reportErrorMessage(e));
    } finally {
      setCancelling(false);
    }
  };

  const retry = async () => {
    if (!report || retrying) return;
    setRetrying(true);
    setRetryError(null);
    try {
      const created = await createOnPageReport({ websiteId: report.websiteId, auditRunId: report.auditRunId, name: report.name, reportType: report.reportType, sections: report.sections, format: report.format }, newIdempotencyKey());
      navigate(reportPath(created.id, report.websiteId));
    } catch (e) {
      setRetryError(reportErrorMessage(e));
    } finally {
      setRetrying(false);
    }
  };

  const data = preview.data;
  const tabKeys = data?.sections.map((s) => s.key) ?? [];
  const tab = tabKeys.find((k) => k === params.get('tab')) ?? tabKeys[0];
  const section = data?.sections.find((s) => s.key === tab);
  const incomplete = data?.sections.filter((s) => s.status !== 'Available') ?? [];
  const loadError = detail.error ?? statusReq.error;

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title={report?.name ?? 'Report'}
        description="On-Page SEO audit report."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Reports', to: reportsPath(websiteId) }, { label: report?.name ?? 'Report' }]}
      />
      <div className="so-am__stack">
        {loadError && <Alert variant="error">{loadError} <Button type="button" onClick={() => { detail.reload(); statusReq.reload(); }}>Retry</Button></Alert>}
        {!loadError && (detail.loading || statusReq.loading) && !info && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading report" />}

        {info && report && !completed && (
          <ReportProgress detail={report} info={info} typeLabel={typeLabel(report.reportType)} onRetry={() => void retry()} retrying={retrying} retryError={retryError} onCancel={() => void cancel()} cancelling={cancelling} />
        )}

        {completed && (
          <Card>
            {preview.error && <Alert variant="error">{preview.error} <Button type="button" onClick={() => preview.reload()}>Retry</Button></Alert>}
            {preview.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading report preview" />}
            {data && (
              <>
                <div className="so-am__head">
                  <dl className="so-am__facts so-am__facts--compact">
                    <div><dt>Status</dt><dd><ReportStatusBadge status={info.status} /></dd></div>
                    <div><dt>Report type</dt><dd>{typeLabel(data.reportType)}</dd></div>
                    <div><dt>Format</dt><dd>{FORMAT_LABEL[data.format] ?? data.format}</dd></div>
                    <div><dt>Audit</dt><dd>{orNa(data.audit.auditName)}</dd></div>
                    <div><dt>Audit date</dt><dd>{formatDateTime(data.audit.auditDate)}</dd></div>
                    <div><dt>Crawl scope</dt><dd>{orNa(data.audit.crawlScope)}</dd></div>
                    <div><dt>Rule-set version</dt><dd>{orNa(data.audit.ruleSetVersion)}</dd></div>
                    <div><dt>Generated</dt><dd>{formatDateTime(data.generatedAt)}</dd></div>
                  </dl>
                  <div className="so-am__links">
                    {exportFormats.map((f) => (
                      <Button key={f} type="button" onClick={() => setExportFormat(f)}>{f === 'Pdf' ? 'Download PDF' : 'Export CSV'}</Button>
                    ))}
                    <Button type="button" onClick={() => setSharing(true)}>Share</Button>
                    <Link to={exportsPath(websiteId)} className="btn so-btn">Export history</Link>
                    <Link to={reportsPath(websiteId)} className="btn so-btn">Back to Reports</Link>
                  </div>
                </div>

                {(data.isPartial || incomplete.length > 0) && (
                  <div className="so-am__warn mt-3" role="status">
                    <strong>This report is incomplete.</strong>
                    <p className="mb-0">{incomplete.length > 0 ? `${incomplete.map((s) => `${s.name} (${s.status.toLowerCase()})`).join(', ')}.` : 'Some data was not available for this audit.'}</p>
                  </div>
                )}

                {section && tab && (
                  <div className="mt-3">
                    <RecTabs label="Report sections" idPrefix="opr" tabs={data.sections.map((s) => ({ key: s.key, label: s.name }))} active={tab} onSelect={(k) => update({ tab: k === tabKeys[0] ? undefined : k })}>
                      <AvailabilityNotice availability={section.status} message={section.reason} label={section.name} />
                      {section.status !== 'Unavailable' && section.data != null && (section.key === 'summary'
                        ? <ReportSummaryTab summary={section.data as OprSummaryData} ruleSetVersion={data.audit.ruleSetVersion} />
                        : <ReportSectionTable section={section} />)}
                    </RecTabs>
                  </div>
                )}
              </>
            )}
          </Card>
        )}
      </div>
      {sharing && report && (
        <ShareDialog reportId={report.id} reportName={report.name} onClose={() => setSharing(false)}
          onShared={(r) => { setSharing(false); showToast(r.sent > 0 ? `Shared with ${r.sent} teammate${r.sent === 1 ? '' : 's'}.` : 'Nobody was emailed (already shared today or email is turned off).'); }} />
      )}
      {exportFormat && report && (
        <ExportDialog reportId={report.id} reportName={report.name} formats={exportFormats} initialFormat={exportFormat} onClose={() => setExportFormat(null)}
          onRequested={() => { setExportFormat(null); showToast('Export requested. Track it in Export history.'); navigate(exportsPath(report.websiteId)); }} />
      )}
    </div>
  );
}
