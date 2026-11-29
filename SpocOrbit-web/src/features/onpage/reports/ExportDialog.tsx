import { useRef, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { createOnPageExport } from '../../../api/onPageExportApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { OprExport } from '../../../types/onPageExport';
import type { OprFormat } from '../../../types/onPageReport';
import { FORMAT_HINT, FORMAT_LABEL, exportErrorMessage } from './lib';

interface Props {
  reportId: string;
  reportName: string;
  /** Formats the report type supports (server-provided). */
  formats: OprFormat[];
  initialFormat: OprFormat;
  onClose: () => void;
  onRequested: (created: OprExport) => void;
}

/**
 * FE-ON-014-F2.3: choose PDF (executive summary) or CSV (detailed data) and queue the export. One Idempotency-Key per open dialog, so a retried
 * request cannot queue a second export. Not rendered inside a <form>; closing is blocked while the request runs.
 */
export function ExportDialog({ reportId, reportName, formats, initialFormat, onClose, onRequested }: Props) {
  const [format, setFormat] = useState<OprFormat>(formats.includes(initialFormat) ? initialFormat : formats[0]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const key = useRef(newIdempotencyKey());

  const submit = async () => {
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      onRequested(await createOnPageExport(reportId, format, key.current));
    } catch (e) {
      setError(exportErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog title="Export report" onClose={busy ? () => undefined : onClose}>
      <p className="so-text-muted">{reportName}</p>
      <fieldset className="so-am__field" disabled={busy}>
        <legend className="so-label">Choose export format</legend>
        {formats.map((f) => (
          <label key={f} className="so-rec__check d-block mb-2">
            <input type="radio" name="exportFormat" value={f} checked={f === format} onChange={() => setFormat(f)} /> <strong>{FORMAT_LABEL[f]}</strong>
            <span className="so-text-muted so-small d-block">{FORMAT_HINT[f]}</span>
          </label>
        ))}
      </fieldset>
      {error && <Alert variant="error">{error}</Alert>}
      <div className="so-dialog__foot">
        <Button variant="primary" onClick={() => void submit()} disabled={busy}>{busy ? 'Requesting…' : 'Export'}</Button>
        <Button onClick={onClose} disabled={busy}>Cancel</Button>
      </div>
    </Dialog>
  );
}
