import type { IconComponent } from '../../components/icons';

/** FE-HELP-001: content model for the public Help Center (static until a help-content API exists). */

export type HelpCategoryKey =
  | 'account-setup'
  | 'on-page-seo'
  | 'off-page-seo'
  | 'ai-growth-manager'
  | 'seo-reporting'
  | 'integrations'
  | 'team-collaboration'
  | 'billing-plans';

export type HelpContentType = 'guide' | 'tutorial' | 'video';

/** Popular Topics that are not a category: they match articles by tag. */
export type HelpTopicKey = 'getting-started' | 'website-audit';

export interface HelpCategory {
  key: HelpCategoryKey;
  title: string;
  description: string;
  icon: IconComponent;
}

export interface HelpImage {
  src: string;
  alt: string;
  width: number;
  height: number;
}

export interface HelpArticle {
  slug: string;
  title: string;
  description: string;
  category: HelpCategoryKey;
  type: HelpContentType;
  /** Extra search terms and topic tags (e.g. 'getting-started', 'website-audit'). */
  keywords: string[];
  thumbnail?: HelpImage;
  /** Position in Featured Guides (1-based); absent = not featured. */
  featuredOrder?: number;
}

/** A Popular Topic chip filters either by category or by topic tag. */
export type HelpTopic = { label: string } & ({ category: HelpCategoryKey } | { topic: HelpTopicKey });

/** URL-driven filter state (/help?q=&category=&type=&topic=). */
export interface HelpFilter {
  q: string;
  category: HelpCategoryKey | null;
  type: HelpContentType | null;
  topic: HelpTopicKey | null;
}
