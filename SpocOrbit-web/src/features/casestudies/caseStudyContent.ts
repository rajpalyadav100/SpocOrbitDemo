import {
  BarsOutline, Buildings, ChartColumn, GraduationCap, Heart, LayoutDashboard, Store, Target, Trophy, Users,
} from '../../components/icons';
import { LEGACY_NAMED_PARTNER } from '../../compat/legacyBrand';
import type { StatItem } from '../home/StatsStrip';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import type { CaseStudy, CaseStudyFilter, CaseStudyImage } from './caseStudyTypes';

/**
 * FE-CASE-001: every word, figure and asset path on the public Case Studies page (/case-studies), transcribed from the
 * approved reference. All figures are reference values awaiting marketing approval and customer verification
 * (see FE-CASE-001-NOTES.md). There is no case-study API/CMS yet; caseStudyLib.ts is the single reader of this module.
 * Images under /marketing/case-studies/ are TEMPORARY 2x crops of the approved reference design (as FE-ABOUT-001's hero);
 * replace them with the business-supplied originals at the same aspect ratios.
 */

// ---------- Hero ----------
export const CASE_HERO = {
  label: 'Case Studies',
  labelIcon: ChartColumn,
  titleLead: 'Real Results with',
  titleAccent: 'SpocOrbit',
  description:
    'See how businesses, agencies and marketers are using SpocOrbit to improve SEO, grow traffic and generate measurable results.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Watch Success Stories',
  /** Approved video/story URL (opens in a new tab). Empty = the button scrolls to More Success Stories. */
  storyUrl: '',
  /**
   * TEMPORARY: cut from the approved reference design (FE-ABOUT-001 precedent). Replace with the original export.
   * Dashboard figures are illustrative, not verified customer results.
   */
  image: {
    src: '/marketing/case-studies/hero-growth-dashboard.webp',
    alt: 'Illustrative SpocOrbit growth dashboard on a laptop: +320% organic traffic, +185% keyword rankings and +4.8x leads & conversions',
    width: 1108,
    height: 592,
  } as CaseStudyImage,
};

/** In-page target of "Watch Success Stories" until an approved story URL exists. */
export const MORE_STORIES_ANCHOR = 'more-success-stories';

// ---------- Statistics (approved values required before release) ----------
export const CASE_STATS: StatItem[] = [
  { value: '50+', label: 'Success Stories', icon: Trophy },
  { value: '20+', label: 'Industries', icon: Users },
  { value: '3.2x', label: 'Average Traffic Growth', icon: BarsOutline },
  { value: '96%', label: 'Customer Satisfaction', icon: Target },
];

// ---------- Filters (exact reference order) ----------
export const CASE_STUDY_FILTERS: CaseStudyFilter[] = [
  { key: 'all', label: 'All Case Studies', icon: LayoutDashboard },
  { key: 'saas', label: 'SaaS', icon: Users },
  { key: 'education', label: 'Education', icon: GraduationCap },
  { key: 'healthcare', label: 'Healthcare', icon: Heart },
  { key: 'ecommerce', label: 'eCommerce', icon: Store },
  { key: 'agency', label: 'Agency', icon: Buildings },
];

const img = (name: string, alt: string, width: number, height: number): CaseStudyImage => ({
  src: `/marketing/case-studies/${name}.webp`, alt, width, height,
});

// ---------- Featured case study ----------
export const FEATURED_CASE_STUDY: CaseStudy = {
  slug: 'skillupwork-organic-traffic-growth',
  company: 'SkillUpWork',
  title: 'How SkillUpWork Grew Organic Traffic by 320% in 3 Months',
  summary:
    "Discover how SkillUpWork used SpocOrbit's On-Page, Off-Page and AI Growth Manager to improve search visibility, rank for high-intent keywords and increase qualified leads.",
  industryLabel: 'Education & LMS',
  filterKey: 'education',
  image: img('skillupwork-featured', 'Laptop showing the SkillUpWork website on a desk with a plant', 712, 368),
  metrics: [
    { value: '+320%', label: 'Organic Traffic' },
    { value: '+185%', label: 'Keyword Rankings' },
    { value: '+4.8x', label: 'Lead Conversions' },
  ],
};

export const FEATURED_HEADING = { lead: 'Featured ', accent: 'Case Study', cta: 'Read Full Case Study' };

// ---------- More success stories (exact reference order) ----------
export const MORE_STORIES_HEADING = { lead: 'More ', accent: 'Success Stories', cta: 'Read Case Study' };

/** The agency's name is the FE-REN-001 legacy display name, so it comes from src/compat (slug and file avoid it). */
const AGENCY = LEGACY_NAMED_PARTNER.name;

export const CASE_STUDIES: CaseStudy[] = [
  {
    slug: 'carenexus-appointments-growth',
    company: 'CareNexus',
    title: 'How CareNexus Increased Appointments by 210%',
    industryLabel: 'Healthcare',
    filterKey: 'healthcare',
    image: img('carenexus-office', 'CareNexus Healthcare OS office building with the CareNexus sign', 590, 230),
    metrics: [
      { value: '+210%', label: 'Appointments' },
      { value: '+95%', label: 'Organic Traffic' },
    ],
  },
  {
    slug: 'roadmech-page-one-rankings',
    company: 'RoadMech',
    title: 'How RoadMech Ranked on Page 1 for 50+ Keywords',
    industryLabel: 'Automotive',
    // Automotive has no matching filter in the approved design: shown under All Case Studies only.
    filterKey: null,
    image: img('roadmech-office', 'RoadMech Auto Services office with the RoadMech sign', 590, 230),
    metrics: [
      { value: '+280%', label: 'Organic Traffic' },
      { value: '+160%', label: 'Service Bookings' },
    ],
  },
  {
    slug: 'marketing-agency-client-seo-at-scale',
    company: AGENCY,
    title: `How ${AGENCY} Improved Client SEO Performance at Scale`,
    industryLabel: 'Marketing Agency',
    filterKey: 'agency',
    image: img('agency-office', `${AGENCY} office with the ${AGENCY} sign`, 590, 230),
    metrics: [
      { value: '+3.5x', label: 'Client Traffic' },
      { value: '+70%', label: 'Keyword Coverage' },
    ],
  },
];

// ---------- Final CTA ----------
export const CASE_CTA: FinalCtaContent = {
  title: 'Become Our Next Success Story',
  description: 'Start your free trial and see how SpocOrbit can grow your business too.',
  cta: 'Start Free Trial',
};
