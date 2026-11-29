import {
  ArrowLeftRight, Ban, CalendarCheck, Clock, FileText, Gift, Info, Mail, MapPin, Phone, ShieldCheck,
} from '../../components/icons';
import { PRICING_PATH } from '../../components/publicNav';
import { CONTACT_CONFIG } from '../contact/contactConfig';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import { mailtoFor, resolveEmail, resolveLegalDate } from './legalContent';
import type { ContactItem, LegalHeroContent, LegalQueriesContent, PolicyLink, PolicySectionContent } from './legalContent';
import type { PolicyStep } from './NumberedSteps';

/**
 * FE-LEGAL-004: every word, icon and destination on the public Refund Policy page (/refund-policy), transcribed
 * verbatim from the approved story and reference. Legal copy changes only from an approved policy source
 * (see FE-LEGAL-004-NOTES.md). No refund submission, billing or cancellation logic lives here — only links to the
 * existing support and subscription-management routes.
 */

const env = import.meta.env;

/** Refund support mailbox (VITE_REFUND_SUPPORT_EMAIL); unset or empty = the approved address from the reference. */
export const REFUND_SUPPORT_EMAIL: string = resolveEmail(env.VITE_REFUND_SUPPORT_EMAIL, 'support@spocdev.com');
export const REFUND_SUPPORT_EMAIL_HREF = mailtoFor(REFUND_SUPPORT_EMAIL);

/** Approved refund policy version date (ISO, VITE_REFUND_LAST_UPDATED). Changes only together with the policy text. */
const refundDate = resolveLegalDate(env.VITE_REFUND_LAST_UPDATED, '2026-11-19');
export const REFUND_LAST_UPDATED_ISO = refundDate.iso;
export const REFUND_LAST_UPDATED_LABEL = refundDate.label;

/** Existing subscription-management page (protected; signed-out visitors go through login and come back). */
export const BILLING_PATH = '/billing';

// ---------- Hero ----------
export const REFUND_HERO: LegalHeroContent = {
  label: 'Legal',
  labelIcon: ShieldCheck,
  titleLead: 'Refund',
  titleAccent: 'Policy',
  description: 'Learn about our refund eligibility, process and timelines for SpocOrbit subscriptions.',
};

export const REFUND_PROCESS_SECTION_ID = 'refund-request-process';
export const SUBSCRIPTION_CHANGES_SECTION_ID = 'subscription-changes';

// ---------- Policy sections (order = nav order) ----------
export const REFUND_SECTIONS: readonly PolicySectionContent[] = [
  {
    id: 'overview',
    title: 'Overview',
    intro:
      'This Refund Policy explains the conditions under which you can request a refund for SpocOrbit (a product of SpocDev Technologies) subscription plans, and how the refund process works.',
    icon: Info,
  },
  {
    id: 'refund-eligibility',
    title: 'Refund Eligibility',
    intro: 'You may be eligible for a refund in the following cases:',
    bullets: [
      'If you are a new customer and request a refund within 7 days of the initial paid subscription.',
      'If you were charged due to a technical error or duplicate payment.',
      'If the platform is not able to provide the core services as described in the plan.',
    ],
    icon: CalendarCheck,
  },
  {
    id: REFUND_PROCESS_SECTION_ID,
    title: 'Refund Request Process',
    intro: 'To request a refund, please follow these steps:',
    icon: FileText,
  },
  {
    id: 'refund-timelines',
    title: 'Refund Timelines',
    intro: 'Once your refund request is approved:',
    bullets: [
      'Refunds are typically processed within 5–7 business days.',
      'The time for the amount to reflect in your account may vary depending on your payment method or bank (usually 3–10 business days).',
    ],
    icon: Clock,
  },
  {
    id: 'non-refundable-cases',
    title: 'Non-Refundable Cases',
    intro: 'Refunds will not be provided in the following cases:',
    bullets: [
      'Requests made after the eligible refund period (e.g., after 7 days of purchase).',
      'Partial usage of the subscription and request for a prorated refund.',
      'Change of mind or no longer needing the service.',
      'Violations of our Terms & Conditions or Acceptable Use Policy.',
    ],
    icon: Ban,
  },
  {
    id: 'trial-plans',
    title: 'Trial Plans',
    intro:
      'SpocOrbit offers a free trial so you can explore and evaluate the platform. Since the trial is free, no refunds are applicable for trial plans.',
    icon: Gift,
  },
  {
    id: SUBSCRIPTION_CHANGES_SECTION_ID,
    title: 'Subscription Changes',
    intro: 'Instead of a refund, you can also:',
    bullets: [
      'Upgrade or downgrade your plan at any time (prorated charges may apply).',
      'Cancel your subscription to stop future renewals.',
      'Get credit (at our discretion) for a specific issue instead of a refund.',
    ],
    icon: ArrowLeftRight,
  },
  {
    id: 'contact-us',
    title: 'Contact Us',
    intro: 'If you have any questions about this Refund Policy or want to request a refund, please contact us at:',
    icon: Mail,
    contact: true,
  },
];

export const REFUND_SECTION_IDS: readonly string[] = REFUND_SECTIONS.map((s) => s.id);

/**
 * §7 links to the existing flows: plan changes go to Pricing for visitors and to Billing (upgrade/downgrade) when signed
 * in; cancellation is managed on Billing. The credit bullet has no link (credit is discretionary, never promised).
 */
export const subscriptionChangeLinks = (signedIn: boolean): PolicyLink[] => [
  { text: 'Upgrade or downgrade your plan', to: signedIn ? BILLING_PATH : PRICING_PATH },
  { text: 'Cancel your subscription', to: BILLING_PATH },
];

// ---------- §3 numbered steps ----------
export const REFUND_STEPS: readonly PolicyStep[] = [
  {
    text: `Contact our support team at ${REFUND_SUPPORT_EMAIL} with your account details (registered email, plan, and payment reference).`,
    emphasis: { text: REFUND_SUPPORT_EMAIL, href: REFUND_SUPPORT_EMAIL_HREF },
  },
  { text: 'Our team will review your request and may ask for additional information if needed.' },
  { text: 'You will receive a confirmation email with the refund decision and next steps.' },
];

// ---------- Contact row (section 8) ----------
export const REFUND_CONTACT: readonly ContactItem[] = [
  { kind: 'email', label: REFUND_SUPPORT_EMAIL, href: REFUND_SUPPORT_EMAIL_HREF, icon: Mail },
  { kind: 'phone', label: CONTACT_CONFIG.phone, href: CONTACT_CONFIG.phoneHref, icon: Phone },
  { kind: 'address', label: CONTACT_CONFIG.addressLines.join(' '), href: CONTACT_CONFIG.mapUrl, icon: MapPin, external: true },
];

// ---------- Need Help? card ----------
export const REFUND_QUERIES: LegalQueriesContent = {
  title: 'Need Help?',
  description: 'Have a question about refunds? Our support team is here to help.',
};

// ---------- Final CTA ----------
export const REFUND_CTA: FinalCtaContent = {
  title: 'Have a Refund-Related Question?',
  description: 'Our support team is ready to assist you with your request.',
  cta: 'Contact Support',
};
