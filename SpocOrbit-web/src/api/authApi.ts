import { api } from './client';
import type {
  ApiResponse,
  AuthUser,
  ChangePasswordRequest,
  ChangePasswordResult,
  RegisterRequest,
  ResendVerificationResult,
  ValidateResetTokenResult,
  VerifyEmailResult,
} from '../types';

/** All auth calls. Tokens live in HttpOnly cookies set by the API, so nothing is returned to store. */

export async function login(email: string, password: string): Promise<AuthUser> {
  const { data } = await api.post<ApiResponse<AuthUser>>('/v1/auth/login', { email, password });
  return data.payload!;
}

export async function register(request: RegisterRequest): Promise<AuthUser> {
  const { data } = await api.post<ApiResponse<AuthUser>>('/v1/auth/register', request);
  return data.payload!;
}

export async function me(): Promise<AuthUser> {
  const { data } = await api.get<ApiResponse<AuthUser>>('/v1/auth/me');
  return data.payload!;
}

export async function logout(): Promise<void> {
  await api.post('/v1/auth/logout');
}

export async function forgotPassword(email: string): Promise<void> {
  await api.post('/v1/auth/forgot-password', { email });
}

/** UTH-001: the backend re-checks the confirmation, so both values are sent. */
export async function resetPassword(token: string, newPassword: string, confirmPassword: string): Promise<void> {
  await api.post('/v1/auth/reset-password', { token, newPassword, confirmPassword });
}

/** UTH-001: checks a reset link before the new-password form is shown. axios encodes the token. */
export async function validateResetToken(token: string): Promise<ValidateResetTokenResult> {
  const { data } = await api.get<ApiResponse<ValidateResetTokenResult>>('/v1/auth/reset-password/validate', {
    params: { token },
  });
  return data.payload!;
}

/** UTH-001: in-app password change for the signed-in user (identified by the session cookie). */
export async function changePassword(
  currentPassword: string,
  newPassword: string,
  confirmPassword: string,
): Promise<ChangePasswordResult> {
  const body: ChangePasswordRequest = { currentPassword, newPassword, confirmPassword };
  const { data } = await api.post<ApiResponse<ChangePasswordResult>>('/v1/auth/change-password', body);
  return data.payload ?? { sessionRevoked: false };
}

/** AUTH-002: consumes an emailed verification token. POST (not GET) so link scanners can't use it up. */
export async function verifyEmail(token: string): Promise<VerifyEmailResult> {
  const { data } = await api.post<ApiResponse<VerifyEmailResult>>('/v1/auth/verify-email', { token });
  return data.payload!;
}

/** AUTH-002: asks for a fresh verification link. The reply is generic; 429 when rate limited. */
export async function resendVerification(email: string): Promise<ResendVerificationResult> {
  const { data } = await api.post<ApiResponse<ResendVerificationResult>>('/v1/auth/resend-verification', { email });
  return data.payload ?? {};
}

/** Full-page redirect that starts an OAuth flow (Google / GitHub / Microsoft). */
export function externalLoginUrl(provider: 'google' | 'github' | 'microsoft'): string {
  const base = import.meta.env.VITE_API_BASE_URL || '/api';
  return `${base}/v1/auth/external/${provider}/start`;
}
