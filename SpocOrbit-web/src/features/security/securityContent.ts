import {
  CalendarCheck, CirclePlay, DatabaseBackup, Gauge, Layers, Lock, MonitorActivity, ServerStack, ShieldCheck,
  UploadCloud, UserShield, Zap,
} from '../../components/icons';
import type { IconComponent } from '../../components/icons';
import { CONTACT_PATH } from '../../components/publicNav';
import type { FeatureGridContent, FeatureHeroContent, FinalCtaContent } from '../marketing/marketingTypes';

/**
 * FE-SEC-001: every word, icon, destination and claim setting on the public Security & Trust page (/security),
 * transcribed from the approved (revised) reference. Claims that are not yet verified are gated here, never in layout code:
 * - compliance logos render official artwork only when an approved file is configured (`logo`); otherwise a neutral emblem;
 * - the uptime figure appears only when VITE_PUBLIC_UPTIME_SLA holds an approved, verified value.
 * See FE-SEC-001-NOTES.md for the claims awaiting product/legal sign-off.
 */

/** Approved, verified uptime target (e.g. "99.9%"). Empty = the fallback wording, never a guessed figure. */
export const UPTIME_SLA: string = (import.meta.env.VITE_PUBLIC_UPTIME_SLA ?? '').trim();

// ---------- Hero ----------
export const SECURITY_HERO: FeatureHeroContent = {
  label: 'Security & Trust',
  labelIcon: ShieldCheck,
  titleLines: ['Your Data is Safe with'],
  titleAccent: 'SpocOrbit',
  description: 'Enterprise-grade security, data privacy and reliability to keep your business and marketing data always protected.',
  primaryCta: 'Start Free Trial',
  secondaryCta: 'Watch Security Overview',
  secondaryIcon: CirclePlay,
  /** Approved security overview video (VITE_SECURITY_OVERVIEW_URL), opened in a new tab. Never invented; empty = the Contact page. */
  demoUrl: (import.meta.env.VITE_SECURITY_OVERVIEW_URL ?? '').trim(),
  secondaryFallback: CONTACT_PATH,
};

// ---------- Our Security Commitment (six cards, 3×2) ----------
export const SECURITY_COMMITMENT: FeatureGridContent = {
  titleLead: 'Our Security',
  titleAccent: 'Commitment',
  titleTail: '',
  subtitle: 'A secure, reliable and compliant platform you can trust for your SEO and marketing operations.',
  cards: [
    { title: 'Secure Access', description: 'SSO (OAuth 2.0), strong passwords and role-based access control (RBAC).', icon: Lock },
    { title: 'Data Encryption', description: 'Your data is protected with industry-standard encryption (SSL/TLS and at rest).', icon: Layers },
    { title: 'Account Protection', description: 'Multi-factor authentication (MFA) and configurable access policies.', icon: UserShield },
    { title: 'Automatic Backup', description: 'Regular, encrypted backups to ensure your data is always safe and recoverable.', icon: DatabaseBackup },
    { title: 'Threat Monitoring', description: 'Continuous monitoring, alerts and proactive protection against security threats.', icon: MonitorActivity },
    { title: 'Audit & Activity Logs', description: 'Complete audit trail of user actions, changes and system events for full transparency.', icon: CalendarCheck },
  ],
};

// ---------- Compliance & Standards ----------
export type ComplianceEmblem = 'iso' | 'soc' | 'gdpr' | 'shield';

export interface ComplianceItem {
  name: string;
  caption: string;
  emblem: ComplianceEmblem;
  /**
   * Path of the approved official logo (e.g. '/brand/compliance/iso-27001.svg'), set only once brand/legal supply the
   * artwork and authorize the claim. Empty = a neutral emblem in the reference colours (never an official mark).
   */
  logo: string;
}

export const COMPLIANCE = {
  titleLead: 'Compliance &',
  titleAccent: 'Standards',
  description: 'We follow industry best practices and global standards to keep your data secure and compliant.',
  items: [
    { name: 'ISO 27001', caption: '(Security Management)', emblem: 'iso', logo: '' },
    { name: 'SOC 2', caption: '(Security & Availability)', emblem: 'soc', logo: '' },
    { name: 'GDPR', caption: '(Data Protection)', emblem: 'gdpr', logo: '' },
    { name: 'Privacy First', caption: '(Our Commitment)', emblem: 'shield', logo: '' },
  ] as ComplianceItem[],
};

// ---------- Data Privacy & Protection ----------
export const PRIVACY = {
  titleLead: 'Data Privacy &',
  titleAccent: 'Protection',
  benefits: [
    'We collect only the data needed to run and improve the platform.',
    'Your data is never sold or shared with third parties.',
    'You stay in control of your data with export and deletion options.',
    'We follow global data protection and privacy regulations (e.g., GDPR).',
  ],
};

// ---------- Uptime & Reliability (four cards) ----------
export interface ReliabilityItem {
  icon: IconComponent;
  /** Large line: a figure (uptime card) or a title. */
  value: string;
  label: string;
  /** True for the uptime figure card (larger value, filled icon). */
  metric?: boolean;
}

export const RELIABILITY = {
  titleLead: 'Uptime &',
  titleAccent: 'Reliability',
  subtitle: 'A highly available and resilient platform to keep your marketing operations running smoothly.',
  items: [
    { icon: Zap, value: UPTIME_SLA || 'High Uptime', label: 'Platform Uptime (Target)', metric: true },
    { icon: ServerStack, value: 'High Availability', label: 'Redundant and fault-tolerant infrastructure' },
    { icon: UploadCloud, value: 'Disaster Recovery', label: 'Quick recovery with regular backups' },
    { icon: Gauge, value: 'Scalable & Reliable', label: 'Built to grow with your business' },
  ] as ReliabilityItem[],
};

// ---------- Final CTA ----------
export const SECURITY_CTA: FinalCtaContent = {
  title: 'Experience a Secure & Trusted Platform',
  description: 'Join SpocOrbit today and grow your business with complete peace of mind.',
  cta: 'Start Free Trial',
};
