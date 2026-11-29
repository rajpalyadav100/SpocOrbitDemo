import { BLOG_CATEGORIES, categoryLabel } from './blogContent';
import type { BlogCategoryFilter, BlogPost, BlogQuery, BlogQueryResult } from './blogTypes';

/**
 * FE-BLOG-001: filtering, search, pagination and formatting for the Blog page. Pure functions over the static posts;
 * when a blog API exists, queryPosts/categoryCounts are the seam it replaces.
 */

/** Grid cards per page (the reference shows two rows of three under the featured card). */
export const BLOG_PAGE_SIZE = 6;

const CATEGORY_KEYS = BLOG_CATEGORIES.map((c) => c.key);

/** Parses the ?category= value; anything unknown falls back to All Posts. */
export const toCategoryFilter = (value: string | null): BlogCategoryFilter =>
  CATEGORY_KEYS.includes(value as BlogCategoryFilter) ? (value as BlogCategoryFilter) : 'all';

const matchesQuery = (post: BlogPost, needle: string): boolean =>
  !needle || [post.title, post.excerpt ?? '', categoryLabel(post.category)].some((t) => t.toLowerCase().includes(needle));

/** Category and search combine; the featured post leads page 1 when it matches; out-of-range pages are clamped. */
export function queryPosts(posts: BlogPost[], { category, q, page, pageSize }: BlogQuery): BlogQueryResult {
  const needle = q.trim().toLowerCase();
  const matches = posts.filter((p) => (category === 'all' || p.category === category) && matchesQuery(p, needle));
  const featured = matches.find((p) => p.featured) ?? null;
  const rest = matches.filter((p) => p !== featured);
  const totalPages = Math.max(1, Math.ceil(rest.length / pageSize));
  const current = Math.min(Math.max(1, Math.floor(page) || 1), totalPages);
  return {
    featured: current === 1 ? featured : null,
    items: rest.slice((current - 1) * pageSize, current * pageSize),
    page: current,
    totalPages,
    total: matches.length,
  };
}

/** Article count per category, computed from the content (never hard-coded). */
export function categoryCounts(posts: BlogPost[]): Record<BlogCategoryFilter, number> {
  const counts = Object.fromEntries(CATEGORY_KEYS.map((k) => [k, 0])) as Record<BlogCategoryFilter, number>;
  posts.forEach((p) => { counts[p.category] += 1; });
  counts.all = posts.length;
  return counts;
}

const DATE_FORMAT = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' });

/** "2026-11-18" → "Nov 18, 2026" (UTC, so the day never shifts with the visitor's time zone). */
export const formatPostDate = (iso: string): string => DATE_FORMAT.format(new Date(`${iso}T00:00:00Z`));

export const readTimeLabel = (minutes: number): string => `${minutes} min read`;

export const articlePath = (slug: string): string => `/blog/${slug}`;

/** Error message shown while no newsletter integration exists (never a fake success). */
export const NEWSLETTER_UNAVAILABLE = "Newsletter sign-up isn't available yet. Please check back soon.";

/**
 * Newsletter subscription. No newsletter API or provider integration exists yet, so this always rejects; wire the
 * real call here (an api/*Api.ts function) when the backend endpoint ships. No provider credentials belong in the FE.
 */
export const subscribeToNewsletter: (email: string) => Promise<void> = async () => {
  throw new Error(NEWSLETTER_UNAVAILABLE);
};
