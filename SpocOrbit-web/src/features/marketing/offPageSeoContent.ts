import { FEATURES_PATH } from '../../components/publicNav';
import type { IconComponent } from '../../components/icons';
import {
  ChainLink, Link2, Users, ChartColumn, Trophy, Bell, Target, Anchor, FileText, Network, Star, TrendingUp,
  LayoutDashboard, SearchCheck, Settings, Store, User, Rocket,
} from '../../components/icons';
import { HERO } from '../home/homeContent';
import type {
  FeatureGridContent, FeatureHeroContent, FinalCtaContent, HowItWorksContent, MarketingFeature, PreviewMenuItem, WhyContent,
} from './marketingTypes';

/**
 * FE-MKT-002: every word, figure and icon on the public Off-Page SEO feature page, transcribed from the approved
 * reference. Preview, chart and illustration figures are illustrative sample data, not real backlink results.
 */

// ---------- Breadcrumb ----------
/** FE-MKT-004: "Features" goes to the Platform Features page (was the homepage features section). */
export const OFFPAGE_BREADCRUMB = [{ label: 'Features', to: FEATURES_PATH }, { label: 'Off-Page SEO' }];

// ---------- Hero ----------
export const OFFPAGE_HERO: FeatureHeroContent = {
  label: 'Off-Page SEO',
  labelIcon: ChainLink,
  titleLines: ['Build Authority,', 'Earn Quality Backlinks'],
  titleAccentLead: '& ',
  titleAccent: 'Grow Rankings',
  description:
    'Discover, analyze and grow high-quality backlinks, track your link profile, and monitor your off-page SEO performance.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Watch Demo',
  /** Same approved demo destination as the homepage. */
  demoUrl: HERO.demoUrl as string,
  trust: ['No credit card required', 'Real-time insights', 'Actionable growth plan'],
};

// ---------- Hero dashboard preview (illustrative) ----------
export type OffPageStatTone = 'accent' | 'info' | 'gold' | 'success';

export const OFFPAGE_PREVIEW = {
  menu: [
    { label: 'Dashboard', icon: LayoutDashboard },
    { label: 'SEO Audit', icon: SearchCheck },
    { label: 'Off-Page SEO', icon: ChainLink },
    { label: 'Backlinks', icon: Link2 },
    { label: 'Competitors', icon: Users },
    { label: 'Reports', icon: FileText },
    { label: 'Settings', icon: Settings },
  ] as PreviewMenuItem[],
  activeMenuIndex: 2,
  title: 'Off-Page SEO Overview',
  site: 'spocdev.com',
  rangeLabel: 'Last 30 Days',
  stats: [
    { value: '1,254', label: 'Total Backlinks', icon: ChainLink, tone: 'accent' },
    { value: '342', label: 'Referring Domains', icon: Network, tone: 'info' },
    { value: '78', label: 'Domain Authority', icon: Star, tone: 'gold' },
    { value: '+36%', label: 'Link Growth', icon: TrendingUp, tone: 'success' },
  ] as { value: string; label: string; icon: IconComponent; tone: OffPageStatTone }[],
  chart: {
    title: 'Referring Domains Growth',
    min: 200,
    max: 400,
    yTicks: [400, 350, 300, 250, 200],
    /** Referring domains per sample point (sampled from the reference). */
    series: [245, 258, 275, 289, 308, 311, 330, 380, 398],
    /** X-axis labels, placed at every second sample point. */
    xLabels: ['Oct 7', 'Oct 14', 'Oct 21', 'Oct 28', 'Nov 4'],
  },
};

// ---------- Complete Off-Page SEO Toolkit ----------
export const TOOLKIT: FeatureGridContent = {
  titleLead: 'Complete',
  titleAccent: 'Off-Page SEO',
  titleTail: 'Toolkit',
  subtitle: 'All the tools you need to analyze, build and manage a strong backlink profile.',
  cards: [
    { title: 'Backlink Analysis', description: 'Discover and analyze all backlinks pointing to your website.', icon: ChainLink },
    { title: 'Referring Domains', description: 'Track unique domains linking to your site and their authority.', icon: Users },
    { title: 'Link Quality & Toxicity', description: 'Evaluate link quality and identify spam or harmful links.', icon: ChartColumn },
    { title: 'Competitor Backlinks', description: 'Find where your competitors are getting their backlinks.', icon: Trophy },
    { title: 'Link Monitoring', description: 'Get alerts for new, lost or changed backlinks.', icon: Bell },
    { title: 'Link Building Opportunities', description: 'Discover relevant and high-authority link prospects.', icon: Target },
    { title: 'Anchor Text Analysis', description: 'Analyze anchor text distribution and optimization opportunities.', icon: Anchor },
    { title: 'Off-Page SEO Reports', description: 'Generate detailed reports and track authority growth over time.', icon: FileText },
  ],
};

// ---------- Why Focus on Off-Page SEO ----------
export const OFFPAGE_WHY: WhyContent & { domains: { left: string[]; right: string[] } } = {
  titleLead: 'Why Focus on',
  titleAccent: 'Off-Page SEO?',
  /** Domain cards of the backlink network illustration, top to bottom. */
  domains: {
    left: ['Forbes.com', 'TechCrunch.com', 'HubSpot.com'],
    right: ['Medium.com', 'Moz.com', 'Ahrefs.com'],
  },
  benefits: [
    "Build your website's domain authority and trust.",
    'Get high-quality, relevant backlinks.',
    'Improve search rankings and organic traffic.',
    'Monitor competitors and find new link opportunities.',
    'Grow a strong and natural link profile over time.',
  ],
};

// ---------- How It Works ----------
export const OFFPAGE_HOW_IT_WORKS: HowItWorksContent = {
  title: 'How It Works',
  description: 'Grow your website authority with a simple, proven process.',
  steps: [
    { title: 'Analyze', description: 'Check your current backlink profile and authority.', icon: ChainLink },
    { title: 'Discover', description: 'Find high-quality link opportunities and gaps.', icon: Target },
    { title: 'Grow', description: 'Build links, monitor progress and improve your rankings.', icon: ChartColumn },
  ],
};

// ---------- Ideal For ----------
export const IDEAL_FOR: { title: string; audiences: MarketingFeature[] } = {
  title: 'Ideal For',
  audiences: [
    { title: 'Businesses', description: 'Increase brand authority and organic traffic.', icon: Store },
    { title: 'Agencies', description: 'Find high-quality clients and scale link building.', icon: Users },
    { title: 'Marketers', description: 'Get actionable insights and measurable results.', icon: User },
    { title: 'Startups', description: 'Build a strong online presence from day one.', icon: Rocket },
  ],
};

// ---------- Final CTA ----------
export const OFFPAGE_CTA: FinalCtaContent = {
  title: 'Grow Your Authority with Off-Page SEO',
  description: 'Start your free trial and discover new backlink opportunities today.',
  cta: 'Start Free Trial',
};
