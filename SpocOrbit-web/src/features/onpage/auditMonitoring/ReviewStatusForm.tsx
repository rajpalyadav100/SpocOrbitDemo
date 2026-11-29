import { useState, type FormEvent } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { toErrorMessage } from '../../../api/client';
import { ConfirmDialog } from '../recommendations/ConfirmDialog';
import type { AmReviewStatus } from '../../../types/auditMonitoring';
import { reviewStatusLabel } from './lib';

interface Props {
  current: AmReviewStatus;
  /** Statuses the backend accepts (None, InReview, Accepted, Ignored); nothing else is offered. */
  allowed: ReadonlyArray<AmReviewStatus>;
  /** The role may change review status (the backend allows organization members). Without it the form is not shown. */
  canEdit: boolean;
  onSave: (status: AmReviewStatus) => Promise<void>;
}

/** FE-ON-013-F1.7: user review status only. The automatic lifecycle classification is never part of this form. */
export function ReviewStatusForm({ current, allowed, canEdit, onSave }: Props) {
  const [value, setValue] = useState<AmReviewStatus>(current);
  const [confirming, setConfirming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (!canEdit) return <p className="so-text-muted mb-0" id="review">You do not have permission to change the review status of this issue.</p>;

  const unchanged = value === current;
  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (unchanged) return;
    setError(null);
    setConfirming(true);
  };
  const confirm = async () => {
    setBusy(true);
    setError(null);
    try {
      await onSave(value);
      setConfirming(false);
    } catch (e) {
      setError(toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
    <form onSubmit={onSubmit} noValidate className="so-am__form" id="review" aria-label="Update review status">
      <div className="so-am__field">
        <label htmlFor="am-review-status">Review status</label>
        <select id="am-review-status" name="reviewStatus" value={value} onChange={(e) => setValue(e.target.value as AmReviewStatus)}>
          {allowed.map((s) => <option key={s} value={s}>{reviewStatusLabel(s)}</option>)}
        </select>
        <span className="so-text-muted so-small">This is your own review state. It does not change the automatic lifecycle classification.</span>
      </div>
      {error && !confirming && <Alert variant="error">{error}</Alert>}
      <div><Button type="submit" variant="primary" disabled={unchanged || busy}>Update review status</Button></div>
    </form>
      {confirming && (
        <ConfirmDialog title="Update review status?" confirmLabel="Update" busyLabel="Saving…" busy={busy} error={error} onConfirm={() => void confirm()} onClose={() => setConfirming(false)}>
          <p>Change the review status from <strong>{reviewStatusLabel(current)}</strong> to <strong>{reviewStatusLabel(value)}</strong>?</p>
        </ConfirmDialog>
      )}
    </>
  );
}
