import { Dialog } from '../../components/Dialog';
import { Button } from '../../components/Button';
import { reactivateSubscription } from '../../api/plansApi';
import { BillingErrorMessage } from './BillingErrorMessage';
import { useSubscriptionChange } from './useSubscriptionChange';
import { dateText } from './billingLib';
import type { CurrentPlan, SubscriptionChangeResult } from '../../types/billing';

interface Props {
  current: CurrentPlan;
  onClose: () => void;
  onStale: () => void;
  onDone: (result: SubscriptionChangeResult) => void;
}

/** BILL-XXX-FE (FE-06): only mounted when the backend says `canReactivate`. */
export function ReactivatePlanDialog({ current, onClose, onStale, onDone }: Props) {
  const change = useSubscriptionChange(reactivateSubscription, onStale, onDone);
  const ends = dateText(current.cancellationEffectiveAt);

  const close = () => {
    if (change.busy.current) return;
    onClose();
  };

  return (
    <Dialog title={`Resume ${current.plan.name} plan`} onClose={close} className="so-bill__dialog">
      <p className="so-small">
        Your scheduled cancellation{ends ? ` on ${ends}` : ''} will be removed and {current.plan.name} continues to renew as normal.
      </p>
      {change.error != null && <BillingErrorMessage error={change.error} />}
      <div className="so-dialog__foot">
        <Button
          type="button"
          variant="primary"
          onClick={() => { void change.submit(); }}
          disabled={change.submitting || change.stale}
          aria-busy={change.submitting || undefined}
        >
          {change.submitting ? 'Resuming…' : change.error != null ? 'Try again' : 'Resume plan'}
        </Button>
        <Button type="button" onClick={close} disabled={change.submitting}>Not now</Button>
      </div>
    </Dialog>
  );
}
