import {
  Clock, CreditCard, DatabaseLock, Handshake, Laptop, Layers, Mail, MapPin, Phone, Power, RefreshCw, Scale, ShieldCheck,
  TriangleAlert, UserShield,
} from '../../components/icons';
import { PRICING_PATH, PRIVACY_PATH } from '../../components/publicNav';
import { CONTACT_CONFIG } from '../contact/contactConfig';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import { mailtoFor, resolveEmail, resolveLegalDate } from './legalContent';
import type { ContactItem, LegalHeroContent, LegalQueriesContent, PolicySectionContent } from './legalContent';

/**
 * FE-LEGAL-002: every word, icon and destination on the public Terms & Conditions page (/terms), transcribed verbatim
 * from the approved story and reference. Legal copy changes only from an approved terms document (see FE-LEGAL-002-NOTES.md).
 */

const env = import.meta.env;

/** "Questions About These Terms?" mailbox (VITE_TERMS_SUPPORT_EMAIL); unset or empty = the approved address. */
export const TERMS_SUPPORT_EMAIL: string = resolveEmail(env.VITE_TERMS_SUPPORT_EMAIL, 'support@spocdev.com');
export const TERMS_SUPPORT_EMAIL_HREF = mailtoFor(TERMS_SUPPORT_EMAIL);

/** Section 13 legal mailbox (VITE_LEGAL_EMAIL); unset or empty = the approved address. */
export const LEGAL_EMAIL: string = resolveEmail(env.VITE_LEGAL_EMAIL, 'legal@spocdev.com');
export const LEGAL_EMAIL_HREF = mailtoFor(LEGAL_EMAIL);

/** Approved terms version date (ISO, VITE_TERMS_LAST_UPDATED). Changes only together with the terms text. */
const termsDate = resolveLegalDate(env.VITE_TERMS_LAST_UPDATED, '2026-11-19');
export const TERMS_LAST_UPDATED_ISO = termsDate.iso;
export const TERMS_LAST_UPDATED_LABEL = termsDate.label;

// ---------- Hero ----------
export const TERMS_HERO: LegalHeroContent = {
  label: 'Legal',
  labelIcon: ShieldCheck,
  titleLead: 'Terms &',
  titleAccent: 'Conditions',
  description:
    'Please read these Terms & Conditions carefully before using SpocOrbit. By accessing or using our platform, you agree to be bound by these terms.',
};

// ---------- Terms sections (order = nav order) ----------
export const TERMS_SECTIONS: readonly PolicySectionContent[] = [
  {
    id: 'acceptance-of-terms',
    title: 'Acceptance of Terms',
    intro:
      'By accessing or using SpocOrbit (a product of SpocDev Technologies), you agree to these Terms & Conditions and our Privacy Policy. If you do not agree, please do not use the platform.',
    icon: Handshake,
    links: [{ text: 'Privacy Policy', to: PRIVACY_PATH }],
  },
  {
    id: 'use-of-the-platform',
    title: 'Use of the Platform',
    intro:
      'You may use SpocOrbit only for lawful business purposes, in accordance with these terms, applicable laws and any usage guidelines provided by us.',
    icon: Laptop,
  },
  {
    id: 'account-security',
    title: 'Account & Security',
    intro:
      'You are responsible for maintaining the confidentiality of your account credentials and for all activities that occur under your account. You must notify us immediately of any unauthorized use.',
    icon: UserShield,
  },
  {
    id: 'subscription-payments',
    title: 'Subscription & Payments',
    intro:
      'SpocOrbit is offered on a subscription basis. Plan features, pricing, billing cycle, taxes and refunds (if applicable) are described on our Pricing page and may be updated from time to time.',
    icon: CreditCard,
    links: [{ text: 'Pricing page', to: PRICING_PATH }],
  },
  {
    id: 'acceptable-use',
    title: 'Acceptable Use',
    intro:
      'You agree not to misuse the platform, including (but not limited to) attempting to gain unauthorized access, disrupting the service, using it for unlawful activities, or reverse engineering the platform.',
    icon: ShieldCheck,
  },
  {
    id: 'intellectual-property',
    title: 'Intellectual Property',
    intro:
      'All content, software, features, designs, trademarks and materials on SpocOrbit are the intellectual property of SpocDev Technologies or its licensors. You may not copy, modify or distribute them without prior written permission.',
    icon: Layers,
  },
  {
    id: 'data-privacy',
    title: 'Data & Privacy',
    intro:
      'Your use of the platform is also governed by our Privacy Policy, which explains how we collect, use and protect your data.',
    icon: DatabaseLock,
    links: [{ text: 'Privacy Policy', to: PRIVACY_PATH }],
  },
  {
    id: 'service-availability',
    title: 'Service Availability',
    intro:
      'We aim to provide a reliable and secure service, but we do not guarantee uninterrupted or error-free availability. We may modify, suspend or discontinue the platform or any feature at any time, with or without prior notice.',
    icon: Clock,
  },
  {
    id: 'limitation-of-liability',
    title: 'Limitation of Liability',
    intro:
      'To the maximum extent permitted by law, SpocDev Technologies shall not be liable for any indirect, incidental, special, consequential or punitive damages arising from your use of the platform.',
    icon: TriangleAlert,
  },
  {
    id: 'termination',
    title: 'Termination',
    intro:
      'We may suspend or terminate your account or access to the platform if you violate these terms, fail to make payments, or engage in any activity that may harm the platform or other users.',
    icon: Power,
  },
  {
    id: 'changes-to-terms',
    title: 'Changes to Terms',
    intro:
      'We may update these Terms & Conditions from time to time. We will notify you of significant changes by posting the revised terms on this page with a new “Last updated” date.',
    icon: RefreshCw,
  },
  {
    id: 'governing-law',
    title: 'Governing Law',
    intro:
      'These terms shall be governed by and construed in accordance with the laws of India. Any disputes shall be subject to the exclusive jurisdiction of the courts in New Delhi, India.',
    icon: Scale,
  },
  {
    id: 'contact-us',
    title: 'Contact Us',
    intro: 'If you have any questions about these Terms & Conditions, please contact us:',
    icon: Mail,
    contact: true,
  },
];

export const TERMS_SECTION_IDS: readonly string[] = TERMS_SECTIONS.map((s) => s.id);

// ---------- Contact row (section 13) ----------
export const TERMS_CONTACT: readonly ContactItem[] = [
  { kind: 'email', label: LEGAL_EMAIL, href: LEGAL_EMAIL_HREF, icon: Mail },
  { kind: 'phone', label: CONTACT_CONFIG.phone, href: CONTACT_CONFIG.phoneHref, icon: Phone },
  { kind: 'address', label: CONTACT_CONFIG.addressLines.join(' '), href: CONTACT_CONFIG.mapUrl, icon: MapPin, external: true },
];

// ---------- Questions About These Terms? card ----------
export const TERMS_QUERIES: LegalQueriesContent = {
  title: 'Questions About These Terms?',
  description: 'If you have any questions about these Terms & Conditions, please contact our support team.',
};

// ---------- Final CTA ----------
export const TERMS_CTA: FinalCtaContent = {
  title: 'Use SpocOrbit with Confidence',
  description: 'Transparent terms, fair usage and a secure platform for your business growth.',
  cta: 'Start Free Trial',
};
