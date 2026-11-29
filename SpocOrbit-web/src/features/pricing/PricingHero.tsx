import { CircleCheck, Crown } from '../../components/icons';
import { PRICING_HERO as H } from './pricingContent';
import { PricingDashboardPreview } from './PricingDashboardPreview';

/**
 * FE-PRICE-001 §2: two-column pricing hero (label, heading, description, trust line, laptop illustration).
 * Uses the public hero styles of the feature pages; the reference has no hero buttons, so FeatureHero is not reused.
 */
export function PricingHero() {
  return (
    <section className="so-home-hero so-mkt-hero so-pricing-hero" aria-labelledby="so-pricing-hero-title">
      <div className="so-public-container so-home-hero__inner so-mkt-hero__inner">
        <div className="so-home-hero__copy">
          <p className="so-mkt-hero__label so-pricing-hero__label">
            <span className="so-mkt-hero__label-icon" aria-hidden="true"><Crown size={14} /></span>
            {H.label}
          </p>
          <h1 id="so-pricing-hero-title" className="so-home-hero__title so-mkt-hero__title so-pricing-hero__title">
            <span className="so-mkt-hero__line">{H.titleLine} </span>
            <span className="so-mkt-hero__line">
              {H.titleLead}<span className="so-home-accent">{H.titleAccent}</span>
            </span>
          </h1>
          <p className="so-home-hero__description so-mkt-hero__description">{H.description}</p>
          <ul className="so-home-hero__trust so-pricing-hero__trust">
            {H.trust.map((t) => (
              <li key={t}>
                <CircleCheck size={18} className="so-pricing-hero__tick" /> {t}
              </li>
            ))}
          </ul>
        </div>
        <div className="so-home-hero__visual">
          <PricingDashboardPreview />
        </div>
      </div>
    </section>
  );
}
