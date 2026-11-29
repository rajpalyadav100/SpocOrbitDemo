import { useEffect } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Drawer } from '../../../components/Drawer';
import { getOnPageExport } from '../../../api/onPageExportApi';
import type { OprExport } from '../../../types/onPageExport';
import { formatDateTime } from '../lib';
import { useRequest } from '../pageFacts/hooks';
import { auditCode } from '../auditMonitoring/lib';
import { ReportStatusBadge } from './Bits';
import { FORMAT_LABEL, downloadBlockedReason, formatSize, isActiveStatus, orNa } from './lib';

const POLL_MS = 4000;

interface Props {
  item: OprExport;
  onClose: () => void;
  onDownload: (item: OprExport) => void;
}

/** FE-ON-014-F2.5: export details. The latest record is loaded, and refreshed while the export is Queued / Processing / Finalizing (paused while the tab is hidden). */
export function ExportDetailDrawer({ item, onClose, onDownload }: Props) {
  const detail = useRequest(`opr-export|${item.id}`, (signal) => getOnPageExport(item.id, signal));
  const e = detail.data ?? item;
  const active = isActiveStatus(e.status);
  const { reload } = detail;
  useEffect(() => {
    if (!active) return;
    const t = setInterval(() => { if (!document.hidden) reload(true); }, POLL_MS);
    return () => clearInterval(t);
  }, [active, reload]);
  const blocked = downloadBlockedReason(e);

  return (
    <Drawer title="Export details" onClose={onClose}>
      {detail.error && <Alert variant="error">{detail.error}</Alert>}
      <dl className="so-am__facts">
        <div><dt>Report</dt><dd>{e.reportName}</dd></div>
        <div><dt>Format</dt><dd>{FORMAT_LABEL[e.format]}</dd></div>
        <div><dt>Status</dt><dd><ReportStatusBadge status={e.status} /></dd></div>
        {active && <div><dt>Progress</dt><dd>{orNa(e.progressPercent, (n) => `${Math.round(n)}%`)}</dd></div>}
        <div><dt>Audit run</dt><dd title={e.auditRunId}>{auditCode(e.auditRunId)}</dd></div>
        <div><dt>Requested</dt><dd>{formatDateTime(e.requestedAt)} by {orNa(e.requestedByName)}</dd></div>
        <div><dt>Started</dt><dd>{formatDateTime(e.startedAt)}</dd></div>
        <div><dt>Completed</dt><dd>{formatDateTime(e.completedAt)}</dd></div>
        <div><dt>File size</dt><dd>{formatSize(e.sizeBytes)}</dd></div>
        <div><dt>Expires</dt><dd>{formatDateTime(e.expiresAt)}</dd></div>
      </dl>
      {e.status === 'Failed' && <Alert variant="error">Export failed. {e.error ?? 'Please request a new export.'}</Alert>}
      <div className="so-am__links mt-3">
        <Button variant="primary" onClick={() => onDownload(e)} disabled={!!blocked} aria-label={`Download ${FORMAT_LABEL[e.format]} for ${e.reportName}`}>Download</Button>
        {blocked && <span className="so-text-muted so-small">{blocked}</span>}
      </div>
    </Drawer>
  );
}
