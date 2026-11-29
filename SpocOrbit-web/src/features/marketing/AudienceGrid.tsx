import type { MarketingFeature } from './marketingTypes';
import { MarketingFeatureCard } from './MarketingFeatureCard';

/** FE-MKT-002 §6: "Ideal For" heading and four compact audience cards (static, not links). */
export function AudienceGrid({ title, audiences }: { title: string; audiences: MarketingFeature[] }) {
  return (
    <section className="so-home-section so-mkt-audience" aria-labelledby="so-mkt-audience-title">
      <div className="so-public-container">
        <h2 id="so-mkt-audience-title" className="so-home-heading">{title}</h2>
        <ul className="so-mkt-audience__grid">
          {audiences.map((a) => (
            <li key={a.title}>
              <MarketingFeatureCard {...a} plainIcon compact />
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
