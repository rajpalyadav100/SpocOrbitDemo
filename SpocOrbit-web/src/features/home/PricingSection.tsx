import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { listPlans } from '../../api/plansApi';
import type { Plan } from '../../types/billing';
import { TRIAL_PATH } from '../../components/publicNav';
import { PLAN_DISPLAY, PRICING } from './homeContent';
import { useSignedIn } from './useSignedIn';
// FE-PRICE-001: catalog helpers shared with the /pricing page.
import { BILLING_PATH, findPlan, formatPrice } from '../pricing/pricingLib';

/**
 * FE-HOME-001 §7: four plan cards. Prices come from GET /v1/plans (public); the card text and "Popular" flag are
 * display copy. While loading or if the API fails, the approved prices keep the layout intact.
 * Buttons reuse the existing flows: registration when signed out, Plans & billing (upgrade/checkout) when signed in.
 */
export function PricingSection() {
  const signedIn = useSignedIn();
  const [plans, setPlans] = useState<Plan[]>([]);

  useEffect(() => {
    let active = true;
    listPlans()
      .then((p) => { if (active) setPlans(p); })
      .catch(() => { /* the fallback prices stay visible; pricing is informational here */ });
    return () => { active = false; };
  }, []);

  return (
    <section id="pricing" className="so-home-section so-home-pricing" aria-labelledby="so-home-pricing-title">
      <div className="so-public-container">
        <h2 id="so-home-pricing-title" className="so-home-heading">
          {PRICING.titleLead} <span className="so-home-accent">{PRICING.titleAccent}</span>
        </h2>
        <p className="so-home-subheading">{PRICING.subtitle}</p>
        <ul className="so-home-pricing__grid">
          {PLAN_DISPLAY.map((d) => {
            const plan = findPlan(plans, d.code);
            const price = plan ? formatPrice(plan.monthlyPrice, plan.currency) : formatPrice(d.fallbackPrice, 'USD');
            const to = signedIn ? BILLING_PATH : d.code === 'free' ? TRIAL_PATH : `${TRIAL_PATH}?plan=${encodeURIComponent(plan?.code ?? d.name)}`;
            return (
              <li key={d.code} className={`so-home-plan${d.popular ? ' so-home-plan--popular' : ''}`} data-testid={`plan-${d.code}`}>
                <div className="so-home-plan__head">
                  <h3 className="so-home-plan__name">{plan?.name ?? d.name}</h3>
                  {d.popular && <span className="so-home-plan__badge">{PRICING.popularLabel}</span>}
                </div>
                <p className="so-home-plan__description">{d.description}</p>
                <p className="so-home-plan__price">
                  <span className="so-home-plan__amount">{price}</span> <span className="so-home-plan__period">/mo</span>
                </p>
                <Link
                  to={to}
                  className={`so-home-btn so-home-btn--block ${d.popular ? 'so-home-btn--primary' : 'so-home-btn--outline'}`}
                  aria-label={`${d.cta}: ${plan?.name ?? d.name}`}
                >
                  {d.cta}
                </Link>
              </li>
            );
          })}
        </ul>
      </div>
    </section>
  );
}
