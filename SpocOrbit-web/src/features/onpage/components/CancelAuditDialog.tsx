import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';

interface Props {
  busy: boolean;
  onConfirm: () => void;
  onClose: () => void;
}

/** Confirmation before a cancellation request is sent. */
export function CancelAuditDialog({ busy, onConfirm, onClose }: Props) {
  return (
    <Dialog title="Cancel this audit?" onClose={busy ? () => undefined : onClose}>
      <p>The crawl will stop and only the pages crawled so far are kept. This cannot be undone.</p>
      <div className="so-dialog__foot">
        <Button variant="danger" onClick={onConfirm} disabled={busy}>{busy ? 'Cancelling…' : 'Cancel audit'}</Button>
        <Button onClick={onClose} disabled={busy}>Keep running</Button>
      </div>
    </Dialog>
  );
}
