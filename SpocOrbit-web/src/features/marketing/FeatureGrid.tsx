import type { FeatureGridContent } from './marketingTypes';
import { MarketingFeatureCard } from './MarketingFeatureCard';

/**
 * FE-MKT-001 §3 / FE-MKT-002 §3: "Complete <accent> <tail>" heading and eight static cards in a 4×2 grid.
 * `plainIcons` renders the icons without the tinted tile (Off-Page reference).
 */
export function FeatureGrid({ content: c, plainIcons = false }: { content: FeatureGridContent; plainIcons?: boolean }) {
  return (
    <section className="so-home-section so-mkt-analysis" aria-labelledby="so-mkt-analysis-title">
      <div className="so-public-container">
        <h2 id="so-mkt-analysis-title" className="so-home-heading">
          {c.titleLead} <span className="so-home-accent">{c.titleAccent}</span> {c.titleTail}
        </h2>
        <p className="so-home-subheading">{c.subtitle}</p>
        <ul className="so-mkt-analysis__grid">
          {c.cards.map((card) => (
            <li key={card.title}>
              <MarketingFeatureCard {...card} plainIcon={plainIcons} />
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
