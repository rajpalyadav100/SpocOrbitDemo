import { Layers, Rocket, Target, type IconComponent } from '../../components/icons';
import { FEATURES_PATH, HELP_PATH } from '../../components/publicNav';
import type { AccountStatus } from '../../types';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import type { HelpPanelContent } from './ForgotHelpPanel';

// AUTH-002: approved copy for the Email Verification Success page (30_SpocOrbit Account Verified Success Page.png).

export const EMAIL_VERIFIED_PATH = '/email-verified';

export const VERIFIED_HERO = {
  titleLead: 'Your Email is ',
  titleAccent: 'Verified!',
  lines: ['Great! Your email has been successfully verified.', 'Your SpocOrbit account is now active.'],
  dashboard: 'Go to Dashboard',
  loading: 'Loading your account…',
  retry: 'Try again',
  /** Shown instead of the success copy when the backend reports an account that is not active (State 7). */
  restrictedLines: ['Your email has been verified.', 'Your account is not active yet. Please contact our support team.'],
};

/** Cropped from the approved reference; replace the file (same path and size) when the source asset is supplied. */
export const VERIFIED_IMAGE = {
  src: '/marketing/auth/email-verified-hero.webp',
  alt: 'SpocOrbit robot giving a thumbs-up at a laptop beside a browser window showing a green verification check',
  width: 752,
  height: 346,
};

export const VERIFIED_DETAILS = {
  label: 'Verification details',
  email: 'Verified Email',
  status: 'Account Status',
  verifiedOn: 'Verified On',
  notAvailable: 'Not available',
};

/** Labels for the backend account status. Only `active` is shown as Active. */
export const ACCOUNT_STATUS_LABELS: Record<AccountStatus, string> = {
  active: 'Active',
  pendingVerification: 'Pending verification',
  suspended: 'Suspended',
  disabled: 'Disabled',
};

export interface NextStepCard {
  title: string;
  description: string;
  cta: string;
  to: string;
  icon: IconComponent;
}

export const VERIFIED_NEXT = {
  title: 'What’s Next?',
  description: 'Set up your account and start getting value from SpocOrbit.',
  cards: [
    {
      title: 'Complete Your Profile',
      description: 'Add your business details, logo and preferences.',
      cta: 'Set Up Profile',
      to: '/settings/profile',
      icon: Rocket,
    },
    {
      title: 'Explore Features',
      description: 'Discover powerful SEO, AI and growth tools.',
      cta: 'View Features',
      to: FEATURES_PATH,
      icon: Layers,
    },
    {
      title: 'Create Your First Project',
      description: 'Add a website and run your first audit.',
      cta: 'Create Project',
      to: '/websites',
      icon: Target,
    },
  ] satisfies NextStepCard[],
};

export const VERIFIED_HELP: HelpPanelContent = {
  title: 'Need Help Getting Started?',
  description: 'Check our getting started guide or reach out to our support team.',
  cta: 'Contact Support',
};

export const VERIFIED_GUIDE = { label: 'Getting Started Guide', to: `${HELP_PATH}?topic=getting-started` };

export const VERIFIED_CTA: FinalCtaContent = {
  title: 'Unlock the Full Power of SpocOrbit',
  description: 'Turn insights into growth with our all-in-one platform.',
  cta: 'Start Free Trial',
};
