import { memo } from 'react';
import { Link } from 'react-router-dom';
import { Check } from '../../components/icons';
import type { Plan } from '../../types/billing';
import { POPULAR_LABEL, type PricingPlanContent } from './pricingContent';
import { formatPrice, planLimit } from './pricingLib';

interface Props {
  content: PricingPlanContent;
  /** The matching catalog plan; absent while loading or when the catalog lacks it (approved copy is shown). */
  plan?: Plan;
  /** Destination of the plan button (keeps plan and interval). */
  to: string;
}

/**
 * FE-PRICE-001 §4: one subscription card (icon, name, description, monthly price, features, button).
 * Price and the website / page limits come from the catalog; `popular` gives the Pro emphasis and the Most Popular badge.
 */
function PlanCardImpl({ content: c, plan, to }: Props) {
  const Icon = c.icon;
  const name = plan?.name ?? c.name;
  const price = plan ? formatPrice(plan.monthlyPrice, plan.currency) : formatPrice(c.fallbackPrice, 'USD');
  const titleId = `so-pricing-plan-${c.code}`;

  return (
    <li className={`so-pricing-plan${c.popular ? ' so-pricing-plan--popular' : ''}`} data-testid={`pricing-plan-${c.code}`} aria-labelledby={titleId}>
      {c.popular && <span className="so-pricing-plan__badge">{POPULAR_LABEL}</span>}
      <div className="so-pricing-plan__head">
        <span className="so-pricing-plan__icon" aria-hidden="true"><Icon size={30} strokeWidth={1.6} /></span>
        <div>
          <h3 id={titleId} className="so-pricing-plan__name">{name}</h3>
          <p className="so-pricing-plan__description">{c.description}</p>
        </div>
      </div>
      <p className="so-pricing-plan__price">
        <span className="so-pricing-plan__amount">{price}</span> <span className="so-pricing-plan__period">/month</span>
      </p>
      <ul className="so-pricing-plan__features">
        {c.features.map((f) => {
          const limit = f.limitCode && f.format ? planLimit(plan, f.limitCode) : undefined;
          const text = limit === undefined || limit === false || !f.format ? f.text : f.format(limit);
          return (
            <li key={f.text}>
              <Check size={16} strokeWidth={2.6} className="so-pricing-plan__tick" /> {text}
            </li>
          );
        })}
      </ul>
      <Link
        to={to}
        className={`so-home-btn so-home-btn--block so-pricing-plan__cta ${c.popular ? 'so-home-btn--primary' : 'so-home-btn--outline'}`}
        aria-label={`${c.cta}: ${name}`}
      >
        {c.cta}
      </Link>
    </li>
  );
}

export const PlanCard = memo(PlanCardImpl);
