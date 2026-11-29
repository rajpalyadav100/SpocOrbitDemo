import { StrictMode } from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { VerifyEmailPage } from './VerifyEmailPage';
import { VERIFY_MESSAGES } from './verificationMessages';
import { CONTACT_PATH } from '../../components/publicNav';
import type { AuthUser } from '../../types';

vi.mock('../../api/authApi', () => ({ verifyEmail: vi.fn(), me: vi.fn(), resendVerification: vi.fn() }));

import { me, resendVerification, verifyEmail } from '../../api/authApi';

const TOKEN = 'VmVyaWZ5TWVQbGVhc2VUaGlzSXNBVGVzdFRva2VuMTIz';
const USER: AuthUser = { userId: 'u1', email: 'rajpal@spocorbit.com', organizationId: 'o1', roles: [], emailVerified: true };
const PENDING_USER: AuthUser = { ...USER, emailVerified: false };

function renderAt(path: string, user?: AuthUser | null) {
  const store = configureStore({
    reducer: { auth: authReducer },
    ...(user !== undefined
      ? { preloadedState: { auth: { user, status: user ? ('authenticated' as const) : ('idle' as const), error: null } } }
      : {}),
  });
  render(
    <StrictMode>
      <Provider store={store}>
        <MemoryRouter initialEntries={[path]}>
          <Routes>
            <Route path="/verify-email" element={<VerifyEmailPage />} />
            <Route path="/dashboard" element={<p>Dashboard</p>} />
            <Route path="/email-verified" element={<p>Email verified page</p>} />
            <Route path="/login" element={<p>Sign in page</p>} />
          </Routes>
        </MemoryRouter>
      </Provider>
    </StrictMode>,
  );
  return store;
}

// AUTH-002: Verify Your Email page (pending state + emailed-link outcomes).
describe('VerifyEmailPage', () => {
  beforeEach(() => {
    vi.mocked(verifyEmail).mockReset();
    vi.mocked(resendVerification).mockReset();
    vi.mocked(me).mockReset().mockRejectedValue(new Error('signed out'));
  });

  it('shows the pending page with the registered email read-only, without calling the verify API', () => {
    renderAt('/verify-email', PENDING_USER);

    expect(screen.getByRole('heading', { level: 1, name: 'Verify Your Email' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Check Your Inbox' })).toBeInTheDocument();
    expect(screen.getByText('rajpal@spocorbit.com')).toBeInTheDocument();
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Open My Email/ })).toHaveAttribute('href', 'mailto:');
    expect(screen.getByRole('heading', { name: /Complete Your Profile/ })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Contact Support/ })).toHaveAttribute('href', CONTACT_PATH);
    expect(verifyEmail).not.toHaveBeenCalled();
    expect(resendVerification).not.toHaveBeenCalled();
  });

  it('resends once for the account email, then disables resend during the cooldown', async () => {
    vi.mocked(resendVerification).mockResolvedValueOnce({ cooldownSeconds: 30 });
    renderAt('/verify-email', PENDING_USER);

    const resend = screen.getByRole('button', { name: 'Resend Verification Link' });
    fireEvent.click(resend);
    fireEvent.click(resend);

    expect(await screen.findByText('You can request a new verification email in 30 seconds.')).toBeInTheDocument();
    expect(resendVerification).toHaveBeenCalledTimes(1);
    expect(resendVerification).toHaveBeenCalledWith('rajpal@spocorbit.com');
    expect(screen.getByRole('button', { name: 'Resend Verification Link' })).toBeDisabled();
  });

  it('shows the rate-limit message and wait time from a 429', async () => {
    vi.mocked(resendVerification).mockRejectedValueOnce({ response: { status: 429, headers: { 'retry-after': '45' }, data: {} } });
    renderAt('/verify-email', PENDING_USER);

    fireEvent.click(screen.getByRole('button', { name: 'Resend Verification Link' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Please wait 45 seconds');
    expect(screen.getByText('You can request a new verification email in 45 seconds.')).toBeInTheDocument();
  });

  it('sends a signed-out visitor to the Resend screen', () => {
    renderAt('/verify-email', null);

    expect(screen.queryByText('rajpal@spocorbit.com')).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Resend Verification Link' })).toHaveAttribute('href', '/verify-email/resend');
  });

  it('redirects an already verified account to the dashboard', () => {
    renderAt('/verify-email', USER);
    expect(screen.getByText('Dashboard')).toBeInTheDocument();
  });

  it('sends the token once, refreshes the account, then opens the Email Verified page', async () => {
    vi.mocked(verifyEmail).mockResolvedValueOnce({ status: 'verified' });
    vi.mocked(me).mockResolvedValueOnce(USER);
    const store = renderAt(`/verify-email?token=${TOKEN}`);

    expect(screen.getByText('Verifying your email…')).toBeInTheDocument();
    expect(await screen.findByText('Email verified page')).toBeInTheDocument();
    expect(verifyEmail).toHaveBeenCalledTimes(1);
    expect(verifyEmail).toHaveBeenCalledWith(TOKEN);
    expect(store.getState().auth.user?.emailVerified).toBe(true);
  });

  it('sends a signed-out visitor to sign in after an alreadyVerified result', async () => {
    vi.mocked(verifyEmail).mockResolvedValueOnce({ status: 'alreadyVerified' });
    renderAt(`/verify-email?token=${TOKEN}`);

    expect(await screen.findByText('Sign in page')).toBeInTheDocument();
  });

  const rejected = (code: string) => ({ response: { status: 422, headers: {}, data: { errors: { code: [code] } } } });

  it.each([
    ['AUTH.VERIFY_TOKEN_EXPIRED', 'Verification link expired'],
    ['AUTH.VERIFY_TOKEN_USED', 'Invalid verification link'],
    ['AUTH.VERIFY_TOKEN_INVALID', 'Invalid verification link'],
  ])('maps %s to its state with a resend action', async (code, heading) => {
    vi.mocked(verifyEmail).mockRejectedValueOnce(rejected(code));
    renderAt(`/verify-email?token=${TOKEN}`);

    expect(await screen.findByRole('heading', { name: heading })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Send a New Verification Link' })).toHaveAttribute('href', '/verify-email/resend');
  });

  // Transient failures keep the token and offer a retry instead of a final state.
  it.each([
    ['rate limited', { response: { status: 429, headers: {}, data: {} } }, VERIFY_MESSAGES.verifyRateLimited],
    ['offline', new Error('Network Error'), VERIFY_MESSAGES.network],
  ])('shows a retryable error when %s', async (_label, error, message) => {
    vi.mocked(verifyEmail).mockRejectedValueOnce(error);
    renderAt(`/verify-email?token=${TOKEN}`);

    expect(await screen.findByText(message)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument();
  });
});
