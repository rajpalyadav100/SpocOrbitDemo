import { Button } from '../../components/Button';
import { priceText } from './billingLib';
import type { Plan } from '../../types/billing';

/** FE-FIX-BILL-001: Upgrade for a higher plan. The caller only renders it for the Owner. */
export function UpgradeButton({ plan, onUpgrade }: { plan: Plan; onUpgrade: (plan: Plan) => void }) {
  return (
    <Button type="button" variant="primary" onClick={() => onUpgrade(plan)} aria-label={`Upgrade to ${plan.name}, ${priceText(plan)} per month`}>
      Upgrade
    </Button>
  );
}
