import {
  Cookie, Database, DatabaseClock, Info, Mail, MapPin, Pencil, Phone, Puzzle, Settings, ShieldCheck, UserCog, UserShare,
} from '../../components/icons';
import { CONTACT_CONFIG } from '../contact/contactConfig';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import { mailtoFor, resolveEmail, resolveLegalDate } from './legalContent';
import type { ContactItem, LegalHeroContent, LegalQueriesContent, PolicySectionContent } from './legalContent';

/**
 * FE-LEGAL-001: every word, icon and destination on the public Privacy Policy page (/privacy-policy), transcribed
 * verbatim from the approved reference. Legal copy changes only from an approved policy source (see FE-LEGAL-001-NOTES.md).
 */

const env = import.meta.env;

/** Privacy team mailbox (VITE_PRIVACY_EMAIL); unset or empty = the approved address from the reference. */
export const PRIVACY_EMAIL: string = resolveEmail(env.VITE_PRIVACY_EMAIL, 'privacy@spocdev.com');
export const PRIVACY_EMAIL_HREF = mailtoFor(PRIVACY_EMAIL);

/** Approved policy version date (ISO, VITE_PRIVACY_LAST_UPDATED). Changes only together with the policy text. */
const privacyDate = resolveLegalDate(env.VITE_PRIVACY_LAST_UPDATED, '2026-11-19');
export const PRIVACY_LAST_UPDATED_ISO = privacyDate.iso;
export const PRIVACY_LAST_UPDATED_LABEL = privacyDate.label;

// ---------- Hero ----------
export const PRIVACY_HERO: LegalHeroContent = {
  label: 'Legal',
  labelIcon: ShieldCheck,
  titleLead: 'Privacy',
  titleAccent: 'Policy',
  description:
    'We value your privacy. This Privacy Policy explains how SpocOrbit collects, uses, protects and shares your information when you use our website and platform.',
};

// ---------- Policy sections (order = nav order) ----------
export const PRIVACY_SECTIONS: readonly PolicySectionContent[] = [
  {
    id: 'overview',
    title: 'Overview',
    intro:
      'This Privacy Policy applies to SpocOrbit (a product of SpocDev Technologies) and explains how we collect, use, protect and share your information when you access our website, platform and related services.',
    icon: Info,
  },
  {
    id: 'information-we-collect',
    title: 'Information We Collect',
    intro: 'We may collect the following types of information:',
    // Reference shows these four without a trailing period (unlike sections 3, 4 and 7).
    bullets: [
      'Account information (name, email, phone, organization, etc.)',
      'Usage information (features used, activity logs, performance data)',
      'Website data (IP address, browser type, device, referring pages)',
      'Marketing information (preferences, subscriptions, and communications)',
    ],
    icon: Database,
  },
  {
    id: 'how-we-use',
    title: 'How We Use Your Information',
    intro: 'We use your information to:',
    bullets: [
      'Provide, operate and improve the SpocOrbit platform and services.',
      'Personalize your experience and deliver relevant recommendations.',
      'Communicate with you (product updates, support, and marketing, where permitted).',
      'Ensure security, prevent misuse and meet legal obligations.',
    ],
    icon: Settings,
  },
  {
    id: 'how-we-share',
    title: 'How We Share Information',
    intro: 'We do not sell your personal information. We may share your information only:',
    bullets: [
      'With trusted service providers (e.g., cloud hosting, analytics, email, payment).',
      'To comply with legal, regulatory or government requests.',
      'To protect our rights, security and the safety of our users.',
    ],
    icon: UserShare,
  },
  {
    id: 'data-security',
    title: 'Data Security',
    intro:
      'We use industry-standard security measures, including encryption, access controls and regular monitoring, to protect your data from unauthorized access, loss or misuse.',
    icon: ShieldCheck,
  },
  {
    id: 'data-retention',
    title: 'Data Retention',
    intro:
      'We keep your information only as long as needed to provide our services, comply with legal requirements, resolve disputes and enforce our agreements.',
    icon: DatabaseClock,
  },
  {
    id: 'your-rights',
    title: 'Your Rights & Choices',
    intro: 'Depending on your location, you may have the right to:',
    bullets: [
      'Access, update or correct your personal information.',
      'Request deletion of your data.',
      'Opt out of marketing communications.',
      'Manage your cookie preferences.',
    ],
    icon: UserCog,
  },
  {
    id: 'cookies-tracking',
    title: 'Cookies & Tracking',
    intro:
      'We use cookies and similar technologies to enhance your experience, analyze usage and improve our services. You can control or disable cookies through your browser settings.',
    icon: Cookie,
  },
  {
    id: 'third-party-services',
    title: 'Third-Party Services',
    intro:
      'Our platform may integrate with third-party services (e.g., Google, Microsoft, Meta, etc.). Their use is subject to their own privacy policies, and we are not responsible for their practices.',
    icon: Puzzle,
  },
  {
    id: 'policy-changes',
    title: 'Changes to This Policy',
    intro:
      'We may update this Privacy Policy from time to time. We will notify you of significant changes by posting the updated policy on this page with a new “Last updated” date.',
    icon: Pencil,
  },
  {
    id: 'contact-us',
    title: 'Contact Us',
    intro: 'If you have any questions about this Privacy Policy or our data practices, please contact us at:',
    icon: Mail,
    contact: true,
  },
];

export const PRIVACY_SECTION_IDS: readonly string[] = PRIVACY_SECTIONS.map((s) => s.id);

// ---------- Contact row (section 11) ----------
export const PRIVACY_CONTACT: ContactItem[] = [
  { kind: 'email', label: PRIVACY_EMAIL, href: PRIVACY_EMAIL_HREF, icon: Mail },
  { kind: 'phone', label: CONTACT_CONFIG.phone, href: CONTACT_CONFIG.phoneHref, icon: Phone },
  { kind: 'address', label: CONTACT_CONFIG.addressLines.join(' '), href: CONTACT_CONFIG.mapUrl, icon: MapPin, external: true },
];

// ---------- Privacy Queries card ----------
export const PRIVACY_QUERIES: LegalQueriesContent = {
  title: 'Privacy Queries?',
  description:
    'If you have any questions about this Privacy Policy or how we handle your data, please contact our privacy team.',
};

// ---------- Final CTA ----------
export const PRIVACY_CTA: FinalCtaContent = {
  title: 'Your Privacy Matters',
  description: 'Experience a secure, transparent and privacy-focused platform with SpocOrbit.',
  cta: 'Start Free Trial',
};
