import { SITEMAP_CATEGORIES, type SitemapCategory, type SitemapEntry } from './sitemapContent';

/** FE-SITEMAP-001: search and grouping over the sitemap config. Pure functions; the frontend config is the only data. */

export interface SitemapGroup {
  category: SitemapCategory;
  entries: SitemapEntry[];
}

/** Reads ?q= (trimmed). */
export const toSitemapQuery = (params: URLSearchParams): string => (params.get('q') ?? '').trim();

const categoryTitle = (e: SitemapEntry): string => SITEMAP_CATEGORIES.find((c) => c.key === e.category)?.title ?? '';

/** Partial, case-insensitive match on page title, category name and keywords. An empty query matches everything. */
export function searchSitemap(entries: SitemapEntry[], q: string): SitemapEntry[] {
  const needle = q.trim().toLowerCase();
  if (!needle) return entries;
  return entries.filter((e) => [e.title, categoryTitle(e), ...(e.keywords ?? [])].some((t) => t.toLowerCase().includes(needle)));
}

/** Entries grouped by category in the fixed card order; categories without entries are left out. */
export function groupByCategory(entries: SitemapEntry[]): SitemapGroup[] {
  return SITEMAP_CATEGORIES
    .map((category) => ({ category, entries: entries.filter((e) => e.category === category.key) }))
    .filter((g) => g.entries.length > 0);
}
