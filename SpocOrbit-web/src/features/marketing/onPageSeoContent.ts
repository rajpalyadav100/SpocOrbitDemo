import { FEATURES_PATH } from '../../components/publicNav';
import type { IconComponent } from '../../components/icons';
import {
  AppWindow, Settings, CodeXml, FileText, Image, Network, Lightbulb, Gauge, Star, CircleCheck, ChainLink, Search, ChartColumn,
  SquareCheck,
} from '../../components/icons';
import { HERO, PREVIEW } from '../home/homeContent';
import type {
  FeatureGridContent, FeatureHeroContent, FinalCtaContent, HowItWorksContent, MarketingFeature, WhyContent,
} from './marketingTypes';

/**
 * FE-MKT-001: every word, figure and icon on the public On-Page SEO feature page, transcribed from the approved
 * reference. Sections render from here so copy changes never touch layout code. Preview and illustration figures
 * are illustrative sample data, not real audit results.
 */

// ---------- Breadcrumb ----------
/** FE-MKT-004: "Features" goes to the Platform Features page (was the homepage features section). */
export const BREADCRUMB = [{ label: 'Features', to: FEATURES_PATH }, { label: 'On-Page SEO' }];

// ---------- Hero ----------
export const ONPAGE_HERO: FeatureHeroContent = {
  label: 'On-Page SEO',
  labelIcon: SquareCheck,
  titleLines: ['Audit & Optimize Your', 'Website for Higher'],
  titleAccent: 'Search Rankings',
  description:
    'Find and fix on-page, technical and content SEO issues with automated crawling, in-depth analysis and actionable recommendations.',
  primaryCta: 'Start Free Audit',
  secondaryCta: 'Watch Demo',
  /** Same approved demo destination as the homepage. Empty = the button goes to the homepage features section. */
  demoUrl: HERO.demoUrl as string,
  trust: ['No credit card required', 'Setup in minutes', 'Actionable insights'],
};

// ---------- Hero dashboard preview (illustrative) ----------
export type SeverityTone = 'critical' | 'high' | 'medium' | 'low';
export type StatTone = 'accent' | 'danger' | 'gold' | 'success';

export const AUDIT_PREVIEW = {
  /** Same sidebar as the homepage preview; "SEO Audit" is the active item here. */
  menu: PREVIEW.menu,
  activeMenuIndex: 1,
  title: 'On-Page SEO Audit',
  site: 'spocdev.com',
  runLabel: 'Run New Audit',
  score: 92,
  scoreLabel: 'SEO Score',
  severityTitle: 'Issues by Severity',
  severity: [
    { label: 'Critical', count: 0, tone: 'critical' },
    { label: 'High', count: 8, tone: 'high' },
    { label: 'Medium', count: 12, tone: 'medium' },
    { label: 'Low', count: 29, tone: 'low' },
  ] as { label: string; count: number; tone: SeverityTone }[],
  stats: [
    { value: '49', label: 'Pages Crawled', icon: Network, tone: 'accent' },
    { value: '12', label: 'Issues Found', icon: Lightbulb, tone: 'danger' },
    { value: '28', label: 'Recommendations', icon: Star, tone: 'gold' },
    { value: '92%', label: 'Site Health', icon: CircleCheck, tone: 'success' },
  ] as { value: string; label: string; icon: IconComponent; tone: StatTone }[],
};

// ---------- Complete On-Page SEO Analysis ----------
export const ANALYSIS: FeatureGridContent = {
  titleLead: 'Complete',
  titleAccent: 'On-Page SEO',
  titleTail: 'Analysis',
  subtitle: "Everything you need to audit, fix and improve your website's on-page performance.",
  cards: [
    { title: 'Website Crawling', description: 'Crawl your website and analyze every important page.', icon: AppWindow },
    { title: 'Technical SEO', description: 'Check indexability, crawlability, canonical, robots and more.', icon: Settings },
    { title: 'Page Facts & Metadata', description: 'Analyze titles, meta descriptions, headings and structured data.', icon: CodeXml },
    { title: 'Content Quality', description: 'Find thin, duplicate and low-quality content.', icon: FileText },
    { title: 'Links & Images', description: 'Audit internal, external and broken links with image SEO.', icon: Image },
    { title: 'Sitemaps', description: 'Validate XML sitemaps and check coverage.', icon: Network },
    { title: 'Recommendations', description: 'Get clear, prioritized actions to fix issues and improve rankings.', icon: Lightbulb },
    { title: 'Page Performance', description: 'Analyze page speed, Core Web Vitals and overall user experience.', icon: Gauge },
  ] as MarketingFeature[],
};

// ---------- Why Use SpocOrbit On-Page SEO ----------
export const WHY: WhyContent & { checklist: string[]; score: number; scoreLabel: string; growthBars: number[] } = {
  titleLead: 'Why Use SpocOrbit',
  titleAccent: 'On-Page SEO?',
  checklist: [
    'Title & Meta Tags',
    'Heading Structure (H1–H6)',
    'Indexability & Crawlability',
    'Internal & External Links',
    'Images & Alt Text',
    'Structured Data',
  ],
  score: 92,
  scoreLabel: 'SEO Score',
  /** Relative bar heights of the growth chart (0–100). */
  growthBars: [22, 34, 30, 46, 58, 72],
  benefits: [
    'Get a complete on-page and technical SEO audit in minutes.',
    'Identify and fix critical issues that impact your rankings.',
    'Receive prioritized, easy-to-follow recommendations.',
    'Track changes and monitor SEO improvements over time.',
    'Designed for businesses, agencies and marketing teams.',
  ],
};

// ---------- How It Works ----------
export const HOW_IT_WORKS: HowItWorksContent = {
  title: 'How It Works',
  description: 'Start improving your on-page SEO in three simple steps.',
  steps: [
    { title: 'Add Your Website', description: 'Enter your site URL and verify ownership.', icon: ChainLink },
    { title: 'Run an Audit', description: 'We crawl and analyze your website for SEO issues.', icon: Search },
    { title: 'Get Actionable Results', description: 'Review issues, follow recommendations and improve your rankings.', icon: ChartColumn },
  ] as MarketingFeature[],
};

// ---------- Final CTA ----------
export const ONPAGE_CTA: FinalCtaContent = {
  title: "Improve Your Website's SEO Today",
  description: 'Run a free on-page SEO audit and get actionable insights in minutes.',
  cta: 'Start Free Audit',
};
