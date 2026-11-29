import type { ReactNode } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';

// FE-ON-011: confirm step for approve, dismiss, bulk changes and restore. Closing is blocked while the request runs, so a second submit cannot start.

interface Props {
  title: string;
  confirmLabel: string;
  busyLabel: string;
  busy: boolean;
  error: string | null;
  danger?: boolean;
  confirmDisabled?: boolean;
  onConfirm: () => void;
  onClose: () => void;
  children: ReactNode;
}

export function ConfirmDialog({ title, confirmLabel, busyLabel, busy, error, danger, confirmDisabled, onConfirm, onClose, children }: Props) {
  return (
    <Dialog title={title} onClose={busy ? () => undefined : onClose}>
      {children}
      {error && <Alert variant="error">{error}</Alert>}
      <div className="so-dialog__foot">
        <Button variant={danger ? 'danger' : 'primary'} onClick={onConfirm} disabled={busy || confirmDisabled}>{busy ? busyLabel : confirmLabel}</Button>
        <Button onClick={onClose} disabled={busy}>Cancel</Button>
      </div>
    </Dialog>
  );
}
