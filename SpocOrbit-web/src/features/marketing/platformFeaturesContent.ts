import {
  AppWindow, Calendar, ChainLink, ChartColumn, CircleCheck, FileText, Heart, LayoutDashboard, OctagonAlert, Puzzle,
  Search, SearchCheck, Sparkles, Star, TrendingUp, TriangleAlert, Users,
} from '../../components/icons';
import type { IconComponent } from '../../components/icons';
import {
  AI_GROWTH_FEATURE_PATH, CONTACT_PATH, OFFPAGE_FEATURE_PATH, ONPAGE_FEATURE_PATH, SEO_REPORTING_FEATURE_PATH,
} from '../../components/publicNav';
import { CONTACT_CONFIG } from '../contact/contactConfig';
import type { FeatureGridContent, FeatureHeroContent, FinalCtaContent, PreviewMenuItem, WhyContent } from './marketingTypes';

/**
 * FE-MKT-004: every word, icon and destination on the public Platform Features page (/features), transcribed from
 * the approved reference. Dashboard figures are illustrative sample data, not product data.
 */

// ---------- Hero ----------
export const PLATFORM_HERO: FeatureHeroContent = {
  label: 'Platform Features',
  labelIcon: LayoutDashboard,
  titleLines: ['All-in-One SEO &'],
  titleAccent: 'Marketing',
  titleAccentTail: ' Platform',
  description: 'SEO & Growth Tools to Audit, Optimize, Build Authority and Grow Your Business with AI.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Book a Demo',
  secondaryIcon: Calendar,
  /** Approved scheduling destination (VITE_CONTACT_BOOKING_URL). Never invented; empty = the Contact page. */
  demoUrl: CONTACT_CONFIG.bookingUrl,
  secondaryFallback: CONTACT_PATH,
};

// ---------- Dashboard illustrations (shared sidebar) ----------
const PREVIEW_MENU: PreviewMenuItem[] = [
  { label: 'Dashboard', icon: LayoutDashboard },
  { label: 'SEO Audit', icon: SearchCheck },
  { label: 'On-Page SEO', icon: AppWindow },
  { label: 'Off-Page SEO', icon: ChainLink },
  { label: 'AI Growth', icon: ChartColumn },
  { label: 'Reports', icon: FileText },
];

export interface PreviewStat {
  value: string;
  /** Smaller text after the value (e.g. "/100"). */
  suffix?: string;
  label: string;
  icon: IconComponent;
  tone: 'accent' | 'success' | 'danger' | 'high' | 'gold';
}

export const PLATFORM_PREVIEW = {
  menu: PREVIEW_MENU,
  activeMenuIndex: 0,
  title: 'SEO Dashboard',
  stats: [
    { value: '92', suffix: '/100', label: 'SEO Score', icon: CircleCheck, tone: 'success' },
    { value: '1.2M', label: 'Organic Traffic', icon: ChartColumn, tone: 'accent' },
    { value: '3.4K', label: 'Keywords', icon: Search, tone: 'accent' },
    { value: '+320%', label: 'Growth', icon: TrendingUp, tone: 'success' },
  ] as PreviewStat[],
  /** Organic growth, oldest to newest (relative units). */
  series: [12, 20, 28, 26, 38, 46, 52, 60, 66, 92],
};

// ---------- Powerful Features for End-to-End Growth ----------
const LEARN_MORE = 'Learn More';

/**
 * Learn More goes to an existing public feature page only. Cards without one keep the label as text
 * (no invented routes) until a page ships.
 */
