import type { IconComponent } from './icons';
import { LinkedIn, Twitter, YouTube, Facebook } from './icons';

/**
 * FE-HOME-001: public-site navigation (header menus, footer columns, social links, placeholder pages).
 * The public counterpart of navLinks.ts; shared by every page inside PublicLayout.
 */

export interface PublicLink {
  label: string;
  to: string;
}

/** Signed-out CTAs go to registration (the existing free-trial flow). */
export const TRIAL_PATH = '/register';
export const LOGIN_PATH = '/login';

/** FE-MKT-001: public On-Page SEO feature page. Every public feature page lives under /features/. */
export const ONPAGE_FEATURE_PATH = '/features/on-page-seo';
/** FE-MKT-002: public Off-Page SEO feature page. */
export const OFFPAGE_FEATURE_PATH = '/features/off-page-seo';
/** FE-MKT-003: public AI Growth Manager feature page. */
export const AI_GROWTH_FEATURE_PATH = '/features/ai-growth-manager';
/** FE-MKT-005: public SEO Reporting feature page. */
export const SEO_REPORTING_FEATURE_PATH = '/features/seo-reporting';
/** FE-INT-001: public Integrations page. */
export const INTEGRATIONS_PATH = '/integrations';
export const FEATURE_PAGES_PREFIX = '/features/';
/** FE-MKT-004: public Platform Features overview page (index of the /features/ pages). */
export const FEATURES_PATH = '/features';

/** FE-MKT-004: true for the Platform Features page and every page under /features/, which highlight the Features menu. */
export const isFeaturePath = (pathname: string): boolean =>
  pathname === FEATURES_PATH || pathname.startsWith(FEATURE_PAGES_PREFIX);
/** FE-PRICE-001: public Pricing & Plans page. */
export const PRICING_PATH = '/pricing';
/** FE-ABOUT-001: public About SpocOrbit page. */
export const ABOUT_PATH = '/about';
/** FE-CONTACT-001: public Contact Us page. */
export const CONTACT_PATH = '/contact';
/** FE-BLOG-001: public SEO Resources & Blog page; articles live under /blog/{slug}. */
export const BLOG_PATH = '/blog';
/** FE-CASE-001: public Case Studies page; detail pages live under /case-studies/{slug}. */
export const CASE_STUDIES_PATH = '/case-studies';
/** FE-HELP-001: public Help Center; article pages live under /help/articles/{slug}. */
export const HELP_PATH = '/help';
/** FE-SEC-001: public Security & Trust page. */
export const SECURITY_PATH = '/security';
/** FE-LEGAL-001: public Privacy Policy page (was the /privacy placeholder; /privacy now redirects here). */
export const PRIVACY_PATH = '/privacy-policy';
/** FE-LEGAL-001: legacy Privacy Policy URL, kept as a redirect. */
export const LEGACY_PRIVACY_PATH = '/privacy';
/** FE-LEGAL-002: public Terms & Conditions page (was a placeholder). */
export const TERMS_PATH = '/terms';
/** FE-LEGAL-003: public Cookie Policy page (was the /cookies placeholder; /cookies now redirects here). */
export const COOKIE_POLICY_PATH = '/cookie-policy';
/** FE-LEGAL-003: legacy Cookie Policy URL, kept as a redirect. */
export const LEGACY_COOKIE_PATH = '/cookies';
/** FE-LEGAL-004: public Refund Policy page (was the /refund placeholder; /refund now redirects here). */
export const REFUND_POLICY_PATH = '/refund-policy';
/** FE-LEGAL-004: legacy Refund Policy URL, kept as a redirect. */
export const LEGACY_REFUND_PATH = '/refund';
/** FE-SITEMAP-001: public Sitemap page. */
export const SITEMAP_PATH = '/sitemap';
/** FE-SITEMAP-001: the existing FAQs destination (still a "coming soon" placeholder, see PUBLIC_PLACEHOLDERS). */
export const FAQS_PATH = '/faqs';
/** FE-500-001: branded server-error page (also rendered in place by the route error boundaries). */
export const SERVER_ERROR_PATH = '/server-error';
/** FE-MNT-001: branded maintenance page; MaintenanceGate routes here while the backend reports maintenance. */
export const MAINTENANCE_PATH = '/maintenance';

