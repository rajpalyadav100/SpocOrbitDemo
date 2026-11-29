import {
  CalendarCheck, ChartBarsUp, Cookie, Laptop, Layers, Mail, MapPin, Phone, RefreshCw, ShieldCheck, Share2,
  SlidersHorizontal,
} from '../../components/icons';
import { CONTACT_CONFIG } from '../contact/contactConfig';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import { resolveLegalDate } from './legalContent';
import type { ContactItem, LegalHeroContent, LegalQueriesContent, PolicySectionContent } from './legalContent';
import { PRIVACY_EMAIL, PRIVACY_EMAIL_HREF } from './privacyContent';

/**
 * FE-LEGAL-003: every word, icon and destination on the public Cookie Policy page (/cookie-policy), transcribed
 * verbatim from the approved story and reference. Legal copy changes only from an approved policy source
 * (see FE-LEGAL-003-NOTES.md).
 */

const env = import.meta.env;

/** Approved cookie policy version date (ISO, VITE_COOKIE_LAST_UPDATED). Changes only together with the policy text. */
const cookieDate = resolveLegalDate(env.VITE_COOKIE_LAST_UPDATED, '2026-11-19');
export const COOKIE_LAST_UPDATED_ISO = cookieDate.iso;
export const COOKIE_LAST_UPDATED_LABEL = cookieDate.label;

// ---------- Hero ----------
export const COOKIE_HERO: LegalHeroContent = {
  label: 'Legal',
  labelIcon: ShieldCheck,
  titleLead: 'Cookie',
  titleAccent: 'Policy',
  description:
    'Learn how SpocOrbit uses cookies and similar technologies to improve your experience, analyze performance and deliver a better service.',
};

/** §5 is rendered with the provider cards between its intro and closing paragraph. */
export const THIRD_PARTY_SECTION_ID = 'third-party-cookies';

// ---------- Policy sections (order = nav order) ----------
export const COOKIE_SECTIONS: readonly PolicySectionContent[] = [
  {
    id: 'overview',
    title: 'Overview',
    intro:
      'This Cookie Policy explains what cookies are, how SpocOrbit (a product of SpocDev Technologies) uses them and the choices you have to manage them.',
    icon: Cookie,
  },
  {
    id: 'what-are-cookies',
    title: 'What Are Cookies',
    intro:
      'Cookies are small text files stored on your device (computer, mobile or tablet) when you visit a website. They help the website remember your actions and preferences (such as login, language and settings) for a better and more personalized experience.',
    icon: Laptop,
  },
  {
    id: 'types-of-cookies',
    title: 'Types of Cookies We Use',
    intro: 'We use the following types of cookies on SpocOrbit:',
    bullets: [
      { lead: 'Essential Cookies:', text: 'Required for the platform to function (e.g., login, security, session).' },
      { lead: 'Performance Cookies:', text: 'Help us understand how users interact with the platform (e.g., page views, usage analytics).' },
      { lead: 'Functional Cookies:', text: 'Remember your preferences (e.g., language, region, settings).' },
      { lead: 'Marketing Cookies:', text: 'Used to deliver relevant content and marketing (e.g., ad performance, remarketing) where permitted.' },
    ],
    icon: Layers,
  },
  {
    id: 'how-we-use-cookies',
    title: 'How We Use Cookies',
    intro: 'We use cookies to:',
    bullets: [
      'Ensure the platform works securely and reliably.',
      'Analyze platform usage and improve performance.',
      'Remember your preferences and settings.',
      'Provide relevant content and marketing communications.',
    ],
    icon: ChartBarsUp,
  },
  {
    id: THIRD_PARTY_SECTION_ID,
    title: 'Third-Party Cookies',
    intro: 'We may also use cookies from trusted third-party services, such as:',
    afterText:
      'These third parties may collect information about your online activities across different websites in accordance with their own privacy and cookie policies.',
    icon: Share2,
  },
  {
    id: 'managing-preferences',
    title: 'Managing Your Cookie Preferences',
    intro: 'You can manage your cookie preferences in the following ways:',
    bullets: [
      'Use our cookie preference center to allow or deny non-essential cookies.',
      'Update your browser settings to block or delete cookies.',
      'Note that blocking certain cookies may affect the functionality of the platform.',
    ],
    icon: SlidersHorizontal,
  },
  {
    id: 'cookie-retention',
    title: 'Cookie Retention',
    intro:
      'The length of time we keep cookies on your device depends on the type of cookie. Session cookies are deleted when you close your browser, while persistent cookies may remain for a set period (e.g., up to 12 months) unless you delete them earlier.',
    icon: CalendarCheck,
  },
  {
    id: 'policy-changes',
    title: 'Changes to This Policy',
    intro:
      'We may update this Cookie Policy from time to time to reflect changes in technology, legal requirements or our practices. We will notify you of significant changes by posting the updated policy on this page with a new “Last updated” date.',
    icon: RefreshCw,
  },
  {
    id: 'contact-us',
    title: 'Contact Us',
    intro: 'If you have any questions about this Cookie Policy or our use of cookies, please contact us at:',
    icon: Mail,
    contact: true,
  },
];

export const COOKIE_SECTION_IDS: readonly string[] = COOKIE_SECTIONS.map((s) => s.id);

// ---------- §5 provider cards (informational only: no links, no status) ----------
export interface CookieProvider {
  name: string;
  logo: string;
}

const LOGO_DIR = '/marketing/integrations';
export const COOKIE_PROVIDERS: readonly CookieProvider[] = [
  { name: 'Google Analytics', logo: `${LOGO_DIR}/google-analytics.svg` },
  { name: 'Google Ads', logo: `${LOGO_DIR}/google-ads.svg` },
  { name: 'Meta Ads', logo: `${LOGO_DIR}/meta.svg` },
  { name: 'Microsoft Clarity', logo: `${LOGO_DIR}/microsoft-clarity.svg` },
];

// ---------- Contact row (section 9) ----------
export const COOKIE_CONTACT: ContactItem[] = [
  { kind: 'email', label: PRIVACY_EMAIL, href: PRIVACY_EMAIL_HREF, icon: Mail },
  { kind: 'phone', label: CONTACT_CONFIG.phone, href: CONTACT_CONFIG.phoneHref, icon: Phone },
  { kind: 'address', label: CONTACT_CONFIG.addressLines.join(' '), href: CONTACT_CONFIG.mapUrl, icon: MapPin, external: true },
];

// ---------- Your Choices card ----------
export const COOKIE_CHOICES: LegalQueriesContent & { cta: string } = {
  title: 'Your Choices',
  description:
    'You can control or disable cookies at any time through your browser settings or our cookie preference center.',
  cta: 'Manage Cookies',
};

// ---------- Final CTA ----------
export const COOKIE_CTA: FinalCtaContent = {
  title: 'Set Your Cookie Preferences',
  description: 'Control which cookies you allow and personalize your SpocOrbit experience.',
  cta: 'Manage Cookies',
};
