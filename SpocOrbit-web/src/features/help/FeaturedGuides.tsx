import { FEATURED_SECTION as S } from './helpContent';
import type { HelpArticle } from './helpTypes';
import { FeaturedGuideRow } from './FeaturedGuideRow';

/** FE-HELP-001 §5: Featured Guides, the featured articles in their configured order. */
export function FeaturedGuides({ articles }: { articles: HelpArticle[] }) {
  return (
    <section className="so-help-featured" aria-labelledby="so-help-featured-title">
      <h2 id="so-help-featured-title" className="so-help-title">
        {S.titleLead}<span className="so-home-accent">{S.titleAccent}</span>
      </h2>
      <p className="so-help-subtitle">{S.description}</p>
      <ul className="so-help-guide-list">
        {articles.map((a) => (
          <li key={a.slug}><FeaturedGuideRow article={a} /></li>
        ))}
      </ul>
    </section>
  );
}