export const FEATURE_MENU: PublicLink[] = [
  { label: 'On-Page SEO', to: ONPAGE_FEATURE_PATH },
  { label: 'Off-Page SEO', to: OFFPAGE_FEATURE_PATH },
  { label: 'AI Growth Manager', to: AI_GROWTH_FEATURE_PATH },
  { label: 'SEO Reporting', to: SEO_REPORTING_FEATURE_PATH }, // FE-MKT-005
  { label: 'Automated Crawling', to: '/#features' },
  { label: 'Team & Collaboration', to: '/#features' },
];

export const RESOURCE_MENU: PublicLink[] = [
  { label: 'Blog', to: BLOG_PATH },
  { label: 'Case Studies', to: CASE_STUDIES_PATH },
  { label: 'Help Center', to: HELP_PATH },
  { label: 'FAQs', to: FAQS_PATH },
];

/** FE-BLOG-001: true for the Resources pages (and detail pages under /blog/ and /case-studies/), which highlight the Resources menu. */
export const isResourcePath = (pathname: string): boolean =>
  pathname.startsWith(`${BLOG_PATH}/`) ||
  pathname.startsWith(`${CASE_STUDIES_PATH}/`) ||
  pathname.startsWith(`${HELP_PATH}/`) || // FE-HELP-001: help article pages
  RESOURCE_MENU.some((l) => l.to === pathname);

export const FOOTER_DESCRIPTION = 'An all-in-one SEO platform to audit, optimize and grow your website with AI.';

export const FOOTER_COLUMNS: { title: string; links: PublicLink[] }[] = [
  {
    title: 'Product',
    links: [
      { label: 'Features', to: FEATURES_PATH }, // FE-MKT-004 (was /#features)
      { label: 'On-Page SEO', to: ONPAGE_FEATURE_PATH },
      { label: 'Off-Page SEO', to: OFFPAGE_FEATURE_PATH },
      { label: 'AI Growth Manager', to: AI_GROWTH_FEATURE_PATH },
      { label: 'SEO Reporting', to: SEO_REPORTING_FEATURE_PATH }, // FE-MKT-005
    ],
  },
  { title: 'Resources', links: RESOURCE_MENU },
  {
    title: 'Company',
    links: [
      { label: 'About Us', to: ABOUT_PATH },
      { label: 'Contact Us', to: CONTACT_PATH },
      { label: 'Security & Trust', to: SECURITY_PATH }, // FE-SEC-001
    ],
  },
  {
    title: 'Legal',
    links: [
      { label: 'Privacy Policy', to: PRIVACY_PATH },
      { label: 'Terms & Conditions', to: TERMS_PATH }, // FE-LEGAL-002
      { label: 'Cookie Policy', to: COOKIE_POLICY_PATH }, // FE-LEGAL-003
      { label: 'Refund Policy', to: REFUND_POLICY_PATH }, // FE-LEGAL-004
      { label: 'Sitemap', to: SITEMAP_PATH }, // FE-SITEMAP-001
    ],
  },
];

/** Official profile URLs, supplied by marketing. An empty href renders the icon without a link (never a guessed URL). */
export const SOCIAL_LINKS: { label: string; href: string; icon: IconComponent }[] = [
  { label: 'SpocOrbit on LinkedIn', href: '', icon: LinkedIn },
  { label: 'SpocOrbit on Twitter', href: '', icon: Twitter },
  { label: 'SpocOrbit on YouTube', href: '', icon: YouTube },
  { label: 'SpocOrbit on Facebook', href: '', icon: Facebook },
];

/** Public "coming soon" destinations linked from the header and footer (rendered by PublicPlaceholderPage). */
export const PUBLIC_PLACEHOLDERS: { path: string; title: string }[] = [
  { path: '/resources', title: 'Resources' },
  { path: FAQS_PATH, title: 'FAQs' },
];
