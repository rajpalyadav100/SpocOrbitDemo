import { Link2, Lock, Mail } from '../../components/icons';
import type { FinalCtaContent, HowItWorksContent } from '../marketing/marketingTypes';

// FE-AUTH-FP-001: approved copy for the public Forgot Password page (27_SpocOrbit Password Reset Page.png).

export const FORGOT_HERO = {
  titleLead: 'Forgot Your ',
  titleAccent: 'Password?',
  description: 'No worries! Enter your work email and we’ll send you a link to reset your password.',
};

export const FORGOT_CARD = {
  title: 'Reset Password',
  label: 'Work Email',
  placeholder: 'Enter your work email',
  submit: 'Send Reset Link',
  submitting: 'Sending…',
  backLead: 'Back to',
  backLink: 'Sign In',
  successTitle: 'Request Received',
  spamHint: 'If you don’t see the email within a few minutes, check your spam or junk folder.',
  resend: 'Resend Link',
  resending: 'Resending…',
};

/** Cropped from the approved reference; replace the file (same path and size) when the source asset is supplied. */
export const FORGOT_IMAGE = {
  src: '/marketing/auth/forgot-password-hero.webp',
  alt: 'SpocOrbit robot with a laptop beside an envelope holding a locked password',
  width: 464,
  height: 442,
};

export const FORGOT_HOW_IT_WORKS: HowItWorksContent = {
  title: 'How It Works?',
  steps: [
    { title: 'Enter Your Email', description: 'Provide the work email linked to your account.', icon: Mail },
    { title: 'Check Your Inbox', description: 'Open the password reset email we send you.', icon: Link2 },
    { title: 'Create New Password', description: 'Click the link and set a new, secure password.', icon: Lock },
  ],
};

export const FORGOT_HELP = {
  title: 'Still Need Help?',
  description:
    'If you don’t receive the email within a few minutes, check your spam folder or contact our support team.',
  cta: 'Contact Support',
};

export const FORGOT_CTA: FinalCtaContent = {
  title: 'New to SpocOrbit?',
  description: 'Create your free account and start growing today.',
  cta: 'Start Free Trial',
};
