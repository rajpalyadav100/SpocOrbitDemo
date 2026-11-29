import {
  AppWindow, Bot, CalendarCheck, ChainLink, ChartColumn, CodeXml, Crown, FileText, LayoutDashboard, Layers, Leaf,
  Link2 as LinkIcon, Rocket, SearchCheck, Tag, Users, type IconComponent,
} from '../../components/icons';
import type { FinalCtaContent, PreviewMenuItem } from '../marketing/marketingTypes';
import { formatCount } from './pricingLib';

/**
 * FE-PRICE-001: copy of the public Pricing & Plans page (/pricing), verbatim from the approved reference.
 * Prices, limits and switches shown on the page come from GET /v1/plans when the catalog has them; the values here are
 * the approved fallbacks used while the catalog loads or when it lacks a value (see FE-PRICE-001-NOTES.md).
 */

export const PRICING_HERO = {
  label: 'Pricing & Plans',
  titleLine: 'Simple & Flexible Pricing',
  titleLead: 'for ',
  titleAccent: 'Every Growth Stage',
  description: 'Choose a plan that fits your business goals. Start free, upgrade as you grow, and unlock the full power of SpocOrbit.',
  trust: ['14-day free trial', 'No credit card required', 'Cancel anytime'],
};

/** Illustrative dashboard preview in the hero (sample values, never live data). */
export const PRICING_PREVIEW = {
  label: 'Illustrative SpocOrbit SEO growth dashboard preview',
  title: 'SEO Growth',
  menu: [
    { label: 'Dashboard', icon: LayoutDashboard },
    { label: 'SEO Audit', icon: SearchCheck },
    { label: 'On-Page SEO', icon: FileText },
    { label: 'Off-Page SEO', icon: ChainLink },
    { label: 'AI Growth Manager', icon: Bot },
    { label: 'Reports', icon: ChartColumn },
  ] as PreviewMenuItem[],
  months: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'],
  /** Chart values on a 0–100 scale, one per month. */
  series: [18, 26, 22, 34, 40, 36, 48, 44, 56, 62, 68, 88],
};

export const PLANS_HEADING = {
  titleLead: 'Choose Your ',
  titleAccent: 'SpocOrbit',
  titleTail: ' Plan',
  subtitle: 'Powerful SEO and marketing tools for businesses, agencies and growing teams.',
};

export const BILLING_TOGGLE = {
  label: 'Billing interval',
  monthly: 'Monthly',
  yearly: 'Yearly',
  saveBadge: 'Save 20%',
  /**
   * The backend bills monthly only (BillingService / CreateCheckoutSessionRequestValidator accept `Month` only) and the
   * catalog has no yearly price. Until it does, Yearly keeps monthly prices, shows this note and hides the saving badge.
   */
  yearlyAvailable: false,
  yearlyUnavailable: 'Yearly billing is not available yet. Prices shown are billed monthly.',
};

export interface CardFeature {
  /** Approved copy, used when the catalog has no value for `limitCode`. */
  text: string;
  /** Entitlement feature code whose limit replaces the copy (see `format`). */
  limitCode?: string;
  format?: (limit: number | null) => string;
}

export interface PricingPlanContent {
  /** Matched case-insensitively against `Plan.code` from GET /v1/plans. */
  code: string;
  name: string;
  description: string;
  cta: string;
  popular: boolean;
  icon: IconComponent;
  fallbackPrice: number;
  features: CardFeature[];
}

const websites = (n: number | null) => (n === null ? 'Unlimited Websites' : n === 1 ? '1 Website' : `Up to ${formatCount(n)} Websites`);
const pages = (n: number | null) => (n === null ? 'Unlimited Pages Crawl' : `Up to ${formatCount(n)} Pages Crawl`);

/** The four cards, in the reference's order. */
export const PRICING_PLANS: PricingPlanContent[] = [
  {
    code: 'free', name: 'Free', description: 'Get started and explore core features.', cta: 'Get Started', popular: false, icon: Leaf, fallbackPrice: 0,
    features: [
      { text: '1 Website', limitCode: 'max_websites', format: websites },
      { text: 'Basic Website Audit' },
      { text: 'Up to 100 Pages Crawl', limitCode: 'max_pages_per_website', format: pages },
      { text: 'Limited Reports' },
    ],
  },
  {
    code: 'starter', name: 'Starter', description: 'Ideal for individuals and small businesses.', cta: 'Choose Plan', popular: false, icon: Rocket, fallbackPrice: 19,
    features: [
      { text: 'Up to 5 Websites', limitCode: 'max_websites', format: websites },
      { text: 'On-Page & Technical SEO' },
      { text: 'Up to 1,000 Pages Crawl', limitCode: 'max_pages_per_website', format: pages },
      { text: 'Basic Backlink Analysis' },
      { text: 'Email Reports' },
    ],
  },
  {
    code: 'pro', name: 'Pro', description: 'For growing businesses with more websites.', cta: 'Choose Plan', popular: true, icon: Crown, fallbackPrice: 49,
    features: [
      { text: 'Up to 20 Websites', limitCode: 'max_websites', format: websites },
      { text: 'Full SEO Audit (On & Off-Page)' },
      { text: 'Up to 10,000 Pages Crawl', limitCode: 'max_pages_per_website', format: pages },
      { text: 'Backlink & Competitor Analysis' },
      { text: 'AI Growth Manager' },
      { text: 'Scheduled Reports & Alerts' },
    ],
  },
  {
    code: 'agency', name: 'Agency', description: 'For agencies and large teams.', cta: 'Choose Plan', popular: false, icon: Layers, fallbackPrice: 149,
    features: [
      { text: 'Unlimited Websites', limitCode: 'max_websites', format: websites },
      { text: 'All Pro Features' },
      { text: 'White-label Reports' },
      { text: 'Team Collaboration (Unlimited)' },
      { text: 'Priority Support' },
      { text: 'API Access' },
    ],
  },
];

