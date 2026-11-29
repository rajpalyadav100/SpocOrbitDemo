import type { FinalCtaContent } from '../marketing/marketingTypes';
import type { HelpPanelContent } from './ForgotHelpPanel';
import type { PasswordRule } from './passwordPolicy';
import { PASSWORD_MIN_LENGTH } from './passwordPolicy';

// FE-AUTH-RP-001: approved copy for the public Set a New Password page (28_SpocOrbit Password Reset Dashboard.png).

export const RESET_HERO = {
  titleLead: 'Set a New ',
  titleAccent: 'Password',
  description: 'Create a strong, secure password for your SpocOrbit account.',
};

export const RESET_CARD = {
  title: 'Create New Password',
  description: 'Your identity has been verified. Now, set a new password for your account.',
  emailLabel: 'Account Email',
  newLabel: 'New Password',
  newPlaceholder: 'Enter new password',
  confirmLabel: 'Confirm New Password',
  confirmPlaceholder: 'Re-enter new password',
  submit: 'Update Password',
  submitting: 'Updating…',
  checking: 'Checking your reset link…',
};

export const RESET_STATUS = {
  successTitle: 'Password updated',
  successBody: 'Your password has been updated. You can now sign in with your new password.',
  successAction: 'Continue to Sign In',
  expiredTitle: 'Reset link has expired',
  expiredBody: 'The password reset link is no longer valid or has expired.',
  invalidTitle: 'This link is invalid',
  invalidBody: 'The password reset link is invalid, has already been used, or the token is no longer valid.',
  newLink: 'Request a New Link',
  backToSignIn: 'Back to Sign In',
  retry: 'Try again',
};

/** Cropped from the approved reference; replace the file (same path and size) when the source asset is supplied. */
export const RESET_IMAGE = {
  src: '/marketing/auth/reset-password-hero.webp',
  alt: 'SpocOrbit robot giving a thumbs-up beside a laptop and a purple security shield with a lock and a green check mark',
  width: 452,
  height: 468,
};

export const RESET_ALMOST_DONE = {
  title: 'You’re Almost Done!',
  description: 'Your password will be updated immediately, and you can sign in with your new password.',
};

/** Checklist rows (4 in the design). A row is met when every policy rule it lists passes. */
export const RESET_CHECKLIST: { label: string; rules: PasswordRule['id'][] }[] = [
  { label: `At least ${PASSWORD_MIN_LENGTH} characters`, rules: ['length'] },
  { label: 'Include uppercase (A–Z) and lowercase (a–z) letters', rules: ['upper', 'lower'] },
  { label: 'Include at least one number (0–9)', rules: ['number'] },
  { label: 'Include at least one special character (e.g. !@#$%)', rules: ['special'] },
];

/** `badge` is the text tile; `null` shows the lock icon (Minimum Length). */
export const RESET_REQUIREMENTS: { title: string; description: string; badge: string | null }[] = [
  { title: 'Uppercase & Lowercase Letters', description: 'Use both A–Z and a–z.', badge: 'A–Z' },
  { title: 'Numbers', description: 'Include at least one number (0–9).', badge: '123' },
  { title: 'Special Character', description: 'Include a special character (e.g. !@#$%).', badge: '!@#' },
  { title: 'Minimum Length', description: `Use at least ${PASSWORD_MIN_LENGTH} characters.`, badge: null },
];

export const RESET_HELP: HelpPanelContent = {
  title: 'Need Help?',
  description: 'Still facing issues resetting your password? Our support team is here to help.',
  cta: 'Contact Support',
};

export const RESET_CTA: FinalCtaContent = {
  title: 'New to SpocOrbit?',
  description: 'Create your free account and start growing today.',
  cta: 'Start Free Trial',
};
