import { ChartBarsUp, CreditCard, Gift, Headset, Rocket, ShieldCheck, Zap } from '../../components/icons';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import type { LoginFeature } from './loginContent';

/** FE-REG-001: copy for the /register page, exactly as in the approved reference (26_SpocOrbit SaaS Signup Journey.png). */

export const REGISTER_HEADING = {
  chip: 'Create Account',
  title: 'Sign Up',
  accent: 'Free',
  description: 'Get started with SpocOrbit and grow your business with SEO, AI and marketing tools.',
};

/** Approved helper copy; the full rule set is `PASSWORD_RULES` (passwordPolicy.ts). */
export const REGISTER_PASSWORD_HELP = 'Use at least 8 characters with a mix of letters, numbers and symbols.';

/**
 * FE-REG-001 Q3: field limits. The API has no RegisterRequest validator or column limits yet (see FE-REG-001-NOTES.md);
 * these are the agreed values the backend validator must use.
 */
export const REGISTER_LIMITS = { fullName: 100, email: 254, company: 100 } as const;

/**
 * FE-REG-001 Q1: Company / Organization is optional in the design, but the API requires `OrganizationName`
 * (it names the workspace the account owns). When left empty, the workspace is named after the person.
 */
export function workspaceNameFor(fullName: string, company: string): string {
  if (company) return company;
  return `${fullName}'s Workspace`.slice(0, REGISTER_LIMITS.company);
}

export const REGISTER_SHOWCASE: { title: string; accent: string; cards: LoginFeature[] } = {
  title: 'Start Your Growth Journey with',
  accent: 'SpocOrbit',
  cards: [
    { title: 'All-in-One Platform', description: 'SEO, marketing, AI and growth tools in one place.', icon: Zap },
    { title: 'Actionable Insights', description: 'Find issues, get recommendations and track results.', icon: ChartBarsUp },
    { title: 'Secure & Reliable', description: 'Your data is safe with enterprise-grade security.', icon: ShieldCheck },
    { title: 'Quick & Easy Setup', description: 'Create your account and start in minutes.', icon: Rocket },
  ],
};

export const REGISTER_BENEFITS: LoginFeature[] = [
  { title: 'Free Trial', description: 'Explore all features with no credit card required.', icon: Gift },
  { title: 'Flexible Plans', description: 'Upgrade anytime as your business grows.', icon: CreditCard },
  { title: 'Dedicated Support', description: 'Get help from our expert team whenever you need it.', icon: Headset },
];

export const REGISTER_CTA: FinalCtaContent = {
  title: 'Ready to Grow with SpocOrbit?',
  description: 'Create your free account and unlock the power of AI for marketing.',
  cta: 'Start Free Trial',
};