export const POPULAR_LABEL = 'Most Popular';

/** A comparison cell: text, or true (included) / false (not included). */
export type ComparisonCell = string | boolean;

export interface ComparisonRow {
  label: string;
  icon: IconComponent;
  /** Entitlement feature code; when the catalog has it, the API value replaces `fallback`. */
  featureCode?: string;
  /** 'limit' renders the number ("Up to N" when `upTo`); 'switch' renders ✓ / –. */
  kind: 'limit' | 'switch';
  upTo?: boolean;
  /** Approved values for Free, Starter, Pro, Agency (in that order). */
  fallback: [ComparisonCell, ComparisonCell, ComparisonCell, ComparisonCell];
}

export const COMPARISON = {
  title: 'Compare Plans & Features',
  featureHeader: 'Features',
  rows: [
    { label: 'Websites', icon: AppWindow, featureCode: 'max_websites', kind: 'limit', upTo: true, fallback: ['1', 'Up to 5', 'Up to 20', 'Unlimited'] },
    { label: 'Pages Crawl (per audit)', icon: FileText, featureCode: 'max_pages_per_website', kind: 'limit', fallback: ['100', '1,000', '10,000', 'Unlimited'] },
    { label: 'On-Page SEO Audit', icon: LinkIcon, kind: 'switch', fallback: [true, true, true, true] },
    { label: 'Off-Page SEO (Backlinks)', icon: ChainLink, featureCode: 'offpage_seo', kind: 'switch', fallback: [false, true, true, true] },
    { label: 'AI Growth Manager', icon: Bot, kind: 'switch', fallback: [false, false, true, true] },
    { label: 'Scheduled Reports & Alerts', icon: CalendarCheck, kind: 'switch', fallback: [false, true, true, true] },
    { label: 'Team Collaboration', icon: Users, kind: 'switch', fallback: [false, false, true, true] },
    { label: 'White-label Reports', icon: Tag, kind: 'switch', fallback: [false, false, false, true] },
    { label: 'API Access', icon: CodeXml, featureCode: 'api_access', kind: 'switch', fallback: [false, false, false, true] },
  ] as ComparisonRow[],
};

export interface FaqItem {
  question: string;
  answer: string;
}

/** FAQ answers follow the current billing behaviour; product approval is tracked in FE-PRICE-001-NOTES.md. */
export const FAQ = {
  titleLines: ['Frequently', 'Asked '],
  titleAccent: 'Questions',
  description: ['Have questions about our pricing?', 'Find answers to common questions here.'],
  viewAll: 'View All FAQs',
  items: [
    {
      question: 'Can I try SpocOrbit for free?',
      answer: 'Yes. The Free plan lets you add a website, run a basic audit and explore core features at no cost. Upgrade whenever you need more.',
    },
    {
      question: 'Do I need a credit card for the free trial?',
      answer: 'No. You can create an account and use the Free plan without a credit card. Payment details are only requested when you choose a paid plan.',
    },
    {
      question: 'Can I change my plan later?',
      answer: 'Yes. You can upgrade at any time from Plans & billing. If you cancel a paid plan, you keep access until the end of the paid period and then move to the Free plan.',
    },
    {
      question: 'What happens if I exceed my plan limits?',
      answer: 'When you reach a limit, the action that needs more capacity is paused and you are offered an upgrade. Your existing data is kept.',
    },
    {
      question: 'Do you offer discounts for annual plans?',
      answer: 'Plans are currently billed monthly. Annual billing is not available yet; any annual pricing will be published on this page.',
    },
  ] as FaqItem[],
};

export const PRICING_CTA: FinalCtaContent = {
  title: 'Ready to Grow Your Website?',
  description: 'Start your free trial today and experience the full power of SpocOrbit.',
  cta: 'Start Free Trial',
};
