import {
  Calendar, CalendarClock, ChainLink, ChartColumn, CircleCheck, Clock, FileText, Layers, LayoutDashboard, Mail, Search,
  Target, TrendingUp, Users,
} from '../../components/icons';
import { CONTACT_PATH } from '../../components/publicNav';
import { CONTACT_CONFIG } from '../contact/contactConfig';
import type { StatItem } from '../home/StatsStrip';
import type { PreviewStat } from './platformFeaturesContent';
import type {
  FeatureHeroContent, FinalCtaContent, MarketingFeature, PreviewMenuItem, WhyContent,
} from './marketingTypes';

/**
 * FE-MKT-005: every word, icon and destination on the public SEO Reporting feature page (/features/seo-reporting),
 * transcribed from the approved reference. Report figures, the reporting period and template thumbnails are
 * illustrative sample content, never customer or live website data. Report types and templates are shown exactly as
 * designed (product decision) and are display-only; see FE-MKT-005-NOTES.md for the capabilities awaiting sign-off.
 */

// ---------- Hero ----------
export const REPORTING_HERO: FeatureHeroContent = {
  label: 'SEO Reporting',
  labelIcon: ChartColumn,
  titleLines: ['Automated SEO Reports'],
  titleAccentLead: 'That ',
  titleAccent: 'Drive Growth',
  description: 'Track performance, prove impact and keep your team and clients updated with clear, professional SEO reports.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Schedule a Report Demo',
  secondaryIcon: Calendar,
  /** Approved scheduling destination (VITE_CONTACT_BOOKING_URL). Never invented; empty = the Contact page. */
  demoUrl: CONTACT_CONFIG.bookingUrl,
  secondaryFallback: CONTACT_PATH,
};

// ---------- Hero laptop: "SEO Report" (illustrative) ----------
export const REPORTING_PREVIEW = {
  menu: [
    { label: 'Dashboard', icon: LayoutDashboard },
    { label: 'Reports', icon: FileText },
    { label: 'Schedules', icon: CalendarClock },
    { label: 'Templates', icon: Layers },
    { label: 'Recipients', icon: Users },
  ] as PreviewMenuItem[],
  activeMenuIndex: 1,
  title: 'SEO Report',
  stats: [
    { value: '+320%', label: 'Organic Traffic', icon: TrendingUp, tone: 'success' },
    { value: '+185%', label: 'Keyword Rankings', icon: TrendingUp, tone: 'success' },
    { value: '+4.8x', label: 'Conversions', icon: TrendingUp, tone: 'success' },
  ] as PreviewStat[],
  /** Organic growth, oldest to newest (relative units; the reference's stepped rise). */
  series: [8, 26, 26, 40, 36, 48, 48, 60, 68, 78],
  /** Faint axis labels of the illustrative chart. */
  months: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct'],
  yAxis: { labels: ['0', '5K', '10K', '15K'], max: 90 },
  download: 'PDF',
};

// ---------- Reporting benefits (four items, one row on desktop) ----------
export const REPORTING_BENEFITS: StatItem[] = [
  { value: 'Automated Reports', label: 'Save time with scheduled delivery.', icon: Clock },
  { value: 'Actionable Insights', label: 'Clear metrics and recommendations.', icon: ChartColumn },
  { value: 'Multi-Recipient', label: 'Share with team, clients or stakeholders.', icon: Users },
  { value: 'Professional & Branded', label: 'Custom branding and templates.', icon: FileText },
];

// ---------- Comprehensive SEO Reporting ----------
export const REPORT_TYPES: { titleLead: string; titleAccent: string; subtitle: string; cards: MarketingFeature[] } = {
  titleLead: 'Comprehensive',
  titleAccent: 'SEO Reporting',
  subtitle: 'All your SEO performance in one place with ready-to-share reports.',
  cards: [
    { title: 'Performance Report', description: 'Traffic, rankings, conversions and key SEO KPIs.', icon: ChartColumn },
    { title: 'On-Page SEO Report', description: 'Technical issues, page scores and optimization suggestions.', icon: Search },
    { title: 'Off-Page SEO Report', description: 'Backlinks, referring domains and link quality analysis.', icon: ChainLink },
    { title: 'Competitor Report', description: 'Compare your SEO performance with competitors.', icon: Users },
    { title: 'Keyword Report', description: 'Ranking changes, opportunities and keyword insights.', icon: Target },
    { title: 'Scheduled Reports', description: 'Automate reports weekly, monthly or on demand.', icon: Calendar },
  ],
};

// ---------- Sample SEO Report (illustrative) ----------
export const SAMPLE_REPORT = {
  heading: 'Sample SEO Report',
  title: 'SEO Performance Report',
  frequency: 'Monthly Report',
  period: 'Oct 1 – Oct 31, 2026',
  stats: [
    { value: '92', suffix: '/100', label: 'SEO Score', icon: CircleCheck, tone: 'success' },
    { value: '1.2M', label: 'Organic Traffic', icon: ChartColumn, tone: 'accent' },
    { value: '3.4K', label: 'Keywords', icon: Search, tone: 'accent' },
    { value: '+320%', label: 'Growth', icon: TrendingUp, tone: 'success' },
  ] as PreviewStat[],
  chartTitle: 'Organic Traffic Trend',
  /** Monthly organic traffic in thousands, May to October. */
  series: [320, 530, 760, 880, 1100, 1300],
  months: ['May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct'],
  yAxis: { labels: ['0', '300K', '600K', '900K', '1.2M', '1.5M'], max: 1500 },
};

// ---------- Report Templates ----------
export type TemplateThumb = 'trend' | 'client' | 'summary';

export const REPORT_TEMPLATES = {
  titleLead: 'Report',
  titleAccent: 'Templates',
  subtitle: 'Use ready-made templates or create your own branded reports.',
  /** Display only: no template action or destination is offered on the public page. */
  items: [
    { name: 'SEO Monthly Report', thumb: 'trend' },
    { name: 'Client Report (White-Label)', thumb: 'client' },
    { name: 'Executive Summary', thumb: 'summary' },
  ] as { name: string; thumb: TemplateThumb }[],
};

// ---------- Automate & Share (explanatory workflow, no controls) ----------
export const AUTOMATE_SHARE: { titleLead: string; titleAccent: string; description: string; steps: MarketingFeature[] } = {
  titleLead: 'Automate',
  titleAccent: '& Share',
  description: 'Set it once and let SpocOrbit deliver reports automatically.',
  steps: [
    { title: 'Schedule', description: 'Choose frequency (daily, weekly, monthly)', icon: Calendar },
    { title: 'Select Recipients', description: 'Add team, clients or stakeholders', icon: Users },
    { title: 'Get Reports', description: 'Delivered automatically to their inbox', icon: Mail },
  ],
};

// ---------- Why Use SpocOrbit Reports? ----------
export const REPORTING_WHY: WhyContent = {
  titleLead: 'Why Use',
  titleAccent: 'SpocOrbit',
  titleTail: ' Reports?',
  benefits: [
    'Get a complete view of your SEO progress.',
    'Save time with fully automated reporting.',
    'Easy to share with teams, clients and leadership.',
    'Professional, branded reports (PDF/HTML).',
    'Track long-term growth and ROI.',
  ],
};

// ---------- Final CTA ----------
export const REPORTING_CTA: FinalCtaContent = {
  title: 'See Your SEO Progress in Action',
  description: 'Create automated, professional SEO reports and make data-driven decisions.',
  cta: 'Start Free Trial',
};
