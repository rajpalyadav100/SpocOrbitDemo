import { useRef, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { showToast } from '../../../components/Toast';
import { newIdempotencyKey } from '../../../api/verificationApi';
import { bulkRecommendationAction } from '../../../api/recommendationsApi';
import type { RecBulkAction, RecBulkResult, RecPriority, RecStatus } from '../../../types/recommendations';
import { recErrorMessage, recLabel } from './lib';

// FE-ON-011.2: confirm step for a bulk change. The backend answers per record; the dialog lists every failure instead of reporting the whole batch as done.

export interface BulkRequest {
  action: RecBulkAction;
  priority?: RecPriority;
  status?: RecStatus;
}

interface Props {
  websiteId: string;
  ids: string[];
  /** id -> title, for the failure list. */
  titles: Record<string, string>;
  request: BulkRequest;
  onClose: () => void;
  /** Called once the backend answered (even partly), so the list reloads from the server. */
  onDone: () => void;
}

const HEADLINE: Record<RecBulkAction, (r: BulkRequest) => string> = {
  approve: () => 'Approve the selected recommendations?',
  dismiss: () => 'Dismiss the selected recommendations?',
  changePriority: (r) => `Change priority to ${r.priority}?`,
  changeStatus: (r) => `Change status to ${recLabel(r.status ?? '')}?`,
};

export function BulkActionDialog({ websiteId, ids, titles, request, onClose, onDone }: Props) {
  // One key per opened dialog: a retried click repeats the same request instead of applying the change twice.
  const [key] = useState(() => newIdempotencyKey());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<RecBulkResult | null>(null);
  const lock = useRef(false);

  const submit = async () => {
    if (lock.current || result) return;
    lock.current = true;
    setBusy(true);
    setError(null);
    try {
      const res = await bulkRecommendationAction(websiteId, { ids, ...request }, key);
      setResult(res);
      if (res.results.every((r) => r.success)) showToast(`${res.results.length} recommendations updated.`);
      onDone();
    } catch (e) {
      setError(recErrorMessage(e));
    } finally {
      lock.current = false;
      setBusy(false);
    }
  };

  const failed = result?.results.filter((r) => !r.success) ?? [];
  const ok = (result?.results.length ?? 0) - failed.length;

  return (
    <Dialog title={result ? 'Bulk action result' : HEADLINE[request.action](request)} onClose={busy ? () => undefined : onClose}>
      {!result && (
        <p>
          This applies to <strong>{ids.length}</strong> selected recommendation{ids.length === 1 ? '' : 's'}. Only the recommendation records in SpocOrbit change; your live
          website is not changed. The server decides which of them may be changed.
        </p>
      )}
      {result && (
        <div role="status">
          <p>
            <strong>{ok}</strong> of {result.results.length} recommendations updated{failed.length > 0 ? `, ${failed.length} failed` : ''}.
          </p>
          {failed.length > 0 && (
            <ul className="so-rec__failures" aria-label="Recommendations that were not updated">
              {failed.map((f) => <li key={f.id}><strong>{titles[f.id] ?? f.id}</strong>: {f.error ?? 'Not updated.'}</li>)}
            </ul>
          )}
        </div>
      )}
      {error && <Alert variant="error">{error}</Alert>}
      <div className="so-dialog__foot">
        {!result && <Button variant="primary" onClick={() => void submit()} disabled={busy}>{busy ? 'Applying…' : 'Apply'}</Button>}
        <Button onClick={onClose} disabled={busy}>{result ? 'Close' : 'Cancel'}</Button>
      </div>
    </Dialog>
  );
}
