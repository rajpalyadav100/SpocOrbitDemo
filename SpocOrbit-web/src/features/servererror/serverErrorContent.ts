import type { IconComponent } from '../../components/icons';
import { BookOpen, Headset, House, RefreshCw } from '../../components/icons';
import { CONTACT_PATH, HELP_PATH } from '../../components/publicNav';
import type { FinalCtaContent } from '../marketing/marketingTypes';

/** FE-500-001: copy and destinations for the branded 500 page. Every route comes from publicNav.ts (no new destinations). */

export const SERVER_ERROR_HERO = {
  title: 'Server Error',
  description: 'Oops! Something went wrong on our end.',
  /** Two lines, as in the reference. */
  support: ['We’re working to fix the issue as quickly as possible.', 'Please try again in a few minutes.'],
  /** Cropped from the approved reference (FE-500-001-NOTES.md); replace with the designer's source at the same path. */
  illustration: { src: '/marketing/servererror/server-error-hero.webp', width: 760, height: 364 },
};

/** A card either links to a route or runs the page's retry action. */
export interface ServerErrorCard {
  title: string;
  description: string;
  icon: IconComponent;
  to?: string;
  retry?: true;
}

/** Fixed order of the reference. */
export const SERVER_ERROR_CARDS: ServerErrorCard[] = [
  { title: 'Go to Home', description: 'Return to the homepage of SpocOrbit.', icon: House, to: '/' },
  { title: 'Try Again', description: 'Reload this page to see if the issue is resolved.', icon: RefreshCw, retry: true },
  { title: 'Help Center', description: 'Find guides, tutorials and FAQs.', icon: BookOpen, to: HELP_PATH },
  { title: 'Contact Support', description: 'If the problem persists, our team is here to help.', icon: Headset, to: CONTACT_PATH },
];

export const SERVER_ERROR_ACTIONS = {
  retry: 'Try Again',
  retrying: 'Retrying…',
  support: 'Contact Support',
  supportTo: CONTACT_PATH,
  /** Generic on purpose: never echo server or exception text (FE-500-001 §9–10). */
  retryFailed: 'We’re still having trouble. Please try again in a few minutes.',
};

export const SERVER_ERROR_CTA: FinalCtaContent = {
  title: 'Keep Growing with SpocOrbit',
  description: 'Explore our SEO, marketing and AI growth tools.',
  cta: 'Start Free Trial',
};

/** `?from=` on /server-error: only a same-origin app path ("/x", not "//host" or "http…") is accepted, so it can't open-redirect. */
export function safeReturnPath(from: string | null): string | null {
  if (!from || !from.startsWith('/') || from.startsWith('//') || from.startsWith('/\\')) return null;
  return from;
}
