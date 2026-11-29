import type { IconComponent } from '../../components/icons';
import {
  Search, ChainLink, Sparkles, BarsOutline, CalendarCheck, Users, ShieldCheck, Zap,
} from '../../components/icons';
import { PARTNERS } from '../marketing/partners';

/**
 * FE-HOME-001: every word, figure, link and asset path on the public homepage, transcribed from the approved
 * reference. Sections render from here so copy changes never touch layout code.
 * Assets under /marketing/ are supplied by the business (see DG-HOME-001-NOTES.md); stats, rating and
 * testimonials must be the approved, verified versions before release. Header/footer links live in
 * components/publicNav.ts (shared by every public page).
 */

// ---------- Hero ----------
export const HERO = {
  eyebrow: 'All-in-One SEO Growth Platform',
  titleLine1: 'Audit. Optimize. Grow.',
  titleLine2: 'Your Website',
  titleAccent: 'with AI',
  description:
    'A powerful, all-in-one SEO platform to find issues, fix them faster, build authority and grow organic traffic with AI-driven insights and automation.',
  highlights: [
    'On-Page & Technical SEO',
    'Off-Page SEO & Backlinks',
    'AI Growth Manager',
    'SEO Reporting & Alerts',
    'Automated Crawling',
    'Team Collaboration',
  ],
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Watch Demo',
  /** Approved demo video URL, supplied by marketing (opens in a new tab). Empty = the button scrolls to the features. */
  demoUrl: '',
  trust: ['No credit card required', 'Free plan available', 'Cancel anytime'],
} as const;

// ---------- Dashboard preview (static, decorative demo figures from the reference) ----------
export const PREVIEW = {
  menu: ['Dashboard', 'SEO Audit', 'Crawls', 'Reports', 'Projects', 'Settings'],
  title: 'Website SEO Health',
  site: 'spocdev.com',
  score: 92,
  trafficLabel: 'Organic Traffic',
  trafficChange: '+48%',
  /** Relative traffic series drawn as the line chart (0–100). */
  trafficSeries: [18, 30, 26, 40, 36, 52, 46, 58, 55, 66, 62, 78, 72, 92],
  tiles: [
    { value: '49', label: 'Pages Crawled', tone: 'neutral' },
    { value: '12', label: 'Issues', tone: 'danger' },
    { value: '8', label: 'Warnings', tone: 'warning' },
    { value: '0', label: 'Critical', tone: 'neutral' },
  ],
  issues: [
    { label: 'Add meta description to 4 pages', tone: 'danger' },
    { label: 'Fix 3 broken links', tone: 'orange' },
    { label: 'Improve page load speed', tone: 'warning' },
  ],
} as const;

// ---------- Trusted by ----------
// FE-ABOUT-001: the partner list is shared with the About page (features/marketing/partners.ts).

export const TRUSTED = {
  title: 'Trusted by growing businesses and marketing teams',
  partners: PARTNERS,
  rating: { value: '4.8/5', label: 'Customer Rating', laurel: '/marketing/rating-laurel.png' },
} as const;

// ---------- Features ----------
export interface FeatureCard {
  title: string;
  description: string;
  icon: IconComponent;
  /** The existing (protected) module page; signed-out visitors are sent to registration instead. */
  to: string;
}

export const FEATURES = {
  titleLead: 'Everything You Need to',
  titleAccent: 'Grow Organically',
  subtitle: 'A complete suite of SEO and marketing tools in one platform.',
  cards: [
    { title: 'On-Page SEO', description: 'Find and fix on-page, technical and indexability issues.', icon: Search, to: '/on-page-seo' },
    { title: 'Off-Page SEO', description: 'Discover backlinks, track authority and grow your link profile.', icon: ChainLink, to: '/features/off-page-seo' },
    { title: 'AI Growth Manager', description: 'Get AI-powered recommendations, content ideas and action plans.', icon: Sparkles, to: '/features/ai-growth-manager' },
    { title: 'SEO Reporting', description: 'Track performance, changes and SEO progress over time.', icon: BarsOutline, to: '/reports' },
    { title: 'Automated Crawling', description: 'Schedule website crawls and get automatic email reports.', icon: CalendarCheck, to: '/on-page-seo/audit-schedules' },
    { title: 'Team & Collaboration', description: 'Work with your team, manage projects and share reports easily.', icon: Users, to: '/settings/members' },
  ] as FeatureCard[],
};

