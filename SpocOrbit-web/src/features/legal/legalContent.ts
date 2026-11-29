import type { IconComponent } from '../../components/icons';

/**
 * FE-LEGAL-001 / FE-LEGAL-002: content shapes and helpers shared by the public legal pages (Privacy Policy, Terms &
 * Conditions). Each page keeps its own approved copy in its *Content.ts module.
 */

/** A phrase inside a section's text that links to an existing route (the visible text never changes). */
export interface PolicyLink {
  text: string;
  to: string;
}

/** FE-LEGAL-003: a ticked bullet with a bold lead label ("Essential Cookies:" + text). */
export interface PolicyBullet {
  lead: string;
  text: string;
}

export interface PolicySectionContent {
  id: string;
  title: string;
  intro: string;
  bullets?: (string | PolicyBullet)[];
  /** FE-LEGAL-003: paragraph after the bullets / custom content (e.g. Cookie Policy §5 below the provider cards). */
  afterText?: string;
  icon: IconComponent;
  /** Renders the page's email / phone / address row under the text. */
  contact?: boolean;
  /** FE-LEGAL-002: phrases of `intro` rendered as router links. */
  links?: PolicyLink[];
  /** FE-LEGAL-004: phrases of the plain-string `bullets` rendered as router links (wording unchanged). */
  bulletLinks?: PolicyLink[];
}

export interface ContactItem {
  kind: 'email' | 'phone' | 'address';
  label: string;
  /** Empty = plain text (no fake link). */
  href: string;
  icon: IconComponent;
  external?: boolean;
}

export interface LegalHeroContent {
  label: string;
  labelIcon: IconComponent;
  titleLead: string;
  titleAccent: string;
  description: string;
}

export interface LegalQueriesContent {
  title: string;
  description: string;
}

/** Configured mailbox, or the approved default when unset or empty. */
export const resolveEmail = (configured: string | undefined, approved: string): string => (configured || approved).trim();
export const mailtoFor = (email: string): string => (email ? `mailto:${email}` : '');

const isIsoDate = (v: string): boolean => /^\d{4}-\d{2}-\d{2}$/.test(v) && !Number.isNaN(Date.parse(`${v}T00:00:00Z`));

/**
 * Approved document version date: the configured ISO date when valid, otherwise the approved one. The label is
 * "Nov 19, 2026", formatted in UTC so the day never shifts with the viewer's time zone.
 */
export function resolveLegalDate(configured: string | undefined, approvedIso: string): { iso: string; label: string } {
  const value = (configured ?? '').trim();
  const iso = isIsoDate(value) ? value : approvedIso;
  const label = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' })
    .format(new Date(`${iso}T00:00:00Z`));
  return { iso, label };
}
