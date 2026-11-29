import { ChartBarsUp, Layers, ShieldCheck, Users, Zap, type IconComponent } from '../../components/icons';
import type { SocialProvider } from '../../components/SocialButtons';
import type { FinalCtaContent } from '../marketing/marketingTypes';

/** FE-LOGIN-001: copy for the /login page, exactly as in the approved reference. */

export const LOGIN_HEADING = {
  title: 'Welcome',
  accent: 'Back',
  description: 'Sign in to your SpocOrbit account to continue growing your business.',
};

export interface LoginFeature {
  title: string;
  description: string;
  icon: IconComponent;
}

export const LOGIN_SHOWCASE: { title: string; accent: string; cards: LoginFeature[] } = {
  title: 'Now Manage, Optimize & Grow Your Marketing in',
  accent: 'One Place',
  cards: [
    { title: 'Audit & Optimize', description: 'Find and fix SEO, performance and accessibility issues.', icon: Zap },
    { title: 'Track & Improve', description: 'Monitor rankings, traffic and growth over time.', icon: ChartBarsUp },
    { title: 'Grow with AI', description: 'Use AI-powered insights and recommendations.', icon: Layers },
  ],
};

export const LOGIN_TRUST: LoginFeature[] = [
  { title: 'Secure & Private', description: 'Your data is always protected.', icon: ShieldCheck },
  { title: 'Fast & Reliable', description: 'Built for performance and scale.', icon: Zap },
  { title: 'Trusted by Businesses', description: 'Marketers, agencies and growing teams trust SpocOrbit.', icon: Users },
];

export const LOGIN_CTA: FinalCtaContent = {
  title: 'New to SpocOrbit?',
  description: 'Create your free account and start growing today.',
  cta: 'Start Free Trial',
};

/** Design order of the social buttons. */
const LOGIN_PROVIDER_ORDER: SocialProvider[] = ['google', 'microsoft', 'github'];

/**
 * FE-LOGIN-001: providers configured on the API. `VITE_AUTH_PROVIDERS` (comma-separated, e.g. "google,github")
 * hides the others; unset or empty shows all three. There is no API endpoint that lists configured providers yet.
 */
export function configuredProviders(raw: string | undefined = import.meta.env.VITE_AUTH_PROVIDERS): SocialProvider[] {
  if (!raw || !raw.trim()) return LOGIN_PROVIDER_ORDER;
  const wanted = raw.split(',').map((p) => p.trim().toLowerCase());
  return LOGIN_PROVIDER_ORDER.filter((p) => wanted.includes(p));
}
