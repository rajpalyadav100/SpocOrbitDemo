import {
  BookOpen,
  ChainLink,
  ChartColumn,
  CirclePlay,
  CreditCard,
  Headset,
  Laptop,
  PresentationChart,
  Puzzle,
  Rocket,
  Sparkles,
  Users,
  type IconComponent,
} from '../../components/icons';
import { CONTACT_PATH, HELP_PATH } from '../../components/publicNav';
import type { StatItem } from '../home/StatsStrip';
import type { HelpArticle, HelpCategory, HelpImage, HelpTopic } from './helpTypes';

/**
 * FE-HELP-001: all copy and seed articles for the public Help Center (/help), in the approved reference's order.
 * No help-content API exists yet (checked in both repos); helpLib.ts is the seam a future API replaces. Article titles,
 * descriptions, keywords and the stats below need product/business sign-off (FE-HELP-001-NOTES.md).
 */

const img = (name: string, alt: string, width: number, height: number): HelpImage => ({ src: `/marketing/help/${name}.webp`, alt, width, height });

// ---------- Hero ----------
export const HELP_HERO = {
  label: 'Help Center',
  titleLead: 'How Can We ',
  titleAccent: 'Help You?',
  description: 'Find answers, guides and resources to get the most out of SpocOrbit.',
  searchPlaceholder: 'Search for guides, tutorials, FAQs, or topics...',
  searchButton: 'Search',
  topicsLabel: 'Popular Topics:',
};

/** Cut from the approved reference (laptop with SpocOrbit branding, question mark, headset, plant, books). */
export const HELP_HERO_IMAGE = img('hero-help-illustration', '', 460, 252);

/** Popular Topics chips: categories filter by category, the others by topic tag. */
export const HELP_TOPICS: HelpTopic[] = [
  { label: 'Getting Started', topic: 'getting-started' },
  { label: 'Website Audit', topic: 'website-audit' },
  { label: 'On-Page SEO', category: 'on-page-seo' },
  { label: 'Reporting', category: 'seo-reporting' },
  { label: 'Integrations', category: 'integrations' },
];

export const TOPIC_LABELS = { 'getting-started': 'Getting Started', 'website-audit': 'Website Audit' } as const;

// ---------- Quick access ----------
export interface QuickAccessItem {
  title: string;
  description: string;
  icon: IconComponent;
  /** Internal destination (a /help filter or an existing route). */
  to: string;
}

export const QUICK_ACCESS: QuickAccessItem[] = [
  { title: 'Getting Started', description: 'Set up your account and run your first audit.', icon: Rocket, to: `${HELP_PATH}?topic=getting-started` },
  { title: 'User Guides', description: 'Step-by-step guides for all features.', icon: BookOpen, to: `${HELP_PATH}?type=guide` },
  { title: 'Video Tutorials', description: 'Watch short videos to learn quickly.', icon: CirclePlay, to: `${HELP_PATH}?type=video` },
  { title: 'Contact Support', description: 'Still need help? Get in touch with our team.', icon: Headset, to: CONTACT_PATH },
];

// ---------- Categories ----------
export const HELP_CATEGORIES_SECTION = {
  titleLead: 'Browse by ',
  titleAccent: 'Category',
  description: 'Explore help articles, tutorials and best practices by topic.',
};

export const HELP_CATEGORIES: HelpCategory[] = [
  { key: 'account-setup', title: 'Account & Setup', description: 'Create your account, manage profile, team and billing.', icon: Laptop },
  { key: 'on-page-seo', title: 'On-Page SEO', description: 'Audit, analyze and fix on-page SEO issues.', icon: ChartColumn },
  { key: 'off-page-seo', title: 'Off-Page SEO', description: 'Backlinks, referring domains and authority building.', icon: ChainLink },
  { key: 'ai-growth-manager', title: 'AI Growth Manager', description: 'Use AI for content ideas, recommendations and growth.', icon: Sparkles },
  { key: 'seo-reporting', title: 'SEO Reporting', description: 'Automate and share SEO reports.', icon: PresentationChart },
  { key: 'integrations', title: 'Integrations', description: 'Connect Google, Meta, WordPress, Shopify and more.', icon: Puzzle },
  { key: 'team-collaboration', title: 'Team & Collaboration', description: 'Add team members, set roles and manage access.', icon: Users },
  { key: 'billing-plans', title: 'Billing & Plans', description: 'Manage your subscription, usage and invoices.', icon: CreditCard },
];

