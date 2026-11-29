import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { EmailVerifiedSuccessPage } from './EmailVerifiedSuccessPage';
import type { AuthUser } from '../../types';

vi.mock('../../api/authApi', () => ({ me: vi.fn() }));

import { me } from '../../api/authApi';

// Local time (no offset), so the expected text does not depend on the test machine's time zone.
const USER: AuthUser = {
  userId: 'u1',
  email: 'rajpal.yadav@spocdev.com',
  organizationId: 'o1',
  roles: [],
  emailVerified: true,
  accountStatus: 'active',
  emailVerifiedAt: '2026-11-21T21:42:00',
};

function renderPage(user: AuthUser = USER) {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: { auth: { user, status: 'authenticated' as const, error: null } },
  });
  render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/email-verified']}>
        <Routes>
          <Route path="/email-verified" element={<EmailVerifiedSuccessPage />} />
          <Route path="/verify-email" element={<p>Verify email page</p>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// AUTH-002: Email Verification Success page (/email-verified).
describe('EmailVerifiedSuccessPage', () => {
  beforeEach(() => vi.mocked(me).mockReset());

  it('shows the backend email, Active status and verification time, with working actions', async () => {
    vi.mocked(me).mockResolvedValueOnce(USER);
    renderPage();

    expect(screen.getByRole('heading', { level: 1, name: 'Your Email is Verified!' })).toBeInTheDocument();
    expect(await screen.findByText('rajpal.yadav@spocdev.com')).toBeInTheDocument();
    expect(screen.getByText('Active')).toBeInTheDocument();
    expect(screen.getByText('Nov 21, 2026, 09:42 PM')).toBeInTheDocument();
    expect(screen.getByText('Your SpocOrbit account is now active.')).toBeInTheDocument();
    expect(me).toHaveBeenCalled();

    const href = (name: RegExp) => screen.getByRole('link', { name }).getAttribute('href');
    expect(href(/Go to Dashboard/)).toBe('/dashboard');
    expect(href(/Set Up Profile/)).toBe('/settings/profile');
    expect(href(/View Features/)).toBe('/features');
    expect(href(/Create Project/)).toBe('/websites');
    expect(href(/Getting Started Guide/)).toBe('/help?topic=getting-started');
    expect(href(/Contact Support/)).toBe('/contact');
    expect(href(/Start Free Trial/)).toBe('/dashboard'); // signed in: no second registration
  });

  it('never shows Active or a made-up date for a suspended account without a timestamp', async () => {
    const suspended: AuthUser = { ...USER, accountStatus: 'suspended', emailVerifiedAt: null };
    vi.mocked(me).mockResolvedValueOnce(suspended);
    renderPage(suspended);

    expect(await screen.findByText('Suspended')).toBeInTheDocument();
    expect(screen.queryByText('Active')).not.toBeInTheDocument();
    expect(screen.getByText('Not available')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Go to Dashboard/ })).not.toBeInTheDocument();
  });

  it('sends an unverified account to the Verify Your Email page', async () => {
    const pending: AuthUser = { ...USER, emailVerified: false, accountStatus: 'pendingVerification', emailVerifiedAt: null };
    vi.mocked(me).mockResolvedValueOnce(pending);
    renderPage(pending);

    expect(await screen.findByText('Verify email page')).toBeInTheDocument();
  });

  it('shows an error with retry and no account details when the account cannot be loaded', async () => {
    vi.mocked(me).mockRejectedValueOnce(new Error('Network Error'));
    renderPage();

    expect(await screen.findByRole('alert')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Try again/ })).toBeInTheDocument();
    expect(screen.queryByText('rajpal.yadav@spocdev.com')).not.toBeInTheDocument();
  });
});
