import type { IconComponent } from '../../components/icons';
import { FileText, House, Info, LayoutGrid, ShieldCheck, Users } from '../../components/icons';
import {
  ABOUT_PATH, AI_GROWTH_FEATURE_PATH, BLOG_PATH, CASE_STUDIES_PATH, CONTACT_PATH, COOKIE_POLICY_PATH, FAQS_PATH, FEATURES_PATH,
  HELP_PATH, INTEGRATIONS_PATH, LOGIN_PATH, OFFPAGE_FEATURE_PATH, ONPAGE_FEATURE_PATH, PRICING_PATH, PRIVACY_PATH,
  REFUND_POLICY_PATH, SECURITY_PATH, SEO_REPORTING_FEATURE_PATH, SITEMAP_PATH, TERMS_PATH, TRIAL_PATH,
} from '../../components/publicNav';
import { NEED_HELP } from '../help/helpContent';
import type { FinalCtaContent } from '../marketing/marketingTypes';

/**
 * FE-SITEMAP-001: the single, typed source for the Sitemap page. The category cards and the search results are both
 * generated from SITEMAP_ENTRIES, so they cannot drift apart. Every route comes from publicNav.ts (no new routes).
 */

export type SitemapCategoryKey = 'main' | 'product' | 'resources' | 'account' | 'legal' | 'other';

export interface SitemapCategory {
  key: SitemapCategoryKey;
  title: string;
  icon: IconComponent;
}

export interface SitemapEntry {
  title: string;
  category: SitemapCategoryKey;
  /** Existing route. `null` = no approved destination yet: listed as plain text, never linked to an unrelated page. */
  route: string | null;
  /** Rendered with the approved demo-booking action (DemoLink) instead of a route. */
  demo?: boolean;
  description?: string;
  /** Extra search terms (matched like the title). */
  keywords?: string[];
}

/** Any unmatched path renders the existing NotFoundPage (the `*` route); no duplicate error page or route is added. */
export const NOT_FOUND_EXAMPLE_PATH = '/404';

/** Fixed order of the reference (three-column grid, row by row). */
export const SITEMAP_CATEGORIES: SitemapCategory[] = [
  { key: 'main', title: 'Main Pages', icon: House },
  { key: 'product', title: 'Product & Features', icon: LayoutGrid },
  { key: 'resources', title: 'Resources', icon: FileText },
  { key: 'account', title: 'Account', icon: Users },
  { key: 'legal', title: 'Legal', icon: ShieldCheck },
  { key: 'other', title: 'Other', icon: Info },
];

export const SITEMAP_ENTRIES: SitemapEntry[] = [
  { title: 'Home', category: 'main', route: '/' },
  { title: 'Features', category: 'main', route: FEATURES_PATH },
  { title: 'Pricing', category: 'main', route: PRICING_PATH, keywords: ['plans'] },
  { title: 'About Us', category: 'main', route: ABOUT_PATH },
  { title: 'Contact Us', category: 'main', route: CONTACT_PATH, keywords: ['support'] },

  { title: 'On-Page SEO', category: 'product', route: ONPAGE_FEATURE_PATH },
  { title: 'Off-Page SEO', category: 'product', route: OFFPAGE_FEATURE_PATH },
  { title: 'AI Growth Manager', category: 'product', route: AI_GROWTH_FEATURE_PATH },
  { title: 'SEO Reporting', category: 'product', route: SEO_REPORTING_FEATURE_PATH },
  { title: 'Integrations', category: 'product', route: INTEGRATIONS_PATH },

  { title: 'Blog', category: 'resources', route: BLOG_PATH },
  { title: 'Case Studies', category: 'resources', route: CASE_STUDIES_PATH },
  { title: 'Help Center', category: 'resources', route: HELP_PATH },
  // No Documentation route exists or is planned in the codebase yet (FE-SITEMAP-001-NOTES.md, open item 2).
  { title: 'Documentation', category: 'resources', route: null, keywords: ['docs'] },
  { title: 'FAQs', category: 'resources', route: FAQS_PATH },

  { title: 'Login', category: 'account', route: LOGIN_PATH, keywords: ['sign in'] },
  { title: 'Sign Up / Start Free Trial', category: 'account', route: TRIAL_PATH, keywords: ['register'] },
  { title: 'Book a Demo', category: 'account', route: null, demo: true },

  { title: 'Privacy Policy', category: 'legal', route: PRIVACY_PATH },
  { title: 'Terms & Conditions', category: 'legal', route: TERMS_PATH },
  { title: 'Cookie Policy', category: 'legal', route: COOKIE_POLICY_PATH },
  { title: 'Refund Policy', category: 'legal', route: REFUND_POLICY_PATH },

  { title: 'Security & Trust', category: 'other', route: SECURITY_PATH },
  { title: 'Sitemap', category: 'other', route: SITEMAP_PATH },
  { title: '404 – Page Not Found', category: 'other', route: NOT_FOUND_EXAMPLE_PATH, keywords: ['error', 'not found'] },
];

export const SITEMAP_HERO = {
  label: 'Sitemap',
  title: 'Sitemap',
  description: 'A complete overview of all pages on SpocOrbit to help you find what you need quickly.',
};

/** Approved artwork (cut from the reference, 2× density). Decorative: the copy beside each image carries the meaning. */
export const SITEMAP_HERO_IMAGE = { src: '/marketing/sitemap/hero-sitemap-illustration.webp', alt: '', width: 524, height: 224 };
export const CANT_FIND_IMAGE = { src: '/marketing/sitemap/cant-find-illustration.webp', alt: '', width: 360, height: 204 };

export const SITEMAP_SEARCH = {
  label: 'Search the sitemap',
  placeholder: 'Search for a page (e.g., features, pricing, policy...)',
  button: 'Search',
  clear: 'Clear search',
  emptyTitle: 'No matching pages found',
  emptyText: 'Try a different keyword, or visit our Help Center or Contact page.',
  unavailable: 'Coming soon',
};

export const QUICK_LINKS = {
  title: 'Quick Links',
  description: 'Popular pages to get you started faster.',
  trial: 'Start Free Trial',
  demo: 'Book a Demo',
  support: 'Contact Support',
  faqs: 'FAQs',
};

/** Same wording as the Help Center when no booking URL is configured. */
export const DEMO_UNAVAILABLE = NEED_HELP.demoUnavailable;

export const CANT_FIND = {
  title: 'Can’t Find a Page?',
  description: 'Use the search above or visit our Help Center for guides, tutorials and common questions.',
  primary: 'Visit Help Center',
  secondary: 'Contact Us',
};

export const SITEMAP_CTA: FinalCtaContent = {
  title: 'Ready to Grow with SpocOrbit?',
  description: 'Explore powerful SEO tools, AI insights and ready-to-use integrations.',
  cta: 'Start Free Trial',
};
