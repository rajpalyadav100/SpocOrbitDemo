import { ChainLink, ChartColumn, FileText, LayoutDashboard, Megaphone, Search, Sparkles } from '../../components/icons';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import type { BlogAuthor, BlogCategory, BlogCategoryKey, BlogImage, BlogPost, PopularPost } from './blogTypes';

/**
 * FE-BLOG-001: copy, categories and articles of the public Blog page, taken from the approved reference.
 * Article content is reference content awaiting business sign-off (see FE-BLOG-001-NOTES.md). There is no blog/CMS API
 * yet; blogLib.ts is the single place that reads these posts, so an API can replace this module later.
 */

export const BLOG_HERO = {
  label: 'Resources',
  titleLead: 'Insights, Guides & Updates',
  titleTail: 'for ',
  titleAccent: 'SEO Growth',
  description: 'Explore expert articles, practical guides, product updates and industry insights to grow your website and business with SEO.',
};

/** Exact order of the reference (category pills and the Categories sidebar). */
export const BLOG_CATEGORIES: BlogCategory[] = [
  { key: 'all', label: 'All Posts', icon: LayoutDashboard },
  { key: 'seo-basics', label: 'SEO Basics', icon: Search },
  { key: 'on-page-seo', label: 'On-Page SEO', icon: FileText },
  { key: 'off-page-seo', label: 'Off-Page SEO', icon: ChainLink },
  { key: 'ai-automation', label: 'AI & Automation', icon: Sparkles },
  { key: 'case-studies', label: 'Case Studies', icon: ChartColumn },
  { key: 'product-updates', label: 'Product Updates', icon: Megaphone },
];

export const categoryLabel = (key: BlogCategoryKey): string => BLOG_CATEGORIES.find((c) => c.key === key)?.label ?? key;

export const BLOG_AUTHOR: BlogAuthor = { name: 'Rajpal Yadav', avatar: '/marketing/blog/author-rajpal-yadav.webp' };

/** Approved artwork from the reference design; width/height are the files' pixel sizes (they set each slot's aspect ratio). */
const img = (name: string, alt: string, width: number, height: number): BlogImage => ({ src: `/marketing/blog/${name}.webp`, alt, width, height });

export const BLOG_HERO_IMAGE = img('hero-blog-illustration', '', 544, 220);

/** Featured article first, then the six grid articles in reference order (newest first). */
export const BLOG_POSTS: BlogPost[] = [
  {
    slug: 'complete-guide-to-on-page-seo-2026',
    title: 'A Complete Guide to On-Page SEO in 2026',
    excerpt: 'Learn the key on-page SEO factors, best practices and a step-by-step checklist to improve your search rankings.',
    category: 'on-page-seo',
    date: '2026-11-18',
    readMinutes: 8,
    image: img('featured-on-page-seo-guide', 'Laptop showing an SEO growth chart', 280, 234),
    featured: true,
  },
  {
    slug: 'what-is-seo-beginners-guide-2026',
    title: "What is SEO? A Beginner's Guide for 2026",
    category: 'seo-basics',
    date: '2026-11-15',
    readMinutes: 6,
    image: img('what-is-seo', 'Laptop showing a search results page with a rising trend', 200, 128),
  },
  {
    slug: 'backlink-strategies-that-work-2026',
    title: 'Backlink Strategies That Still Work in 2026',
    category: 'off-page-seo',
    date: '2026-11-10',
    readMinutes: 7,
    image: img('backlink-strategies', 'Interlocked chain links representing backlinks', 197, 128),
  },
  {
    slug: 'on-page-seo-checklist-20-items',
    title: 'On-Page SEO Checklist: 20 Key Items to Follow',
    category: 'on-page-seo',
    date: '2026-11-09',
    readMinutes: 9,
    image: img('on-page-seo-checklist', 'Laptop showing a completed checklist', 195, 128),
  },
  {
    slug: 'how-to-use-ai-for-seo-content-growth',
    title: 'How to Use AI for SEO Content and Growth',
    category: 'ai-automation',
    date: '2026-11-05',
    readMinutes: 8,
    image: img('ai-for-seo', 'AI processor chip on a circuit board', 200, 106),
  },
  {
    slug: 'service-business-traffic-increase-320-percent',
    title: 'How a Service Business Increased Traffic by 320% with SpocOrbit',
    category: 'case-studies',
    date: '2026-10-28',
    readMinutes: 6,
    image: img('case-study-traffic-growth', 'Bar chart with a rising growth arrow', 197, 104),
  },
  {
    slug: 'product-update-new-reports-alerts-ai-suggestions',
    title: 'SpocOrbit Product Update: New Reports, Alerts and AI Suggestions',
    category: 'product-updates',
    date: '2026-10-20',
    readMinutes: 4,
    image: img('product-update-reports-alerts', 'Laptop showing the SpocOrbit logo', 195, 105),
    isNew: true,
  },
];

export const POPULAR_POSTS: PopularPost[] = [
  {
    slug: 'proven-ways-to-build-high-quality-backlinks',
    title: '10 Proven Ways to Build High-Quality Backlinks',
    date: '2026-11-12',
    image: img('popular-backlinks', 'Chain link icon', 82, 55),
  },
  {
    slug: 'technical-seo-checklist-better-indexing',
    title: 'Technical SEO Checklist for Better Indexing',
    date: '2026-11-08',
    image: img('popular-technical-seo', 'Gear icon', 82, 55),
  },
  {
    slug: 'how-ai-is-changing-seo-2026',
    title: 'How AI is Changing SEO in 2026',
    date: '2026-11-02',
    image: img('popular-ai-seo', 'AI chip icon', 82, 55),
  },
];

export const BLOG_NEWSLETTER = {
  title: 'Subscribe to Our Newsletter',
  description: 'Get the latest SEO tips, product updates and growth insights in your inbox.',
  placeholder: 'Enter your email address',
};

export const BLOG_CTA: FinalCtaContent = {
  title: 'Stay Ahead with SEO Insights',
  description: 'Read expert articles, how-to guides and real success stories to grow faster.',
  cta: 'Start Free Trial',
};
