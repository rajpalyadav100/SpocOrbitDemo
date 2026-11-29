import { useCallback, useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { listPlans } from '../../api/plansApi';
import type { Plan } from '../../types/billing';
import { Rocket } from '../../components/icons';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { useSignedIn } from '../home/useSignedIn';
import { BILLING_TOGGLE, COMPARISON, PLANS_HEADING, PRICING_CTA, PRICING_PLANS } from './pricingContent';
import { findPlan, parseInterval, planCtaTarget, type BillingInterval } from './pricingLib';
import { PricingHero } from './PricingHero';
import { BillingToggle } from './BillingToggle';
import { PlanCard } from './PlanCard';
import { PlanComparisonTable } from './PlanComparisonTable';
import { FaqSection } from './FaqSection';

/**
 * FE-PRICE-001: public Pricing & Plans page (/pricing), rendered inside PublicLayout (shared header and footer).
 * One catalog request (GET /v1/plans, public) feeds the cards and the comparison table. The billing interval lives in
 * `?interval=` (replace, no reload). While loading or if the catalog fails, the approved values keep the layout intact.
 */
export function PricingPage() {
  const signedIn = useSignedIn();
  const [params, setParams] = useSearchParams();
  const interval = parseInterval(params.get('interval'));
  const [plans, setPlans] = useState<Plan[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    listPlans()
      .then((p) => { if (active) setPlans(p); })
      .catch(() => { /* approved values stay visible; plan buttons still lead to the existing flows */ })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  const changeInterval = useCallback((next: BillingInterval) => {
    setParams((prev) => {
      const p = new URLSearchParams(prev);
      if (next === 'month') p.delete('interval');
      else p.set('interval', next);
      return p;
    }, { replace: true });
  }, [setParams]);

  // Checkout accepts monthly only until yearly prices are configured (see BILLING_TOGGLE.yearlyAvailable).
  const billedInterval: BillingInterval = BILLING_TOGGLE.yearlyAvailable ? interval : 'month';

  const columns = useMemo(
    () => PRICING_PLANS.map((content) => ({ content, plan: findPlan(plans, content.code) })),
    [plans],
  );

  return (
    <div className="so-home so-mkt so-pricing">
      <PricingHero />

      <section className="so-home-section so-pricing-plans" aria-labelledby="so-pricing-plans-title">
        <div className="so-public-container">
          <h2 id="so-pricing-plans-title" className="so-home-heading">
            {PLANS_HEADING.titleLead}<span className="so-home-accent">{PLANS_HEADING.titleAccent}</span>{PLANS_HEADING.titleTail}
          </h2>
          <p className="so-home-subheading so-pricing-plans__subtitle">{PLANS_HEADING.subtitle}</p>
          <BillingToggle value={interval} onChange={changeInterval} />
          <ul className="so-pricing-plans__grid" aria-busy={loading}>
            {columns.map(({ content, plan }) => (
              <PlanCard
                key={content.code}
                content={content}
                plan={plan}
                to={planCtaTarget(plan?.code ?? content.name, billedInterval, signedIn)}
              />
            ))}
          </ul>
        </div>
      </section>

      <section className="so-home-section so-home-section--tight so-pricing-compare" aria-labelledby="so-pricing-compare-title">
        <div className="so-public-container">
          <h2 id="so-pricing-compare-title" className="so-home-heading so-pricing-compare__title">{COMPARISON.title}</h2>
          <PlanComparisonTable title={COMPARISON.title} featureHeader={COMPARISON.featureHeader} rows={COMPARISON.rows} columns={columns} />
        </div>
      </section>

      <FaqSection />

      <FeatureFinalCta content={PRICING_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
