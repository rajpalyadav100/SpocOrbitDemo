import { Dialog } from '../../../components/Dialog';
import { Button } from '../../../components/Button';

interface Props {
  websiteName: string;
  busy: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

/** Confirmation before a crawl request is sent. Confirm is disabled while the request is pending. */
export function StartCrawlDialog({ websiteName, busy, onConfirm, onCancel }: Props) {
  return (
    <Dialog title="Start a crawl?" onClose={busy ? () => undefined : onCancel}>
      <p>
        This asks SpocOrbit to crawl <strong>{websiteName}</strong> now. If a crawl is already queued or running, that crawl is kept instead of starting another.
      </p>
      <div className="so-dialog__foot">
        <Button variant="primary" onClick={onConfirm} disabled={busy}>{busy ? 'Starting…' : 'Start crawl'}</Button>
        <Button onClick={onCancel} disabled={busy}>Cancel</Button>
      </div>
    </Dialog>
  );
}
