import type { AxiosError } from 'axios';
import { toErrorMessage } from '../../api/client';
import type { ToastVariant } from '../../components/Toast';

// UTH-001 (FE-12): approved message texts for the password journeys, and the mapping from API failures
// to them. Token details from the server are never echoed to the user.

export const PASSWORD_MESSAGES = {
  resetLinkSent: 'Password reset link has been sent to your email.',
  /** FE-AUTH-FP-001: generic confirmation; never reveals whether the account exists. */
  resetRequestAccepted: 'If an account exists for this email address, a password reset link will be sent.',
  checkSpam: 'Please check your email and spam folder.',
  resetSuccess: 'Your password has been reset successfully.',
  changeSuccess: 'Password changed successfully.',
  sendFailed: 'Unable to send reset link. Please try again.',
  linkExpired: 'The reset link has expired. Request a new link.',
  linkInvalid: 'This reset link is invalid or has already been used.',
  mismatch: 'Passwords do not match.',
  policy: 'Password does not meet all requirements.',
  currentPasswordIncorrect: 'Current password is incorrect.',
  network: 'Network error. Check your connection and try again.',
  server: 'Something went wrong on our side. Please try again.',
  rateLimited: 'Too many attempts. Please wait a few minutes and try again.',
} as const;

/** Error codes agreed with UTH-001-BE (envelope `errors.code`). */
export const PASSWORD_ERROR_CODES = {
  tokenExpired: 'AUTH.RESET_TOKEN_EXPIRED',
  tokenInvalid: 'AUTH.RESET_TOKEN_INVALID',
  currentPasswordIncorrect: 'AUTH.CURRENT_PASSWORD_INCORRECT',
} as const;

export type PasswordErrorKind =
  | 'expired'
  | 'invalid'
  | 'currentPassword'
  | 'policy'
  | 'rateLimited'
  | 'network'
  | 'server'
  | 'other';

export interface PasswordError {
  kind: PasswordErrorKind;
  message: string;
  /** Form field the message belongs to, when it is a field-level error. */
  field?: 'currentPassword' | 'newPassword';
}

interface ErrorBody {
  errors?: Record<string, string[]>;
}

/** Classifies an API failure from the password endpoints into one of the approved message states. */
export function toPasswordError(error: unknown): PasswordError {
  const response = (error as AxiosError<ErrorBody> | undefined)?.response;
  if (!response) return { kind: 'network', message: PASSWORD_MESSAGES.network };

  const { status } = response;
  // Server validator keys arrive PascalCase (e.g. "NewPassword"); normalise to camelCase before matching.
  const errors: Record<string, string[]> = Object.fromEntries(
    Object.entries(response.data?.errors ?? {}).map(([key, value]) => [key.charAt(0).toLowerCase() + key.slice(1), value]),
  );
  const code = errors.code?.[0];

  if (status === 429) {
    const retryAfter = Number(response.headers?.['retry-after']);
    const message =
      retryAfter > 0
        ? `Too many attempts. Please wait ${retryAfter} seconds and try again.`
        : PASSWORD_MESSAGES.rateLimited;
    return { kind: 'rateLimited', message };
  }
  if (code === PASSWORD_ERROR_CODES.tokenExpired || status === 410) {
    return { kind: 'expired', message: PASSWORD_MESSAGES.linkExpired };
  }
  if (code === PASSWORD_ERROR_CODES.tokenInvalid || errors.token) {
    return { kind: 'invalid', message: PASSWORD_MESSAGES.linkInvalid };
  }
  if (code === PASSWORD_ERROR_CODES.currentPasswordIncorrect || errors.currentPassword) {
    return { kind: 'currentPassword', message: PASSWORD_MESSAGES.currentPasswordIncorrect, field: 'currentPassword' };
  }
  if (errors.newPassword?.length) {
    return { kind: 'policy', message: errors.newPassword.join(' '), field: 'newPassword' };
  }
  if (status >= 500) return { kind: 'server', message: PASSWORD_MESSAGES.server };
  return { kind: 'other', message: toErrorMessage(error) };
}

/** Toast colour for a failure: rate limits and expired links warn; everything else is an error. */
export function toastVariantFor(error: PasswordError): ToastVariant {
  return error.kind === 'rateLimited' || error.kind === 'expired' ? 'warning' : 'error';
}
