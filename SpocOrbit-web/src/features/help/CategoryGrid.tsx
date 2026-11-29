import { HELP_CATEGORIES, HELP_CATEGORIES_SECTION as S } from './helpContent';
import type { HelpCategoryKey } from './helpTypes';
import { HelpCategoryCard } from './HelpCategoryCard';

/** FE-HELP-001 §4: Browse by Category, eight cards in a 4 × 2 grid (fixed order). */
export function CategoryGrid({ counts }: { counts: Record<HelpCategoryKey, number> }) {
  return (
    <section className="so-help-section" aria-labelledby="so-help-cats-title">
      <div className="so-public-container">
        <h2 id="so-help-cats-title" className="so-help-title">
          {S.titleLead}<span className="so-home-accent">{S.titleAccent}</span>
        </h2>
        <p className="so-help-subtitle">{S.description}</p>
        <ul className="so-help-cat-grid">
          {HELP_CATEGORIES.map((c) => (
            <li key={c.key}><HelpCategoryCard category={c} count={counts[c.key]} /></li>
          ))}
        </ul>
      </div>
    </section>
  );
}
