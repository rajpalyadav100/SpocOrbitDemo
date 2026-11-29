import { FEATURES_PATH } from '../../components/publicNav';
import {
  Zap, FileText, Target, Network, Sparkles, ChartColumn, CalendarCheck, ChartBarsUp, Layers, Lightbulb, Rocket,
  Store, Users, User, Search, Wrench, Settings, LayoutDashboard, SearchCheck, ChainLink, Folder,
} from '../../components/icons';
import { HERO } from '../home/homeContent';
import type {
  FeatureGridContent, FeatureHeroContent, FinalCtaContent, HowItWorksContent, MarketingFeature, PreviewMenuItem, WhyContent,
} from './marketingTypes';

/**
 * FE-MKT-003: every word and icon on the public AI Growth Manager feature page, transcribed from the approved
 * reference. The hero chat preview is illustrative only: no AI service is called and no answer is generated.
 */

// ---------- Breadcrumb ----------
/** FE-MKT-004: "Features" goes to the Platform Features page (was the homepage features section). */
export const AI_BREADCRUMB = [{ label: 'Features', to: FEATURES_PATH }, { label: 'AI Growth Manager' }];

// ---------- Hero ----------
export const AI_HERO: FeatureHeroContent = {
  label: 'AI Growth Manager',
  labelIcon: Sparkles,
  titleLines: ['Grow Your Website', 'Faster with an'],
  titleAccent: 'AI-Powered SEO Assistant',
  description:
    'Get intelligent SEO recommendations, content ideas, task automation and growth insights — all in one place.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Watch Demo',
  /** Same approved demo destination as the homepage. */
  demoUrl: HERO.demoUrl as string,
  trust: ['AI-driven insights', 'Save time', 'Get actionable growth plans'],
};

// ---------- Hero assistant preview (illustrative) ----------
export const AI_PREVIEW = {
  menu: [
    { label: 'Dashboard', icon: LayoutDashboard },
    { label: 'SEO Audit', icon: SearchCheck },
    { label: 'Off-Page SEO', icon: ChainLink },
    { label: 'AI Growth Manager', icon: Sparkles },
    { label: 'Reports', icon: FileText },
    { label: 'Projects', icon: Folder },
    { label: 'Settings', icon: Settings },
  ] as PreviewMenuItem[],
  activeMenuIndex: 3,
  title: 'AI Growth Manager',
  subtitle: 'Your AI-powered SEO & marketing assistant',
  badge: 'GPT Powered',
  message: 'How can I help grow your website today?',
  actions: [
    { label: 'Analyze my website', icon: Search },
    { label: 'Find keyword ideas', icon: Search },
    { label: 'Create content plan', icon: FileText },
    { label: 'Suggest growth tasks', icon: Zap },
  ] as PreviewMenuItem[],
  placeholder: 'Ask anything about SEO, content or growth...',
};

// ---------- Powerful AI Capabilities for SEO Growth ----------
export const AI_CAPABILITIES: FeatureGridContent = {
  titleLead: 'Powerful',
  titleAccent: 'AI Capabilities',
  titleTail: 'for SEO Growth',
  subtitle: 'Intelligent tools to analyze, create, automate and grow your organic presence.',
  cards: [
    { title: 'AI SEO Recommendations', description: 'Get prioritized, data-driven actions to improve rankings.', icon: Zap },
    { title: 'AI Content Ideas', description: 'Generate topic ideas, blog titles and outlines with AI.', icon: FileText },
    { title: 'Keyword Opportunities', description: 'Discover high-potential keywords and content gaps.', icon: Target },
    { title: 'Growth Workflows', description: 'Automate recurring SEO and marketing tasks.', icon: Network },
    { title: 'Content Optimization', description: 'Get AI suggestions to improve existing content.', icon: Sparkles },
    { title: 'Competitor Insights', description: 'Analyze competitors and get actionable growth strategies.', icon: ChartColumn },
    { title: 'Task & Plan Automation', description: 'Create and track SEO action plans automatically.', icon: CalendarCheck },
    { title: 'Growth Reports', description: 'Get AI-generated summaries and progress reports.', icon: ChartBarsUp },
  ],
};

// ---------- Why Use the AI Growth Manager ----------
export const AI_WHY: WhyContent & { actions: { left: PreviewMenuItem[]; right: PreviewMenuItem[] } } = {
  titleLead: 'Why Use the',
  titleAccent: 'AI Growth Manager?',
  /** Action cards around the laptop illustration, top to bottom. */
  actions: {
    left: [
      { label: 'Audit Website', icon: Search },
      { label: 'Find Keywords', icon: Target },
      { label: 'Create Content', icon: FileText },
    ],
    right: [
      { label: 'Fix Issues', icon: Wrench },
      { label: 'Automate Tasks', icon: Settings },
      { label: 'Track Growth', icon: ChartBarsUp },
    ],
  },
  benefits: [
    'Turn SEO data into clear, actionable growth plans.',
    'Create high-quality, SEO-ready content ideas in seconds.',
    'Automate repetitive SEO and reporting tasks.',
    'Make faster, data-backed marketing decisions.',
    'Save time and grow organic traffic consistently.',
  ],
};

// ---------- How It Works ----------
export const AI_HOW_IT_WORKS: HowItWorksContent = {
  title: 'How It Works',
  description: 'From insight to action in three simple steps.',
  steps: [
    { title: 'Analyze', description: 'AI analyzes your website, performance and opportunities.', icon: Layers },
    { title: 'Plan', description: 'Get a personalized SEO and content growth plan.', icon: Lightbulb },
    { title: 'Grow', description: 'Execute tasks, track progress and see real results.', icon: Rocket },
  ],
};

// ---------- Use Cases ----------
export const AI_USE_CASES: { title: string; audiences: MarketingFeature[] } = {
  title: 'Use Cases',
  audiences: [
    { title: 'Businesses', description: 'Increase visibility, traffic and leads with AI insights.', icon: Store },
    { title: 'Agencies', description: 'Manage multiple clients with automated SEO plans.', icon: Users },
    { title: 'Marketers', description: 'Get content ideas, keyword opportunities and quick wins.', icon: User },
    { title: 'Startups', description: 'Build organic growth from day one with AI guidance.', icon: Rocket },
  ],
};

// ---------- Final CTA ----------
export const AI_CTA: FinalCtaContent = {
  title: 'Ready to Grow with AI?',
  description: 'Start your free trial and experience the power of AI-driven SEO growth.',
  cta: 'Start Free Trial',
};
