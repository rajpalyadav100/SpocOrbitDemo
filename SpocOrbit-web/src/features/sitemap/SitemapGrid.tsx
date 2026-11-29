import { SITEMAP_SEARCH as S } from './sitemapContent';
import type { SitemapGroup } from './sitemapLib';
import { SitemapCategoryCard } from './SitemapCategoryCard';

interface Props {
  query: string;
  groups: SitemapGroup[];
  onClear: () => void;
}

const plural = (n: number): string => `${n} ${n === 1 ? 'page' : 'pages'}`;

/**
 * FE-SITEMAP-001 §5/§6: the six category cards. While a search is active the same cards show only the matching pages,
 * with a result count and Clear search; no match shows the empty state. Without a search the grid is the approved layout.
 */
export function SitemapGrid({ query, groups, onClear }: Props) {
  const count = groups.reduce((n, g) => n + g.entries.length, 0);
  return (
    <section className="so-sitemap-section" aria-labelledby="so-sitemap-pages-title">
      <div className="so-public-container">
        <h2 id="so-sitemap-pages-title" className="visually-hidden">
          {query ? `Results for “${query}”` : 'All pages'}
        </h2>
        {query && (
          <div className="so-sitemap-results">
            <p className="so-sitemap-results__count" role="status">{plural(count)} found for “{query}”</p>
            <button type="button" className="so-home-btn so-home-btn--outline so-home-btn--sm" onClick={onClear}>{S.clear}</button>
          </div>
        )}
        {count === 0 ? (
          <div className="so-empty so-sitemap-empty">
            <p className="so-empty__title">{S.emptyTitle}</p>
            <p className="so-text-muted">{S.emptyText}</p>
          </div>
        ) : (
          <ul className="so-sitemap-grid">
            {groups.map((g) => <SitemapCategoryCard key={g.category.key} group={g} />)}
          </ul>
        )}
      </div>
    </section>
  );
}