// ---------- Featured guides / Need more help ----------
export const FEATURED_SECTION = {
  titleLead: 'Featured ',
  titleAccent: 'Guides',
  description: 'Most helpful articles to get you started and grow faster.',
};

export const TYPE_LABELS = { guide: 'Guide', tutorial: 'Tutorial', video: 'Video' } as const;

/** Shown when an article has no thumbnail of its own. */
export const HELP_FALLBACK_THUMB = img('guide-fallback', '', 114, 70);

export const NEED_HELP = {
  titleLead: 'Need More ',
  titleAccent: 'Help?',
  cta: 'Contact Support',
  /** Approved support illustration (representative with headset, laptop, chat bubble). */
  image: img('support-agent', '', 195, 305),
  demoUnavailable: 'Online demo booking is coming soon. Contact us to arrange a demo.',
};

/** 'contact' links to the Contact page; 'demo' uses the approved booking URL (disabled while none is configured). */
export const SUPPORT_OPTIONS: { label: string; action: 'contact' | 'demo' }[] = [
  { label: 'Chat with our support team', action: 'contact' },
  { label: 'Raise a support ticket', action: 'contact' },
  { label: 'Request a demo', action: 'demo' },
  { label: 'Onboarding assistance', action: 'contact' },
];

// ---------- Stats (reference values, awaiting business sign-off) ----------
export const HELP_STATS: StatItem[] = [
  { value: '10,000+', label: 'Users Supported', icon: Users },
  { value: '200+', label: 'Help Articles', icon: BookOpen },
  { value: '50+', label: 'Video Tutorials', icon: CirclePlay },
  { value: '24×7', label: 'Support (Business Hours)', icon: Headset },
];

// ---------- Final CTA ----------
export const HELP_CTA = {
  title: 'Still Have Questions?',
  description: 'Our team is here to help you get the most out of SpocOrbit.',
  cta: 'Book a Demo',
};