export const PLATFORM_FEATURES: FeatureGridContent = {
  titleLead: 'Powerful',
  titleAccent: 'Features',
  titleTail: 'for End-to-End Growth',
  subtitle: 'Everything you need to improve search visibility, build authority and drive measurable growth.',
  cards: [
    { title: 'Website Audit', description: 'Scan your website for technical, SEO and performance issues with actionable insights.', icon: Search, link: { label: LEARN_MORE, to: ONPAGE_FEATURE_PATH } },
    { title: 'On-Page SEO', description: 'Optimize content, meta tags, headings and page structure to rank higher.', icon: AppWindow, link: { label: LEARN_MORE, to: ONPAGE_FEATURE_PATH } },
    { title: 'Off-Page SEO', description: 'Analyze backlinks, referring domains and link quality to build stronger authority.', icon: ChainLink, link: { label: LEARN_MORE, to: OFFPAGE_FEATURE_PATH } },
    { title: 'AI Growth Manager', description: 'Get AI-powered recommendations, content ideas and automated growth actions.', icon: Sparkles, link: { label: LEARN_MORE, to: AI_GROWTH_FEATURE_PATH } },
    { title: 'Scheduled Reports', description: 'Automate SEO reports and get regular updates by email or in your workspace.', icon: Calendar, link: { label: LEARN_MORE, to: SEO_REPORTING_FEATURE_PATH } }, // FE-MKT-005
    { title: 'Team Collaboration', description: 'Work with your team, assign tasks and track SEO progress together.', icon: Users, link: { label: LEARN_MORE } },
    { title: 'Monitoring & Alerts', description: 'Track rankings, traffic and key SEO metrics with real-time alerts.', icon: ChartColumn, link: { label: LEARN_MORE } },
    { title: 'Integrations', description: 'Connect with Google, analytics and your marketing tools for a unified workflow.', icon: Puzzle, link: { label: LEARN_MORE } },
  ],
};

// ---------- Why Choose SpocOrbit? ----------
export const PLATFORM_WHY: WhyContent = {
  titleLead: 'Why Choose',
  titleAccent: 'SpocOrbit?',
  benefits: [
    'All-in-one SEO, content and growth platform',
    'AI-powered insights and recommendations',
    'Simple, modern and easy to use',
    'Built for businesses, agencies and growing teams',
    'Actionable reports and measurable results',
  ],
};

export const WEBSITE_HEALTH = {
  menu: PREVIEW_MENU,
  activeMenuIndex: 0,
  title: 'Website Health',
  score: 92,
  scoreLabel: 'SEO Score',
  series: [18, 24, 30, 28, 36, 40, 44, 52, 58, 82],
  severities: [
    { value: '0', label: 'Critical', icon: OctagonAlert, tone: 'danger' },
    { value: '12', label: 'High', icon: TriangleAlert, tone: 'high' },
    { value: '28', label: 'Medium', icon: Star, tone: 'gold' },
    { value: '6', label: 'Low', icon: Heart, tone: 'success' },
  ] as PreviewStat[],
};

// ---------- Seamless Integrations ----------
export interface Integration {
  name: string;
  /** Approved logo supplied by brand (public/marketing/integrations/). Shown in its original colours. */
  logo: string;
  width: number;
  height: number;
}

export const PLATFORM_INTEGRATIONS = {
  titleLead: 'Seamless',
  titleAccent: 'Integrations',
  subtitle: 'Connect SpocOrbit with your favorite tools and get more done.',
  /** Display only: no card claims a live connection. */
  items: [
    { name: 'Google Search Console', logo: '/marketing/integrations/google-search-console.svg', width: 40, height: 40 },
    { name: 'Google Analytics', logo: '/marketing/integrations/google-analytics.svg', width: 40, height: 40 },
    { name: 'Google Ads', logo: '/marketing/integrations/google-ads.svg', width: 40, height: 40 },
    { name: 'WordPress', logo: '/marketing/integrations/wordpress.svg', width: 40, height: 40 },
    { name: 'Shopify', logo: '/marketing/integrations/shopify.svg', width: 40, height: 40 },
    { name: 'Meta Ads', logo: '/marketing/integrations/meta.svg', width: 40, height: 40 },
    { name: 'Bing Webmaster', logo: '/marketing/integrations/bing-webmaster.svg', width: 40, height: 40 },
  ] as Integration[],
  more: { label: 'More Integrations', to: CONTACT_PATH },
};

// ---------- Final CTA ----------
export const PLATFORM_CTA: FinalCtaContent = {
  title: 'Start Growing with SpocOrbit Today',
  description: 'Audit, optimize and grow your website with the power of AI.',
  cta: 'Start Free Trial',
};
