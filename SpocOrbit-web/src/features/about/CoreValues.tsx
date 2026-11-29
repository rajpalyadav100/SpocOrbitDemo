import { MarketingFeatureCard } from '../marketing/MarketingFeatureCard';
import { CORE_VALUES } from './aboutContent';

/** FE-ABOUT-001 §5: centred heading and the four value cards, in the approved order. */
export function CoreValues() {
  return (
    <section className="so-home-section so-about-values" aria-labelledby="so-about-values-title">
      <div className="so-public-container">
        <h2 id="so-about-values-title" className="so-home-heading">{CORE_VALUES.title}</h2>
        <p className="so-home-subheading">{CORE_VALUES.subtitle}</p>
        <ul className="so-about-values__grid">
          {CORE_VALUES.items.map((v) => (
            <li key={v.title}>
              <MarketingFeatureCard {...v} />
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
