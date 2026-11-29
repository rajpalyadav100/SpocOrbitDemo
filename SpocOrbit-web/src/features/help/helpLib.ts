import { HELP_PATH } from '../../components/publicNav';
import { HELP_CATEGORIES, TOPIC_LABELS, TYPE_LABELS } from './helpContent';
import type { HelpArticle, HelpCategoryKey, HelpContentType, HelpFilter, HelpTopic, HelpTopicKey } from './helpTypes';

/**
 * FE-HELP-001: URL parsing, search, counts and links for the Help Center. Pure functions over the static articles;
 * when a help-content API exists, searchArticles/categoryCounts/featuredArticles are the seam it replaces.
 */

const CATEGORY_KEYS = HELP_CATEGORIES.map((c) => c.key);
const TYPE_KEYS = Object.keys(TYPE_LABELS) as HelpContentType[];
const TOPIC_KEYS = Object.keys(TOPIC_LABELS) as HelpTopicKey[];

const pick = <T extends string>(allowed: readonly T[], value: string | null): T | null =>
  allowed.includes(value as T) ? (value as T) : null;

/** Reads ?q=&category=&type=&topic=; unknown values are ignored. */
export const toHelpFilter = (params: URLSearchParams): HelpFilter => ({
  q: (params.get('q') ?? '').trim(),
  category: pick(CATEGORY_KEYS, params.get('category')),
  type: pick(TYPE_KEYS, params.get('type')),
  topic: pick(TOPIC_KEYS, params.get('topic')),
});

export const isFiltered = (f: HelpFilter): boolean => Boolean(f.q || f.category || f.type || f.topic);

export const categoryTitle = (key: HelpCategoryKey): string => HELP_CATEGORIES.find((c) => c.key === key)?.title ?? key;

const matchesQuery = (a: HelpArticle, needle: string): boolean =>
  !needle || [a.title, a.description, categoryTitle(a.category), ...a.keywords].some((t) => t.toLowerCase().includes(needle));

/** Every active filter must match; the search term matches title, description, category and keywords. */
export function searchArticles(articles: HelpArticle[], f: HelpFilter): HelpArticle[] {
  const needle = f.q.toLowerCase();
  return articles.filter(
    (a) =>
      (!f.category || a.category === f.category) &&
      (!f.type || a.type === f.type) &&
      (!f.topic || a.keywords.includes(f.topic)) &&
      matchesQuery(a, needle),
  );
}

/** Article count per category, computed from the content (never the reference values). */
export function categoryCounts(articles: HelpArticle[]): Record<HelpCategoryKey, number> {
  const counts = Object.fromEntries(CATEGORY_KEYS.map((k) => [k, 0])) as Record<HelpCategoryKey, number>;
  articles.forEach((a) => { counts[a.category] += 1; });
  return counts;
}

export const featuredArticles = (articles: HelpArticle[]): HelpArticle[] =>
  articles.filter((a) => a.featuredOrder !== undefined).sort((a, b) => (a.featuredOrder ?? 0) - (b.featuredOrder ?? 0));

export const articlesLabel = (n: number): string => `${n} ${n === 1 ? 'Article' : 'Articles'}`;

export const helpArticlePath = (slug: string): string => `${HELP_PATH}/articles/${slug}`;

export const categoryPath = (key: HelpCategoryKey): string => `${HELP_PATH}?category=${key}`;

export const topicPath = (t: HelpTopic): string =>
  'category' in t ? categoryPath(t.category) : `${HELP_PATH}?topic=${t.topic}`;

/** Heading of the results panel for the active filters, e.g. "Getting Started" or "Results for “audit”". */
export function filterLabel(f: HelpFilter): string {
  const parts = [
    f.category && categoryTitle(f.category),
    f.topic && TOPIC_LABELS[f.topic],
    f.type && (f.type === 'video' ? 'Video Tutorials' : `${TYPE_LABELS[f.type]}s`),
  ].filter(Boolean) as string[];
  if (f.q) parts.push(`Results for “${f.q}”`);
  return parts.join(' · ');
}