// ---------- Steps ----------
export const STEPS = {
  titleLead: 'Get SEO Results',
  titleIn: 'in',
  titleAccent: '3 Simple Steps',
  description: 'Set up your website, run an audit and start improving your search performance.',
  items: [
    { title: 'Add Your Website', description: 'Enter your site and verify ownership.', icon: ChainLink },
    { title: 'Run SEO Audit', description: 'We crawl, analyze and find actionable issues.', icon: Search },
    { title: 'Optimize & Grow', description: 'Fix issues, track progress and grow organic traffic.', icon: BarsOutline },
  ],
};

// ---------- Stats (approved values required before release) ----------
export const STATS: { value: string; label: string; icon: IconComponent }[] = [
  { value: '10,000+', label: 'Websites Analyzed', icon: Users },
  { value: '2,500+', label: 'Businesses Trust Us', icon: ShieldCheck },
  { value: '1M+', label: 'Pages Crawled', icon: BarsOutline },
  { value: '48%', label: 'Average Traffic Growth', icon: Zap },
];

// ---------- Pricing ----------
export const PRICING = {
  titleLead: 'Simple &',
  titleAccent: 'Flexible Pricing',
  subtitle: 'Choose a plan that fits your growth goals.',
  popularLabel: 'Popular',
};

export interface PlanDisplay {
  /** Matched case-insensitively against `Plan.code` from GET /v1/plans. */
  code: string;
  name: string;
  description: string;
  cta: string;
  popular: boolean;
  /** Shown only while the plan API is loading or unavailable, so the layout never collapses. */
  fallbackPrice: number;
}

/** Display text the plan API does not carry (subtitle, button label, "Popular"), in the reference's order. */
export const PLAN_DISPLAY: PlanDisplay[] = [
  { code: 'free', name: 'Free', description: 'Get started and explore core features.', cta: 'Get Started', popular: false, fallbackPrice: 0 },
  { code: 'starter', name: 'Starter', description: 'For individuals and small businesses.', cta: 'Choose Plan', popular: false, fallbackPrice: 19 },
  { code: 'pro', name: 'Pro', description: 'For growing businesses with more websites.', cta: 'Choose Plan', popular: true, fallbackPrice: 49 },
  { code: 'agency', name: 'Agency', description: 'For agencies and large teams.', cta: 'Choose Plan', popular: false, fallbackPrice: 149 },
];

// ---------- Testimonials (approved quotes and photos required before release) ----------
export interface Testimonial {
  quote: string;
  name: string;
  role: string;
  photo: string;
}

export const TESTIMONIALS = {
  title: 'What Our Users Say',
  items: [
    {
      quote: 'SpocOrbit helps us find and fix SEO issues quickly. Our organic traffic increased by 52% in just 2 months.',
      name: 'Amit Sharma',
      role: 'Marketing Head, Koenig Solutions',
      photo: '/marketing/testimonials/amit-sharma.webp',
    },
    {
      quote: 'The automated crawls and clear recommendations save us hours every week.',
      name: 'Priya Verma',
      role: 'Growth Manager, SkillUpWork',
      photo: '/marketing/testimonials/priya-verma.webp',
    },
    {
      quote: 'A complete and easy-to-use SEO platform for our entire team.',
      name: 'Rahul Mehta',
      role: 'Founder, RoadMech',
      photo: '/marketing/testimonials/rahul-mehta.webp',
    },
  ] as Testimonial[],
};

// ---------- Final CTA ----------
export const FINAL_CTA = {
  title: 'Ready to Grow Your Website?',
  description: 'Start your free account today and discover how SpocOrbit can accelerate your SEO growth.',
  cta: 'Start Free Trial',
  illustration: '/marketing/growth-illustration.png',
};
