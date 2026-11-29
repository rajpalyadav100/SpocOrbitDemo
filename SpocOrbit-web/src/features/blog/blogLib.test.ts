import { describe, expect, it } from 'vitest';
import { BLOG_POSTS } from './blogContent';
import { BLOG_PAGE_SIZE, categoryCounts, formatPostDate, queryPosts } from './blogLib';

const all = { category: 'all' as const, q: '', page: 1, pageSize: BLOG_PAGE_SIZE };

// FE-BLOG-001
describe('blogLib', () => {
  it('returns the featured post plus the six grid posts on one page by default', () => {
    const r = queryPosts(BLOG_POSTS, all);
    expect(r.featured?.title).toBe('A Complete Guide to On-Page SEO in 2026');
    expect(r.items).toHaveLength(6);
    expect(r).toMatchObject({ page: 1, totalPages: 1, total: 7 });
  });

  it('filters by category and combines it with a case-insensitive title search', () => {
    expect(queryPosts(BLOG_POSTS, { ...all, category: 'on-page-seo' }).total).toBe(2);

    // Matches the checklist title and the featured excerpt ("…a step-by-step checklist…"); nothing outside On-Page SEO.
    const r = queryPosts(BLOG_POSTS, { ...all, category: 'on-page-seo', q: 'CHECKLIST' });
    expect(r.featured?.title).toBe('A Complete Guide to On-Page SEO in 2026');
    expect(r.items.map((p) => p.title)).toEqual(['On-Page SEO Checklist: 20 Key Items to Follow']);
    expect(queryPosts(BLOG_POSTS, { ...all, category: 'seo-basics', q: 'checklist' }).total).toBe(0);

    expect(queryPosts(BLOG_POSTS, { ...all, q: 'no such article' }).total).toBe(0);
  });

  it('paginates the grid and clamps out-of-range pages', () => {
    const r = queryPosts(BLOG_POSTS, { ...all, pageSize: 4, page: 9 });
    expect(r).toMatchObject({ page: 2, totalPages: 2, featured: null });
    expect(r.items).toHaveLength(2);
  });

  it('computes category counts and formats dates as in the reference', () => {
    expect(categoryCounts(BLOG_POSTS)).toEqual({
      all: 7, 'seo-basics': 1, 'on-page-seo': 2, 'off-page-seo': 1, 'ai-automation': 1, 'case-studies': 1, 'product-updates': 1,
    });
    expect(formatPostDate('2026-11-18')).toBe('Nov 18, 2026');
  });
});
