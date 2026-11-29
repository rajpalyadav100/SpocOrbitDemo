import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../../components/Button';
import { RefreshCw } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import { cancelOnPageExport, deleteOnPageExport, listOnPageExports, retryOnPageExport } from '../../../api/onPageExportApi';
import type { OprExport, OprExportListParams } from '../../../types/onPageExport';
import { useSelectedWebsite } from '../hooks';
import { ONPAGE_PATH, formatDateTime, withWebsite } from '../lib';
import { OnPageHeader } from '../components/OnPageHeader';
import { WebsiteGate } from '../components/WebsiteGate';
import { WebsiteSelector } from '../components/WebsiteSelector';
import { MdTable } from '../metadata/MdTable';
import { ConfirmDialog } from '../recommendations/ConfirmDialog';
import { useUrlState } from '../auditMonitoring/hooks';
import { RANGES, auditCode, oneOf, rangeDays, toApiSort } from '../auditMonitoring/lib';
import { ReportStatusBadge } from './Bits';
import { DownloadDialog } from './DownloadDialog';
import { ExportDetailDrawer } from './ExportDetailDrawer';
import { FORMAT_LABEL, STATUSES, downloadBlockedReason, exportErrorMessage, formatSize, reportPath, reportsPath } from './lib';

const SORT_FIELDS = ['requested', 'completed', 'status', 'format', 'size'];
const FORMATS = Object.keys(FORMAT_LABEL);
const rangeOptions = RANGES.map((r) => ({ value: r.value, label: r.label }));

/**
 * FE-ON-014-F2.5 / F2.8: export queue and history in one server-side table (search, status / format / date filters, sort, paging held in the URL).
 * A Refresh button reloads the list (the table has no timer); the details drawer refreshes itself while an export is active.
 */
export function OnPageExportsPage() {
  const { websites, status, error, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const [refresh, setRefresh] = useState(0);
  const [detail, setDetail] = useState<OprExport | null>(null);
  const [download, setDownload] = useState<OprExport | null>(null);
  const [remove, setRemove] = useState<OprExport | null>(null);
  const [removing, setRemoving] = useState(false);
  const [removeError, setRemoveError] = useState<string | null>(null);

  const listFilters = {
    websiteId,
    search: params.get('q')?.trim() || undefined,
    status: oneOf(params.get('status'), STATUSES),
    format: oneOf(params.get('format'), FORMATS),
    rangeDays: rangeDays(params.get('range')),
    ...toApiSort(params.get('sort') ?? undefined, SORT_FIELDS),
  };

  const act = async (what: 'retry' | 'cancel', item: OprExport) => {
    try {
      if (what === 'retry') await retryOnPageExport(item.id);
      else await cancelOnPageExport(item.id);
      showToast(what === 'retry' ? 'Export queued again' : 'Export cancelled');
      setRefresh((n) => n + 1);
    } catch (e) {
      showToast(exportErrorMessage(e));
    }
  };

  const confirmDelete = async () => {
    if (!remove || removing) return;
    setRemoving(true);
    setRemoveError(null);
    try {
      await deleteOnPageExport(remove.id);
      showToast('Export deleted');
      setRemove(null);
      setRefresh((n) => n + 1);
    } catch (e) {
      setRemoveError(exportErrorMessage(e));
    } finally {
      setRemoving(false);
    }
  };

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Export Queue & History"
        description="Track your report exports and downloads."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Reports', to: reportsPath(websiteId) }, { label: 'Exports' }]}
      />
      <WebsiteGate status={status} error={error} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Link to={reportsPath(website.id)} className="btn so-btn so-onpage__btn">Back to Reports</Link>
              </div>
            </div>
            <MdTable<OprExport, OprExportListParams>
              name="Exports" noun="exports" scope={`${website.id}|${refresh}`} params={params} update={update}
              searchLabel="Search exports" searchPlaceholder="Search by report name..."
              emptyTitle="No exports yet" emptyText="Open a completed report and choose an export format to create one."
              listFilters={listFilters}
              filters={[
                { param: 'status', label: 'Status', options: STATUSES.map((s) => ({ value: s, label: s })) },
                { param: 'format', label: 'Format', options: FORMATS.map((f) => ({ value: f, label: FORMAT_LABEL[f as keyof typeof FORMAT_LABEL] })) },
                { param: 'range', label: 'Date', options: rangeOptions },
              ]}
              trailing={<Button type="button" onClick={() => setRefresh((n) => n + 1)}><RefreshCw size={16} />Refresh</Button>}
              rowKey={(r) => r.id}
              load={(p, signal) => listOnPageExports(p, signal)}
              columns={[
                { header: 'Export Name', cell: (r) => <Link to={reportPath(r.reportId, r.websiteId)}>{r.reportName}</Link> },
                { header: 'Audit Run', cell: (r) => <span title={r.auditRunId}>{auditCode(r.auditRunId)}</span> },
                { header: 'Format', sortKey: 'format', cell: (r) => FORMAT_LABEL[r.format] ?? r.format },
                { header: 'Status', sortKey: 'status', cell: (r) => <ReportStatusBadge status={r.status} /> },
                { header: 'Requested', sortKey: 'requested', cell: (r) => formatDateTime(r.requestedAt) },
                { header: 'Completed', sortKey: 'completed', cell: (r) => formatDateTime(r.completedAt) },
                { header: 'Size', sortKey: 'size', cell: (r) => formatSize(r.sizeBytes) },
                { header: 'Expires', cell: (r) => formatDateTime(r.expiresAt) },
                {
                  header: 'Actions',
                  cell: (r) => (
                    <span className="so-pf__actions">
                      <Button type="button" onClick={() => setDetail(r)} aria-label={`View details of ${FORMAT_LABEL[r.format]} export of ${r.reportName}`}>Details</Button>
                      <Button type="button" onClick={() => setDownload(r)} disabled={!!downloadBlockedReason(r)} aria-label={`Download ${FORMAT_LABEL[r.format]} for ${r.reportName}`}>Download</Button>
                      {r.status === 'Failed' && <Button type="button" onClick={() => void act('retry', r)} aria-label={`Retry ${FORMAT_LABEL[r.format]} export of ${r.reportName}`}>Retry</Button>}
                      {(r.status === 'Queued' || r.status === 'Processing' || r.status === 'Finalizing') && <Button type="button" onClick={() => void act('cancel', r)} aria-label={`Cancel ${FORMAT_LABEL[r.format]} export of ${r.reportName}`}>Cancel</Button>}
                      <Button type="button" variant="danger" onClick={() => { setRemoveError(null); setRemove(r); }} aria-label={`Delete ${FORMAT_LABEL[r.format]} export of ${r.reportName}`}>Delete</Button>
                    </span>
                  ),
                },
              ]}
            />
          </div>
        )}
      </WebsiteGate>

      {detail && <ExportDetailDrawer item={detail} onClose={() => setDetail(null)} onDownload={(e) => { setDetail(null); setDownload(e); }} />}
      {download && <DownloadDialog item={download} websiteName={website?.name} onClose={() => setDownload(null)} />}
      {remove && (
        <ConfirmDialog title="Delete export" confirmLabel="Delete" busyLabel="Deleting…" busy={removing} error={removeError} danger onConfirm={() => void confirmDelete()} onClose={() => setRemove(null)}>
          <p>Delete the {FORMAT_LABEL[remove.format]} export of <strong>{remove.reportName}</strong>? The report and its audit data are not affected.</p>
        </ConfirmDialog>
      )}
    </div>
  );
}