// ---------- Articles (seed content; no video tutorials exist yet) ----------
export const HELP_ARTICLES: HelpArticle[] = [
  {
    slug: 'quick-start-set-up-spocorbit-in-5-minutes',
    title: 'Quick Start Guide: Set Up SpocOrbit in 5 Minutes',
    description: 'Get your account ready, connect your website and run your first SEO audit.',
    category: 'account-setup',
    type: 'guide',
    keywords: ['getting-started', 'getting started', 'setup', 'onboarding', 'first audit', 'website-audit'],
    thumbnail: img('guide-quick-start', '', 114, 70),
    featuredOrder: 1,
  },
  {
    slug: 'how-to-run-a-complete-website-audit',
    title: 'How to Run a Complete Website Audit',
    description: 'Check your website health, find issues and get actionable fixes.',
    category: 'on-page-seo',
    type: 'tutorial',
    keywords: ['website-audit', 'audit', 'crawl', 'site health', 'issues'],
    thumbnail: img('guide-website-audit', '', 114, 70),
    featuredOrder: 2,
  },
  {
    slug: 'connect-google-search-console-and-analytics',
    title: 'Connect Google Search Console & Analytics',
    description: 'Integrate your accounts and unlock detailed SEO insights.',
    category: 'integrations',
    type: 'guide',
    keywords: ['google', 'search console', 'analytics', 'gsc', 'ga4'],
    thumbnail: img('guide-gsc-analytics', '', 114, 70),
    featuredOrder: 3,
  },
  {
    slug: 'create-your-spocorbit-account',
    title: 'Create Your SpocOrbit Account',
    description: 'Sign up, verify your email and create your first organization.',
    category: 'account-setup',
    type: 'guide',
    keywords: ['getting-started', 'getting started', 'sign up', 'register', 'organization'],
  },
  {
    slug: 'add-your-first-website',
    title: 'Add Your First Website',
    description: 'Add a website to your workspace so SpocOrbit can crawl and audit it.',
    category: 'account-setup',
    type: 'guide',
    keywords: ['getting-started', 'getting started', 'website', 'domain', 'website-audit'],
  },
  {
    slug: 'fix-metadata-and-heading-issues',
    title: 'Fix Metadata & Heading Issues',
    description: 'Resolve missing titles, duplicate descriptions and heading structure problems.',
    category: 'on-page-seo',
    type: 'tutorial',
    keywords: ['meta', 'title', 'description', 'h1', 'headings'],
  },
  {
    slug: 'understand-your-seo-health-score',
    title: 'Understand Your SEO Health Score',
    description: 'Learn how the health score is calculated and how to improve it.',
    category: 'on-page-seo',
    type: 'guide',
    keywords: ['website-audit', 'health score', 'audit', 'score'],
  },
  {
    slug: 'discover-and-monitor-backlinks',
    title: 'Discover and Monitor Backlinks',
    description: 'Find the sites linking to you and get alerted when links change.',
    category: 'off-page-seo',
    type: 'guide',
    keywords: ['backlinks', 'referring domains', 'monitoring', 'alerts'],
  },
  {
    slug: 'find-link-building-opportunities',
    title: 'Find Link Building Opportunities',
    description: 'Use competitor link gaps and AI discovery to plan outreach.',
    category: 'off-page-seo',
    type: 'tutorial',
    keywords: ['link building', 'competitors', 'link gap', 'outreach', 'authority'],
  },
  {
    slug: 'get-started-with-ai-growth-manager',
    title: 'Get Started with AI Growth Manager',
    description: 'Set a growth strategy and let AI agents suggest your next actions.',
    category: 'ai-growth-manager',
    type: 'guide',
    keywords: ['ai', 'growth', 'agents', 'strategy', 'recommendations'],
  },
  {
    slug: 'generate-content-ideas-with-ai',
    title: 'Generate Content Ideas with AI',
    description: 'Create content ideas and linkable assets from your SEO data.',
    category: 'ai-growth-manager',
    type: 'tutorial',
    keywords: ['ai', 'content', 'ideas', 'assets'],
  },
  {
    slug: 'create-and-share-seo-reports',
    title: 'Create and Share SEO Reports',
    description: 'Build a report, export it and share it with your clients or team.',
    category: 'seo-reporting',
    type: 'guide',
    keywords: ['reports', 'reporting', 'export', 'share', 'pdf'],
  },
  {
    slug: 'schedule-automated-reports',
    title: 'Schedule Automated Reports',
    description: 'Send recurring SEO reports by email on a schedule.',
    category: 'seo-reporting',
    type: 'tutorial',
    keywords: ['reports', 'reporting', 'schedule', 'email', 'automation'],
  },
  {
    slug: 'connect-wordpress-and-shopify',
    title: 'Connect WordPress and Shopify',
    description: 'Link your CMS so approved SEO fixes can be applied to your site.',
    category: 'integrations',
    type: 'guide',
    keywords: ['wordpress', 'shopify', 'cms', 'connect'],
  },
  {
    slug: 'invite-team-members-and-set-roles',
    title: 'Invite Team Members and Set Roles',
    description: 'Add colleagues to your organization and control what they can access.',
    category: 'team-collaboration',
    type: 'guide',
    keywords: ['team', 'members', 'roles', 'invite', 'access'],
  },
  {
    slug: 'manage-your-subscription-and-invoices',
    title: 'Manage Your Subscription and Invoices',
    description: 'Upgrade or change your plan, track usage and download invoices.',
    category: 'billing-plans',
    type: 'guide',
    keywords: ['billing', 'plan', 'subscription', 'usage', 'invoice', 'upgrade'],
  },
];
