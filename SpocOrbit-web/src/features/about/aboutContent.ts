import {
  Rocket, Users, BarsOutline, Star, Target, Eye, Layers, ShieldCheck,
  LayoutDashboard, SearchCheck, ChainLink, Bot, FileText, TriangleAlert, CircleCheck,
} from '../../components/icons';
import type { StatItem } from '../home/StatsStrip';
import type { FinalCtaContent, MarketingFeature, PreviewMenuItem } from '../marketing/marketingTypes';

/**
 * FE-ABOUT-001: every word, figure and asset path on the public About SpocOrbit page (/about), transcribed from the
 * approved reference. Sections render from here so copy changes never touch layout code.
 * Assets under /marketing/about/ are supplied by the business; statistics need approval before release
 * (see FE-ABOUT-001-NOTES.md).
 */

// ---------- Hero ----------
export const ABOUT_HERO = {
  label: 'About SpocOrbit',
  titleLines: ['Building Smarter', 'SEO & Marketing Tools'],
  titleLead: 'for ',
  titleAccent: 'Sustainable Growth',
  description:
    'SpocOrbit is an AI-powered SEO and marketing platform that helps businesses audit, optimize, build authority and grow their organic traffic — all in one place.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Watch Our Story',
  /** Approved company story / video URL (opens in a new tab). Empty = the button scrolls to Our Mission. */
  storyUrl: '',
  image: {
    /** TEMPORARY: cut from the approved reference design (frame shape included). Replace with the original export. */
    src: '/marketing/about/hero-team.webp',
    alt: 'The SpocOrbit team collaborating around a laptop in the SpocOrbit office',
    width: 579,
    height: 314,
  },
};

/** In-page target of "Watch Our Story" until an approved story URL exists. */
export const MISSION_ANCHOR = 'our-mission';

// ---------- Statistics (approved values required before release) ----------
export const ABOUT_STATS: StatItem[] = [
  { value: '10,000+', label: 'Websites Analyzed', icon: Rocket },
  { value: '2,500+', label: 'Businesses Trust Us', icon: Users },
  { value: '1M+', label: 'Pages Crawled', icon: BarsOutline },
  { value: '98%', label: 'Customer Satisfaction', icon: Star },
];

// ---------- Mission & Vision ----------
export const MISSION_VISION: MarketingFeature[] = [
  {
    title: 'Our Mission',
    description:
      'To empower businesses, marketers and agencies with powerful, easy-to-use and affordable SEO and marketing tools that deliver measurable and long-term growth.',
    icon: Target,
  },
  {
    title: 'Our Vision',
    description:
      'To be a globally trusted growth platform that makes SEO, marketing and AI-driven automation simple, accessible and effective for every business.',
    icon: Eye,
  },
];

/** Decorative "Website Health" laptop illustration. Sample values only, never live data. */
export const HEALTH_PREVIEW = {
  label: 'Illustrative SpocOrbit Website Health dashboard preview',
  title: 'Website Health',
  score: 92,
  scoreLabel: 'SEO Score',
  menu: [
    { label: 'Dashboard', icon: LayoutDashboard },
    { label: 'SEO Audit', icon: SearchCheck },
    { label: 'Backlinks', icon: ChainLink },
    { label: 'AI Growth', icon: Bot },
    { label: 'Reports', icon: FileText },
  ] as PreviewMenuItem[],
  /** Organic traffic growth on a 0–100 scale. */
  series: [22, 30, 26, 40, 36, 50, 46, 62, 70, 88],
  tiles: [
    { value: '68', label: 'Backlinks', icon: ChainLink, tone: 'accent' },
    { value: '12', label: 'Issues', icon: TriangleAlert, tone: 'danger' },
    { value: '58', label: 'Keywords', icon: Star, tone: 'gold' },
    { value: '82%', label: 'Fixed', icon: CircleCheck, tone: 'success' },
  ],
};

// ---------- Core values ----------
export const CORE_VALUES = {
  title: 'Our Core Values',
  subtitle: 'The principles that drive everything we build at SpocOrbit.',
  items: [
    { title: 'Customer First', description: 'Your growth and success are at the heart of our product.', icon: Target },
    { title: 'Innovation', description: 'We continuously build smarter, AI-powered solutions.', icon: Layers },
    { title: 'Trust & Transparency', description: 'Clear insights, reliable data and a platform you can count on.', icon: ShieldCheck },
    { title: 'Growth Together', description: 'We grow when our customers, partners and community grow.', icon: Users },
  ] as MarketingFeature[],
};

// ---------- Team ----------
export interface TeamPortrait {
  src: string;
  /** Approved name/role for the alt text. Empty until confirmed: no invented identities. */
  alt: string;
}

export const TEAM = {
  titleLead: 'The Team Behind',
  titleAccent: 'SpocOrbit',
  description:
    'A passionate team of engineers, product builders and marketing experts with a shared goal — making digital growth simpler and more effective for everyone.',
  groupLabel: 'SpocOrbit team portraits',
  /**
   * Team photographs, in the reference order. TEMPORARY: cut from the approved reference design (slanted lavender
   * tile included, transparent corners). Replace with confirmed team photos and names before release.
   */
  portraits: [
    { src: '/marketing/about/team-1.webp', alt: '' },
    { src: '/marketing/about/team-2.webp', alt: '' },
    { src: '/marketing/about/team-3.webp', alt: '' },
    { src: '/marketing/about/team-4.webp', alt: '' },
  ] as TeamPortrait[],
};

// ---------- Trusted by (logos come from features/marketing/partners.ts) ----------
export const ABOUT_TRUSTED = {
  title: 'Trusted by Growing Businesses',
  description:
    'Businesses, marketers and agencies across industries rely on SpocOrbit to improve their search visibility and drive real results.',
};

// ---------- Final CTA ----------
export const ABOUT_CTA: FinalCtaContent = {
  title: 'Ready to Grow with SpocOrbit?',
  description: 'Start your free trial today and experience the power of AI-driven SEO growth.',
  cta: 'Start Free Trial',
};
