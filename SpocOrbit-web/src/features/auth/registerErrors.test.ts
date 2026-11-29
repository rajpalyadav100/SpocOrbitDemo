import { describe, expect, it } from 'vitest';
import { REGISTER_ERRORS, registerErrorMessage } from './registerErrors';

// FE-REG-001: registration failures map to friendly messages; server internals are never shown.
describe('registerErrorMessage', () => {
  it.each([
    [{ isAxiosError: true, response: { status: 409 } }, REGISTER_ERRORS.emailTaken],
    [{ isAxiosError: true, response: { status: 422, data: { errors: { code: ['X.Y'], email: ['Email is invalid.'] } } } }, 'Email is invalid.'],
    [{ isAxiosError: true, response: { status: 400 } }, REGISTER_ERRORS.checkInput],
    [{ isAxiosError: true, response: { status: 429 } }, REGISTER_ERRORS.rateLimited],
    [{ isAxiosError: true, response: { status: 500, data: { message: 'NullReferenceException at …' } } }, REGISTER_ERRORS.generic],
    [{ isAxiosError: true }, REGISTER_ERRORS.network],
  ])('maps %o', (error, expected) => {
    expect(registerErrorMessage(error)).toBe(expected);
  });
});
