import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../features/auth/authSlice';
import { VerificationRequiredDialog } from './VerificationRequiredDialog';

vi.mock('../api/authApi', () => ({ resendVerification: vi.fn(), logout: vi.fn() }));

import { logout, resendVerification } from '../api/authApi';

const USER = { userId: 'u1', email: 'rajpal@spocorbit.com', organizationId: 'o1', roles: [], emailVerified: false };

function renderDialog() {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: { auth: { user: USER, status: 'authenticated' as const, error: null } },
  });
  render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/reports']}>
        <Routes>
          <Route path="/reports" element={<VerificationRequiredDialog />} />
          <Route path="/verify-email" element={<p>Check email screen</p>} />
          <Route path="/login" element={<p>Login screen</p>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// AUTH-002 Screen 9: cannot be dismissed; resend, verification and sign-out stay available.
describe('VerificationRequiredDialog', () => {
  beforeEach(() => {
    vi.mocked(resendVerification).mockReset().mockResolvedValue({});
    vi.mocked(logout).mockReset().mockResolvedValue(undefined);
  });

  it('cannot be closed and resends for the signed-in account', async () => {
    renderDialog();
    const dialog = screen.getByRole('dialog', { name: 'Verify your email to continue' });

    expect(screen.queryByRole('button', { name: 'Close' })).not.toBeInTheDocument();
    fireEvent.keyDown(dialog, { key: 'Escape' });
    expect(screen.getByRole('dialog')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Resend Verification Email' }));
    expect(await screen.findByRole('status')).toHaveTextContent('Verification email sent successfully.');
    expect(resendVerification).toHaveBeenCalledWith('rajpal@spocorbit.com');
  });

  it('Go to Verification opens Check Your Email', () => {
    renderDialog();
    fireEvent.click(screen.getByRole('button', { name: 'Go to Verification' }));
    expect(screen.getByText('Check email screen')).toBeInTheDocument();
  });

  it('signs out', () => {
    renderDialog();
    fireEvent.click(screen.getByRole('button', { name: 'Sign out' }));
    expect(logout).toHaveBeenCalled();
    expect(screen.getByText('Login screen')).toBeInTheDocument();
  });
});
