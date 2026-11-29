import { describe, expect, it } from 'vitest';
import { PASSWORD_MESSAGES, toPasswordError, toastVariantFor } from './passwordMessages';

const apiError = (status: number, errors?: Record<string, string[]>, headers: Record<string, string> = {}) => ({
  response: { status, data: { errors }, headers },
});

// UTH-001 (FE-12 / AC15): API failures map to the approved message states.
describe('toPasswordError', () => {
  it.each([
    ['expired token code', apiError(422, { code: ['AUTH.RESET_TOKEN_EXPIRED'] }), 'expired', PASSWORD_MESSAGES.linkExpired],
    ['invalid/used token', apiError(422, { token: ['This reset link is invalid or has expired.'] }), 'invalid', PASSWORD_MESSAGES.linkInvalid],
    ['wrong current password', apiError(422, { currentPassword: ['Wrong.'] }), 'currentPassword', PASSWORD_MESSAGES.currentPasswordIncorrect],
    ['rate limit', apiError(429), 'rateLimited', PASSWORD_MESSAGES.rateLimited],
    ['server failure', apiError(500), 'server', PASSWORD_MESSAGES.server],
    ['network failure', new Error('Network Error'), 'network', PASSWORD_MESSAGES.network],
  ])('maps %s', (_label, error, kind, message) => {
    expect(toPasswordError(error)).toMatchObject({ kind, message });
  });

  it('uses the server policy message as a new-password field error', () => {
    expect(toPasswordError(apiError(422, { newPassword: ['Too weak.'] }))).toEqual({
      kind: 'policy',
      message: 'Too weak.',
      field: 'newPassword',
    });
  });

  it('warns for rate limits and expired links, errors otherwise', () => {
    expect(toastVariantFor(toPasswordError(apiError(429)))).toBe('warning');
    expect(toastVariantFor(toPasswordError(apiError(500)))).toBe('error');
  });
});
