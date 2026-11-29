import type { AxiosError } from 'axios';
import type { ToastVariant } from '../../components/Toast';
import type { AuthUser, EmailVerificationStatus } from '../../types';

// AUTH-002 (FE-11): approved message texts for email verification and the mapping from API failures
// to them. Token values and server exception text are never echoed to the user.

export const VERIFY_MESSAGES = {
  sent: 'Verification email sent successfully.',
  acceptedGeneric: 'If this address belongs to an account that still needs verification, a new link is on its way.',
  checkInbox: 'Please check your inbox or spam folder.',
  verified: 'Email verified successfully.',
  alreadyVerified: 'Your email is already verified.',
  linkExpired: 'This verification link has expired.',
  linkInvalid: 'This verification link is invalid or has already been used.',
  sendFailed: 'Unable to send verification email. Please try again.',
  rateLimited: 'Too many resend requests. Please try again later.',
  /** 429 on POST /v1/auth/verify-email (shares the `email-verification` rate limit with resend). */
  verifyRateLimited: 'Too many verification attempts. Please wait a few minutes and try again.',
  required: 'Verification required to access this feature.',
  network: 'Network error. Check your connection and try again.',
  server: 'Something went wrong on our side. Please try again.',
} as const;

/** "You can request a new verification email in N seconds." (Figma Screen 6). */
export function cooldownMessage(seconds: number): string {
  return `You can request a new verification email in ${seconds} second${seconds === 1 ? '' : 's'}.`;
}

/** Error codes from AUTH-002-BE (envelope `errors.code`). */
export const VERIFY_ERROR_CODES = {
  tokenExpired: 'AUTH.VERIFY_TOKEN_EXPIRED',
  tokenInvalid: 'AUTH.VERIFY_TOKEN_INVALID',
  tokenUsed: 'AUTH.VERIFY_TOKEN_USED',
} as const;

export type VerifyErrorKind = 'expired' | 'invalid' | 'rateLimited' | 'network' | 'server' | 'other';

export interface VerifyError {
  kind: VerifyErrorKind;
  message: string;
  /** From the 429 `Retry-After` header, when sent. */
  retryAfterSeconds?: number;
}

interface ErrorBody {
  errors?: Record<string, string[]>;
}

/** Classifies a failure from the verify / resend endpoints into one of the approved message states. */
export function toVerifyError(error: unknown): VerifyError {
  const response = (error as AxiosError<ErrorBody> | undefined)?.response;
  if (!response) return { kind: 'network', message: VERIFY_MESSAGES.network };

  const { status } = response;
  const errors = response.data?.errors ?? {};
  const code = (errors.code ?? errors.Code)?.[0];

  if (status === 429) {
    const retryAfter = Number(response.headers?.['retry-after']);
    return retryAfter > 0
      ? { kind: 'rateLimited', message: `Too many resend requests. Please wait ${retryAfter} seconds and try again.`, retryAfterSeconds: retryAfter }
      : { kind: 'rateLimited', message: VERIFY_MESSAGES.rateLimited };
  }
  if (code === VERIFY_ERROR_CODES.tokenExpired || status === 410) return { kind: 'expired', message: VERIFY_MESSAGES.linkExpired };
  if (code === VERIFY_ERROR_CODES.tokenInvalid || code === VERIFY_ERROR_CODES.tokenUsed) {
    return { kind: 'invalid', message: VERIFY_MESSAGES.linkInvalid };
  }
  if (status >= 500) return { kind: 'server', message: VERIFY_MESSAGES.server };
  return { kind: 'other', message: VERIFY_MESSAGES.sendFailed };
}

/** Toast colour for a failure: rate limits and expired links warn, the rest are errors. */
export function toastVariantFor(error: VerifyError): ToastVariant {
  return error.kind === 'rateLimited' || error.kind === 'expired' ? 'warning' : 'error';
}

/** FE-10: status text for the indicators (Figma Screen 10). */
export const EMAIL_STATUS_TEXT: Record<EmailVerificationStatus, { label: string; description: string }> = {
  verified: { label: 'Verified', description: 'Email verified. Full access.' },
  pending: { label: 'Pending Verification', description: 'Email verification required. Limited access.' },
  unverified: { label: 'Unverified', description: 'Verification link expired or invalid. Resend to verify.' },
};

/** Status from the backend account state only (never from storage or the URL). */
export function verificationStatusOf(user: AuthUser): EmailVerificationStatus {
  if (user.emailVerificationStatus) return user.emailVerificationStatus;
  return user.emailVerified === false ? 'pending' : 'verified';
}
