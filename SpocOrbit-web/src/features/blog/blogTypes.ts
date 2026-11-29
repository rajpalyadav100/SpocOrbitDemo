import type { IconComponent } from '../../components/icons';

/** FE-BLOG-001: content model for the public SEO Resources & Blog page (static until a blog API exists). */

export type BlogCategoryKey = 'seo-basics' | 'on-page-seo' | 'off-page-seo' | 'ai-automation' | 'case-studies' | 'product-updates';
/** 'all' is the All Posts filter. */
export type BlogCategoryFilter = 'all' | BlogCategoryKey;

export interface BlogCategory {
  key: BlogCategoryFilter;
  label: string;
  icon: IconComponent;
}

export interface BlogImage {
  src: string;
  alt: string;
  width: number;
  height: number;
}

export interface BlogPost {
  slug: string;
  title: string;
  excerpt?: string;
  category: BlogCategoryKey;
  /** ISO date (YYYY-MM-DD). */
  date: string;
  readMinutes: number;
  image: BlogImage;
  featured?: boolean;
  isNew?: boolean;
}

export interface PopularPost {
  slug: string;
  title: string;
  date: string;
  image: BlogImage;
}

export interface BlogAuthor {
  name: string;
  /** Approved avatar; initials are shown until it is supplied. */
  avatar: string;
}

export interface BlogQuery {
  category: BlogCategoryFilter;
  q: string;
  page: number;
  pageSize: number;
}

export interface BlogQueryResult {
  /** Featured post on page 1 when it matches the filters, otherwise null. */
  featured: BlogPost | null;
  items: BlogPost[];
  page: number;
  totalPages: number;
  /** Matching posts including the featured one. */
  total: number;
}
