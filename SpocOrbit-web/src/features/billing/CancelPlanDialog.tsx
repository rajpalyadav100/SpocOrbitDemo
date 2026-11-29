import { useEffect, useState } from 'react';
import { Dialog } from '../../components/Dialog';
import { Button } from '../../components/Button';
import { cancelSubscription, previewCancellation } from '../../api/plansApi';
import { BillingErrorMessage } from './BillingErrorMessage';
import { useSubscriptionChange } from './useSubscriptionChange';
import { dateText, labelFor, limitText } from './billingLib';
import type { CancellationPreview, CurrentPlan, SubscriptionChangeResult } from '../../types/billing';

interface Props {
  current: CurrentPlan;
  onClose: () => void;
  onStale: () => void;
  /** The backend (and provider) confirmed the cancellation; the page refreshes from the server. */
  onDone: (result: SubscriptionChangeResult) => void;
}

/** BILL-XXX-FE (FE-03): confirm step. Timing and dates come from the backend preview; nothing is shown as cancelled before the API confirms. */
export function CancelPlanDialog({ current, onClose, onStale, onDone }: Props) {
  const [preview, setPreview] = useState<CancellationPreview | null>(null);
  const [previewError, setPreviewError] = useState<unknown>(null);
  const [attempt, setAttempt] = useState(0);
  const change = useSubscriptionChange(cancelSubscription, onStale, onDone);

  useEffect(() => {
    let live = true;
    setPreviewError(null);
    previewCancellation()
      .then((p) => { if (live) setPreview(p); })
      .catch((e) => { if (live) setPreviewError(e); });
    return () => { live = false; };
  }, [attempt]);

  // Esc / Keep my plan do nothing while the request is in flight, so the outcome is never hidden.
  const close = () => {
    if (change.busy.current) return;
    onClose();
  };

  const immediate = preview?.timing === 'Immediate';
  const until = dateText(preview?.accessThroughAt ?? preview?.effectiveAt);
  const kept = current.plan.features.filter((f) => f.isEnabled);

  return (
    <Dialog title={`Cancel ${current.plan.name} plan`} onClose={close} className="so-bill__dialog">
      {!preview && previewError == null && <div className="so-skeleton" role="status" aria-label="Loading cancellation details" />}
      {preview && (
        <>
          <dl className="so-bill__facts">
            <div><dt>Current plan</dt><dd>{preview.planName}</dd></div>
            <div><dt>Status</dt><dd>{preview.status}</dd></div>
            <div>
              <dt>Cancellation timing</dt>
              <dd>{immediate ? 'Immediately' : 'At the end of the current billing period'}</dd>
            </div>
            {dateText(preview.effectiveAt) && <div><dt>Cancellation effective</dt><dd>{dateText(preview.effectiveAt)}</dd></div>}
            {dateText(preview.accessThroughAt) && <div><dt>Paid access through</dt><dd>{dateText(preview.accessThroughAt)}</dd></div>}
          </dl>
          {immediate ? (
            <p className="so-small">Paid features end as soon as you confirm. Your organization then moves to the {preview.fallbackPlanName} plan.</p>
          ) : (
            <>
              <p className="so-small">
                You keep everything in {preview.planName}{until ? ` until ${until}` : ' until the end of the billing period'}.
                After that your organization moves to the {preview.fallbackPlanName} plan. Existing websites, members and data are not deleted.
              </p>
              {kept.length > 0 && (
                <ul className="so-bill__keep" aria-label={`Features kept until ${until ?? 'the end of the period'}`}>
                  {kept.map((f) => <li key={f.featureCode}>{labelFor(f.featureCode)}: {limitText(f)}</li>)}
                </ul>
              )}
            </>
          )}
        </>
      )}
      {previewError != null && (
        <>
          <BillingErrorMessage error={previewError} />
          <Button type="button" onClick={() => setAttempt((n) => n + 1)}>Retry</Button>
        </>
      )}
      {change.error != null && <BillingErrorMessage error={change.error} />}
      <div className="so-dialog__foot">
        <Button
          type="button"
          variant="danger"
          onClick={() => { void change.submit(); }}
          disabled={!preview || change.submitting || change.stale}
          aria-busy={change.submitting || undefined}
        >
          {change.submitting ? 'Cancelling…' : change.error != null ? 'Try again' : 'Confirm cancellation'}
        </Button>
        <Button type="button" onClick={close} disabled={change.submitting}>Keep my plan</Button>
      </div>
    </Dialog>
  );
}
