import { forwardRef } from 'react';
import type { HelpArticle } from './helpTypes';
import { FeaturedGuideRow } from './FeaturedGuideRow';

interface Props {
  label: string;
  articles: HelpArticle[];
  onClear: () => void;
}

const plural = (n: number): string => `${n} ${n === 1 ? 'article' : 'articles'}`;

/**
 * FE-HELP-001 §10: results for the active search / topic / category / type, rendered only while a filter is active so
 * the default page stays exactly the approved layout. Rows reuse FeaturedGuideRow.
 */
export const HelpResults = forwardRef<HTMLElement, Props>(function HelpResults({ label, articles, onClear }, ref) {
  return (
    <section ref={ref} className="so-help-section so-help-results" aria-labelledby="so-help-results-title">
      <div className="so-public-container">
        <div className="so-help-results__head">
          <h2 id="so-help-results-title" className="so-help-results__title">{label}</h2>
          <button type="button" className="so-home-btn so-home-btn--outline so-home-btn--sm" onClick={onClear}>
            Clear search
          </button>
        </div>
        <p className="so-text-muted so-help-results__count" role="status">{plural(articles.length)} found</p>
        {articles.length === 0 ? (
          <div className="so-empty so-help-results__empty">
            <p className="so-empty__title">No help articles found</p>
            <p className="so-text-muted">Try a different keyword, browse a category below, or contact our support team.</p>
          </div>
        ) : (
          <ul className="so-help-guide-list">
            {articles.map((a) => (
              <li key={a.slug}><FeaturedGuideRow article={a} /></li>
            ))}
          </ul>
        )}
      </div>
    </section>
  );
});
