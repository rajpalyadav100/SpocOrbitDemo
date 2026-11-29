import { Mail, Rocket, User } from '../../components/icons';
import type { FinalCtaContent, HowItWorksContent } from '../marketing/marketingTypes';
import type { HelpPanelContent } from './ForgotHelpPanel';

// AUTH-002: approved copy for the public Verify Your Email page (29_SpocOrbit Email Verification Dashboard.png).

export const VERIFY_HERO = {
  titleLead: 'Verify Your ',
  titleAccent: 'Email',
  description: 'We’ve sent a verification link to your email address.',
};

export const VERIFY_CARD = {
  title: 'Check Your Inbox',
  sentTo: 'We’ve sent a verification link to',
  sentToUnknown: 'We’ve sent a verification link to the email address you registered with.',
  emailLabel: 'Registered email',
  instructions: 'Click the link in the email to verify your account and get started with SpocOrbit.',
  openEmail: 'Open My Email',
  newTab: '(opens in a new tab)',
  mailtoHint: 'Open your email app and look for a message from SpocOrbit.',
  resendLead: 'Didn’t get the email?',
  resend: 'Resend Verification Link',
  sending: 'Sending…',
  sent: 'Verification email sent. Please check your inbox or spam folder.',
  loading: 'Loading…',
  verifying: 'Verifying your email…',
};

/** Result states shown in the card slot when the page is opened from the emailed link. */
export const VERIFY_STATUS = {
  verifiedTitle: 'Email verified!',
  verifiedBody: (signedIn: boolean) =>
    `Your email address has been successfully verified. You can now ${signedIn ? 'continue' : 'sign in and start'} using SpocOrbit.`,
  alreadyTitle: 'Email already verified',
  alreadyBody: (signedIn: boolean) => `Your email address is already verified. Please ${signedIn ? 'continue' : 'sign in'} to continue.`,
  expiredTitle: 'Verification link expired',
  expiredBody: 'The verification link is no longer valid as it has expired.',
  invalidTitle: 'Invalid verification link',
  invalidBody: 'This verification link is invalid or has already been used.',
  newLink: 'Send a New Verification Link',
  retry: 'Try again',
  continue: 'Continue',
  signIn: 'Sign In',
  backToSignIn: 'Back to Sign In',
};

/** Cropped from the approved reference; replace the file (same path and size) when the source asset is supplied. */
export const VERIFY_IMAGE = {
  src: '/marketing/auth/verify-email-hero.webp',
  alt: 'SpocOrbit robot giving a thumbs-up beside a laptop and a browser window showing a green verification check',
  width: 465,
  height: 476,
};

export const VERIFY_NEXT_STEPS: HowItWorksContent = {
  title: 'Next Steps After Verification',
  steps: [
    { title: 'Verify Email', description: 'Click the link in the email we sent you.', icon: Mail },
    { title: 'Complete Your Profile', description: 'Add a few details about your business.', icon: User },
    { title: 'Start Exploring', description: 'Access features, set up projects and grow with SpocOrbit.', icon: Rocket },
  ],
};

export const VERIFY_HELP: HelpPanelContent = {
  title: 'Need Help?',
  description: 'If you can’t find the email, check your spam/junk folder or contact our support team.',
  cta: 'Contact Support',
};

export const VERIFY_CTA: FinalCtaContent = {
  title: 'Get Started Faster',
  description: 'Verify your email and unlock the full power of SpocOrbit.',
  cta: 'Start Free Trial',
};
