import { useState } from 'react';
import { showToast } from '../../../components/Toast';
import { downloadOnPageExport } from '../../../api/onPageExportApi';
import type { OprExport } from '../../../types/onPageExport';
import { saveBlob } from '../metadata/lib';
import { ConfirmDialog } from '../recommendations/ConfirmDialog';
import { auditCode } from '../auditMonitoring/lib';
import { FORMAT_LABEL, downloadBlockedReason, exportErrorMessage, formatSize } from './lib';

interface Props {
  item: OprExport;
  websiteName?: string;
  onClose: () => void;
}

/** FE-ON-014-F2.7: confirm, then download through the authorized endpoint. The server re-checks ownership, status and expiry; its error is shown here. */
export function DownloadDialog({ item, websiteName, onClose }: Props) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const blocked = downloadBlockedReason(item);

  const confirm = async () => {
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      const { blob, filename } = await downloadOnPageExport(item.id);
      saveBlob(blob, filename);
      showToast('Download started');
      onClose();
    } catch (e) {
      setError(exportErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  return (
    <ConfirmDialog title="Download report" confirmLabel="Confirm download" busyLabel="Downloading…" busy={busy} error={error ?? blocked} confirmDisabled={!!blocked} onConfirm={() => void confirm()} onClose={onClose}>
      <p>You are about to download <strong>{item.reportName}</strong>.</p>
      <dl className="so-am__facts so-am__facts--compact">
        {websiteName && <div><dt>Website</dt><dd>{websiteName}</dd></div>}
        <div><dt>Audit run</dt><dd title={item.auditRunId}>{auditCode(item.auditRunId)}</dd></div>
        <div><dt>Format</dt><dd>{FORMAT_LABEL[item.format]}</dd></div>
        <div><dt>Size</dt><dd>{formatSize(item.sizeBytes)}</dd></div>
      </dl>
    </ConfirmDialog>
  );
}
