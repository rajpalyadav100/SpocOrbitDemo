/**
 * FE-LOGIN-001: user-facing sign-in messages. They never echo server internals, raw axios text,
 * or whether an email address has an account.
 */
export const LOGIN_ERRORS = {
  invalidCredentials: 'The email or password you entered is incorrect.',
  checkInput: 'Check your email address and password, then try again.',
  /** 403 / 423: reserved for disabled or locked accounts (the API does not send these yet, see FE-LOGIN-001-NOTES.md). */
  blocked: "This account can't sign in right now. Please contact support.",
  rateLimited: 'Too many sign-in attempts. Please wait a moment and try again.',
  network: "We can't reach SpocOrbit right now. Check your connection and try again.",
  generic: "We couldn't sign you in right now. Please try again.",
} as const;

interface HttpLikeError {
  isAxiosError?: boolean;
  response?: { status?: number };
}

/** Maps a failed POST /v1/auth/login to a friendly message, by HTTP status only. */
export function loginErrorMessage(err: unknown): string {
  const error = (err ?? {}) as HttpLikeError;
  const status = error.response?.status;
  if (!status) return error.isAxiosError ? LOGIN_ERRORS.network : LOGIN_ERRORS.generic;
  if (status === 401) return LOGIN_ERRORS.invalidCredentials;
  if (status === 400 || status === 422) return LOGIN_ERRORS.checkInput;
  if (status === 403 || status === 423) return LOGIN_ERRORS.blocked;
  if (status === 429) return LOGIN_ERRORS.rateLimited;
  return LOGIN_ERRORS.generic;
}

/** `?error=` codes the OAuth callback (AuthController.ExternalCallback) sends back to /login. */
const OAUTH_ERRORS: Record<string, string> = {
  // Also what a cancelled consent screen produces: the callback arrives without a code.
  oauth_state: "Social sign-in was cancelled or didn't complete. Please try again.",
  oauth_provider: "That sign-in option isn't available right now. Please use another option.",
  oauth_failed: "We couldn't sign you in with that provider. Please try again or use your email and password.",
};

export function oauthErrorMessage(code: string): string {
  return OAUTH_ERRORS[code] ?? OAUTH_ERRORS.oauth_failed;
}
