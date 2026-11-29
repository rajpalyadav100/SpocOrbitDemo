import type { UserRole } from './common';

/** The authenticated person, as the app keeps it in the store. */
export interface AuthUser {
  userId: string;
  email: string;
  displayName?: string;
  organizationId: string;
  roles: UserRole[];
  /** AUTH-002: false while the email address is unverified. Missing (API before AUTH-002-BE) reads as verified. */
  emailVerified?: boolean;
  /** AUTH-002: optional finer state; `unverified` means the last link expired or was invalid. */
  emailVerificationStatus?: EmailVerificationStatus;
  /** AUTH-002 (/email-verified): ISO time the address was verified, from the backend. Null for grandfathered accounts. */
  emailVerifiedAt?: string | null;
  /** AUTH-002 (/email-verified): account state from the backend. Missing on APIs before this change; never assume `active`. */
  accountStatus?: AccountStatus;
}

/** Account state as returned on the user profile (mirrors `AccountStatuses` in the backend). */
export type AccountStatus = 'pendingVerification' | 'active' | 'suspended' | 'disabled';

// AUTH-002: account email verification (matches AUTH-002-BE-NOTES.md).

/** Account verification state shown by the status indicators. */
export type EmailVerificationStatus = 'verified' | 'pending' | 'unverified';

/** 200 outcome of POST /v1/auth/verify-email. Expired / invalid / used tokens arrive as 422 `errors.code` instead. */
export type VerifyEmailStatus = 'verified' | 'alreadyVerified';

export interface VerifyEmailResult {
  status: VerifyEmailStatus;
}

/** Generic "accepted" reply of POST /v1/auth/resend-verification; never says whether the account exists. */
export interface ResendVerificationResult {
  /** Seconds before another request is accepted; the server's limit stays authoritative. */
  cooldownSeconds?: number | null;
}

/** Payload returned by the sign-in endpoint. */
export interface LoginResult {
  accessToken: string;
  expiresAt: string;
  user: AuthUser;
}

/** Fields the registration form submits. */
export interface RegisterRequest {
  displayName: string;
  email: string;
  organizationName: string;
  password: string;
}

// UTH-001: password reset / change contracts (assumed — see UTH-001-FE-NOTES.md; keep in sync with UTH-001-BE).

/** Result of checking a reset link before the form is shown. "used" tokens are reported as `invalid`. */
export type ResetTokenStatus = 'valid' | 'expired' | 'invalid';

export interface ValidateResetTokenResult {
  status: ResetTokenStatus;
  /** ISO time the link stops working (UTH-001-BE). */
  expiresAt?: string;
  /** FE-AUTH-RP-001: account address, masked by the backend (e.g. `ra****@example.com`); only sent for a valid token. */
  maskedEmail?: string | null;
}

/** Body of POST /v1/auth/change-password. The user comes from the session cookie; no user id is sent. */
export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ChangePasswordResult {
  /** True when the backend revoked the current session, so the user must sign in again. */
  sessionRevoked: boolean;
}
