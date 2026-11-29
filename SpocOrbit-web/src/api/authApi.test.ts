import { beforeEach, describe, expect, it, vi } from 'vitest';
import { changePassword, resendVerification, validateResetToken, verifyEmail } from './authApi';

vi.mock('./client', () => ({
  api: { get: vi.fn(), post: vi.fn() },
}));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

// UTH-001: new password endpoints.
describe('authApi password calls', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('validateResetToken sends the token as a query param and unwraps the status', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { status: 'expired' } } });

    const result = await validateResetToken('tok_123');

    expect(api.get).toHaveBeenCalledWith('/v1/auth/reset-password/validate', { params: { token: 'tok_123' } });
    expect(result).toEqual({ status: 'expired' });
  });

  it('changePassword posts current, new and confirmed password only (no user id)', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { sessionRevoked: true } } });

    const result = await changePassword('Old-pass1', 'New-pass1', 'New-pass1');

    expect(api.post).toHaveBeenCalledWith('/v1/auth/change-password', {
      currentPassword: 'Old-pass1',
      newPassword: 'New-pass1',
      confirmPassword: 'New-pass1',
    });
    expect(result).toEqual({ sessionRevoked: true });
  });
});

// AUTH-002: email verification endpoints.
describe('authApi email verification calls', () => {
  beforeEach(() => {
    vi.mocked(api.post).mockReset();
  });

  it('verifyEmail posts the token in the body and unwraps the status', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { status: 'alreadyVerified' } } });

    const result = await verifyEmail('tok_123');

    expect(api.post).toHaveBeenCalledWith('/v1/auth/verify-email', { token: 'tok_123' });
    expect(result).toEqual({ status: 'alreadyVerified' });
  });

  it('resendVerification posts the email and tolerates an empty payload', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: null } });

    const result = await resendVerification('a@b.co');

    expect(api.post).toHaveBeenCalledWith('/v1/auth/resend-verification', { email: 'a@b.co' });
    expect(result).toEqual({});
  });
});
