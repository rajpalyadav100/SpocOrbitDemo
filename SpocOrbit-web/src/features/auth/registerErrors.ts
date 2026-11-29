/**
 * FE-REG-001: user-facing registration messages. Never shows raw axios text, stack traces or server internals.
 */
export const REGISTER_ERRORS = {
  /** 409 from AuthService.RegisterAsync. The page adds Sign In / Forgot Password links to this one. */
  emailTaken: 'An account with this email already exists.',
  checkInput: 'Check the details you entered, then try again.',
  rateLimited: 'Too many attempts. Please wait a moment and try again.',
  network: "We can't reach SpocOrbit right now. Check your connection and try again.",
  generic: "We couldn't create your account right now. Please try again.",
} as const;

interface HttpLikeError {
  isAxiosError?: boolean;
  response?: { status?: number; data?: { errors?: Record<string, string[]> } };
}

/** Maps a failed POST /v1/auth/register to a friendly message, by HTTP status. */
export function registerErrorMessage(err: unknown): string {
  const error = (err ?? {}) as HttpLikeError;
  const status = error.response?.status;
  if (!status) return error.isAxiosError ? REGISTER_ERRORS.network : REGISTER_ERRORS.generic;
  if (status === 409) return REGISTER_ERRORS.emailTaken;
  if (status === 400 || status === 422) {
    // Field validator messages are written for users; machine codes (`errors.code`) are not shown.
    const messages = Object.entries(error.response?.data?.errors ?? {})
      .filter(([key]) => key !== 'code')
      .flatMap(([, value]) => value)
      .filter(Boolean);
    return messages.length > 0 ? messages.join(' ') : REGISTER_ERRORS.checkInput;
  }
  if (status === 429) return REGISTER_ERRORS.rateLimited;
  return REGISTER_ERRORS.generic;
}
