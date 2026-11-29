import {
  BarsOutline, ChainLink, CirclePlayFilled, Layers, Link2, MousePointerClick, Puzzle, Repeat, Rocket, ShieldCheck, Target, Users, Zap,
} from '../../components/icons';
import type { IconComponent } from '../../components/icons';
import type { StatItem } from '../home/StatsStrip';
import type { FeatureHeroContent, FinalCtaContent } from '../marketing/marketingTypes';
import { CONTACT_PATH } from '../../components/publicNav';

/**
 * FE-INT-001: copy, logos, order and destinations of the public Integrations page (/integrations), from the approved
 * reference. Copy changes never touch layout code.
 */

const LOGO_DIR = '/marketing/integrations';

/** In-page anchor of "How Integrations Work?" (Watch Integrations Demo fallback while no demo URL is approved). */
export const HOW_IT_WORKS_ID = 'how-integrations-work';

// ---------- Hero ----------
export const INTEGRATIONS_HERO: FeatureHeroContent = {
  label: 'Integrations',
  labelIcon: Puzzle,
  titleLines: ['Connect SpocOrbit with'],
  titleAccent: 'Your Favorite Tools',
  description:
    'Integrate with the tools you already use – from search engines and analytics to marketing, content and productivity tools – and get a unified view of your growth.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Watch Integrations Demo',
  secondaryIcon: CirclePlayFilled,
  /** Approved demo video URL, supplied by marketing (opens in a new tab). Empty = scroll to How Integrations Work. */
  demoUrl: '',
  secondaryFallback: `#${HOW_IT_WORKS_ID}`,
};

/** Logo tiles around the hero laptop and the "How Integrations Work?" orbit (decorative). */
export interface ArtLogo { name: string; logo: string }
export const ART_LOGOS: Record<'google' | 'analytics' | 'wordpress' | 'meta' | 'ads' | 'shopify', ArtLogo> = {
  google: { name: 'Google', logo: `${LOGO_DIR}/google-search-console.svg` },
  analytics: { name: 'Google Analytics', logo: `${LOGO_DIR}/google-analytics.svg` },
  wordpress: { name: 'WordPress', logo: `${LOGO_DIR}/wordpress.svg` },
  meta: { name: 'Meta', logo: `${LOGO_DIR}/meta.svg` },
  ads: { name: 'Google Ads', logo: `${LOGO_DIR}/google-ads.svg` },
  shopify: { name: 'Shopify', logo: `${LOGO_DIR}/shopify.svg` },
};

// ---------- Integration benefits strip ----------
export const INTEGRATION_HIGHLIGHTS: StatItem[] = [
  { value: 'Seamless Setup', label: 'Connect in just a few clicks.', icon: ChainLink },
  { value: 'Real-time Sync', label: 'Keep data always up to date.', icon: Zap },
  { value: 'Secure & Reliable', label: 'Enterprise-grade security.', icon: ShieldCheck },
  { value: 'Unified Insights', label: 'All your marketing data in one place.', icon: Layers },
];

// ---------- Popular Integrations ----------
export interface IntegrationItem {
  name: string;
  description: string;
  /** Approved logo (public/marketing/integrations/), shown in its original colours. */
  logo: string;
  /**
   * Existing in-app connection flow for this provider. Omitted = no flow exists yet: Connect goes to Contact and the
   * card never claims the integration is available.
   */
  appPath?: string;
}

/** Existing in-app connection screens (per website, signed in). */
const CMS_CONNECT_PATH = '/on-page-seo/cms/connect';

export const POPULAR_INTEGRATIONS = {
  titleLead: 'Popular',
  titleAccent: 'Integrations',
  subtitle: 'Power up your SEO and marketing with our most used integrations.',
  /** Reference order. No status API exists, so no card shows "Connected" (FE-INT-001 notes). */
  items: [
    { name: 'Google Search Console', description: 'Track indexing, clicks and search performance.', logo: `${LOGO_DIR}/google-search-console.svg` },
    { name: 'Google Analytics', description: 'Analyze traffic, user behavior and conversions.', logo: `${LOGO_DIR}/google-analytics.svg` },
    { name: 'Google Ads', description: 'Track campaigns, keyword performance and ROI.', logo: `${LOGO_DIR}/google-ads.svg` },
    { name: 'Meta Ads', description: 'Monitor ad performance and website conversions.', logo: `${LOGO_DIR}/meta.svg` },
    { name: 'Bing Webmaster', description: 'Get search insights and improve site visibility.', logo: `${LOGO_DIR}/bing-webmaster.svg` },
    { name: 'WordPress', description: 'Connect your website and sync SEO data.', logo: `${LOGO_DIR}/wordpress.svg`, appPath: CMS_CONNECT_PATH },
    { name: 'Shopify', description: 'Track store performance and SEO growth.', logo: `${LOGO_DIR}/shopify.svg`, appPath: CMS_CONNECT_PATH },
    { name: 'Ahrefs', description: 'Import backlinks, keywords and domain metrics.', logo: `${LOGO_DIR}/ahrefs.svg` },
    { name: 'SEMrush', description: 'Get keyword, competitor and domain insights.', logo: `${LOGO_DIR}/semrush.svg` },
  ] as IntegrationItem[],
  more: {
    name: 'More Integrations',
    description: 'Explore more tools and custom integrations.',
    cta: 'View All',
    /** No integrations listing exists; same destination as the FE-MKT-004 "More Integrations" card. */
    to: CONTACT_PATH,
  },
};

// ---------- How Integrations Work? ----------
export interface IntegrationStep { title: string; description: string; icon: IconComponent }
export const HOW_INTEGRATIONS_WORK = {
  titleLead: 'How',
  titleAccent: 'Integrations',
  titleTail: 'Work?',
  steps: [
    { title: 'Choose a Tool', description: 'Select from our supported integrations.', icon: MousePointerClick },
    { title: 'Connect Your Account', description: 'Securely authorize access (OAuth or API key).', icon: Link2 },
    { title: 'Sync Your Data', description: 'We automatically fetch and sync your data.', icon: Repeat },
    { title: 'Get Unified Insights', description: 'View reports and take growth actions from one dashboard.', icon: BarsOutline },
  ] as IntegrationStep[],
};

// ---------- Benefits of Integrating with SpocOrbit ----------
export const INTEGRATION_BENEFITS = {
  titleLead: 'Benefits of Integrating with',
  titleAccent: 'SpocOrbit',
  items: [
    { value: 'Complete Visibility', label: 'Bring all your SEO and marketing data together.', icon: BarsOutline },
    { value: 'Better Decisions', label: 'Get deeper insights and clear recommendations.', icon: Target },
    { value: 'Save Time', label: 'Automate data collection and reporting.', icon: Rocket },
    { value: 'Scale Easily', label: 'Add more tools as your business grows.', icon: Users },
  ] as StatItem[],
};

// ---------- Final CTA ----------
export const INTEGRATIONS_CTA: FinalCtaContent = {
  title: 'Ready to Connect Your Tools?',
  description: 'Integrate your marketing stack with SpocOrbit and unlock unified growth insights.',
  cta: 'Start Free Trial',
};
