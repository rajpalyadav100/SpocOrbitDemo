import { useMemo, useRef } from 'react';
import { useSearchParams } from 'react-router-dom';
import { BarsOutline } from '../../components/icons';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { BLOG_CTA, BLOG_POSTS } from './blogContent';
import { BLOG_PAGE_SIZE, categoryCounts, queryPosts, toCategoryFilter } from './blogLib';
import type { BlogCategoryFilter } from './blogTypes';
import { BlogHero } from './BlogHero';
import { CategoryNav } from './CategoryNav';
import { FeaturedArticleCard } from './FeaturedArticleCard';
import { ArticleCard } from './ArticleCard';
import { BlogPagination } from './BlogPagination';
import { BlogSearch } from './BlogSearch';
import { CategorySidebar } from './CategorySidebar';
import { PopularPosts } from './PopularPosts';
import { NewsletterForm } from './NewsletterForm';

const plural = (n: number): string => `${n} ${n === 1 ? 'article' : 'articles'}`;

/**
 * FE-BLOG-001: public SEO Resources & Blog page (/blog), inside PublicLayout (shared header and footer), in the approved
 * reference's section order. Category, search and page live in the URL (?category=&q=&page=) so the view can be shared
 * and the back button works. Content is static (no blog API yet); see blogLib.ts.
 */
export function BlogPage() {
  const [params, setParams] = useSearchParams();
  const category = toCategoryFilter(params.get('category'));
  const q = params.get('q') ?? '';
  const requestedPage = Number(params.get('page') ?? '1');
  const listRef = useRef<HTMLDivElement>(null);

  const result = useMemo(
    () => queryPosts(BLOG_POSTS, { category, q, page: requestedPage, pageSize: BLOG_PAGE_SIZE }),
    [category, q, requestedPage],
  );
  const counts = useMemo(() => categoryCounts(BLOG_POSTS), []);

  /** Any filter change returns to page 1; default values are left out of the URL. */
  const update = (next: { category?: BlogCategoryFilter; q?: string; page?: number }) => {
    const c = next.category ?? category;
    const s = (next.q ?? q).trim();
    const p = next.page ?? 1;
    const sp = new URLSearchParams();
    if (c !== 'all') sp.set('category', c);
    if (s) sp.set('q', s);
    if (p > 1) sp.set('page', String(p));
    setParams(sp);
  };

  const changePage = (p: number) => {
    update({ page: p });
    listRef.current?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
  };

  const status = q ? `${plural(result.total)} found for “${q}”` : `Showing ${plural(result.total)}`;

  return (
    <div className="so-home so-mkt so-blog">
      <BlogHero />
      <CategoryNav active={category} onSelect={(c) => update({ category: c })} />

      <div className="so-public-container so-blog-body">
        <section className="so-blog-main" ref={listRef} aria-labelledby="so-blog-articles-title">
          <h2 id="so-blog-articles-title" className="visually-hidden">Articles</h2>
          <p className="visually-hidden" role="status">{status}</p>

          {result.total === 0 ? (
            <div className="so-empty so-blog-empty">
              <p className="so-empty__title">No articles found</p>
              <p className="so-text-muted">Try a different search term or category.</p>
              <button type="button" className="so-home-btn so-home-btn--outline so-home-btn--sm" onClick={() => update({ category: 'all', q: '' })}>
                Show all posts
              </button>
            </div>
          ) : (
            <>
              {result.featured && <FeaturedArticleCard post={result.featured} />}
              {result.items.length > 0 && (
                <ul className="so-blog-grid">
                  {result.items.map((post) => (
                    <li key={post.slug}><ArticleCard post={post} /></li>
                  ))}
                </ul>
              )}
              <BlogPagination page={result.page} totalPages={result.totalPages} onChange={changePage} />
            </>
          )}
        </section>

        <aside className="so-blog-sidebar" aria-label="Blog sidebar">
          <BlogSearch query={q} onSearch={(s) => update({ q: s })} />
          <CategorySidebar active={category} counts={counts} onSelect={(c) => update({ category: c })} />
          <PopularPosts />
          <NewsletterForm />
        </aside>
      </div>

      <FeatureFinalCta content={BLOG_CTA} icon={<BarsOutline size={56} strokeWidth={1.8} />} art={<CtaGrowthArt />} />
    </div>
  );
}
