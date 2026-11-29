import type { IconComponent } from '../../components/icons';

/**
 * FE-MKT-002: content shapes shared by every public feature page (/features/*). Each page keeps its own copy in a
 * `<page>Content.ts` file and passes it to the shared sections, so copy changes never touch layout code.
 */

export interface MarketingFeature {
  title: string;
  description: string;
  icon: IconComponent;
  /** FE-MKT-004: optional "Learn More" action. Without `to` it renders as text only (no approved destination yet). */
  link?: { label: string; to?: string };
}

export interface FeatureHeroContent {
  label: string;
  labelIcon: IconComponent;
  /** Plain lines of the h1, each followed by a space. */
  titleLines: string[];
  /** Optional plain text on the accent line before the accent words (e.g. "& "). */
  titleAccentLead?: string;
  titleAccent: string;
  /** FE-MKT-004: optional plain text on the accent line after the accent words (e.g. " Platform"). */
  titleAccentTail?: string;
  description: string;
  primaryCta: string;
  secondaryCta: string;
  /** FE-MKT-004: icon of the secondary button. Default: play icon. */
  secondaryIcon?: IconComponent;
  /** Approved demo destination (external, new tab). Empty = the button goes to `secondaryFallback`. */
  demoUrl: string;
  /** FE-MKT-004: internal fallback when `demoUrl` is empty. Default: the homepage features section. */
  secondaryFallback?: string;
  /** Empty or omitted = no trust line. */
  trust?: string[];
}

export interface FeatureGridContent {
  titleLead: string;
  titleAccent: string;
  titleTail: string;
  subtitle: string;
  cards: MarketingFeature[];
}

export interface WhyContent {
  titleLead: string;
  titleAccent: string;
  /** FE-MKT-005: optional plain text after the accent words (e.g. " Reports?"). */
  titleTail?: string;
  benefits: string[];
}

export interface HowItWorksContent {
  title: string;
  /** FE-AUTH-FP-001: optional; the Forgot Password reference has no subheading. */
  description?: string;
  steps: MarketingFeature[];
}

export interface FinalCtaContent {
  title: string;
  description: string;
  cta: string;
}

export interface PreviewMenuItem {
  label: string;
  icon: IconComponent;
}
