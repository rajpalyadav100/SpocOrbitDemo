import type { EmailVerificationStatus } from '../types';
import { EMAIL_STATUS_TEXT } from '../features/auth/verificationMessages';
import { CircleCheck, CircleX, Clock } from './icons';

const STATUS_ICON = { verified: CircleCheck, pending: Clock, unverified: CircleX };

/**
 * AUTH-002 Screen 10: account email verification status. Icon and text carry the meaning as well as
 * colour. The status must come from backend account state (`verificationStatusOf(user)`).
 */
export function VerificationStatusBadge({ status }: { status: EmailVerificationStatus }) {
  const Icon = STATUS_ICON[status];
  const text = EMAIL_STATUS_TEXT[status];
  return (
    <span className={`so-email-status so-email-status--${status}`} title={text.description}>
      <Icon size={14} aria-hidden="true" />
      <span>{text.label}</span>
    </span>
  );
}
