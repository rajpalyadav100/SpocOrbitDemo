import { describe, expect, it, vi } from 'vitest';
import { act, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../features/auth/authSlice';
import uiReducer from '../features/ui/uiSlice';
import { AppShell } from './AppShell';
import type { AuthUser } from '../types';

// Only the AUTH-002 block is under test; the rest of the frame is stubbed.
vi.mock('./SidebarNav', () => ({ SidebarNav: () => null }));
vi.mock('./Navbar', () => ({ Navbar: () => null }));
vi.mock('./RenameNotice', () => ({ RenameNotice: () => null }));
vi.mock('./VerificationRequiredDialog', () => ({
  VerificationRequiredDialog: () => <div role="dialog" aria-label="Verify your email to continue" />,
}));
vi.mock('../api/authApi', () => ({ me: vi.fn() }));

import { me } from '../api/authApi';

const USER: AuthUser = { userId: 'u1', email: 'a@b.co', organizationId: 'o1', roles: [], emailVerified: false };

function renderShell(user: AuthUser) {
  const store = configureStore({
    reducer: { auth: authReducer, ui: uiReducer },
    preloadedState: { auth: { user, status: 'authenticated' as const, error: null } },
  });
  render(
    <Provider store={store}>
      <MemoryRouter>
        <Routes>
          <Route element={<AppShell />}>
            <Route index element={<p>Page content</p>} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const block = () => screen.queryByRole('dialog', { name: 'Verify your email to continue' });

// AUTH-002 Screen 9: the app is blocked until the account is verified.
describe('AppShell verification block', () => {
  it('blocks an unverified user and lifts once the refreshed account is verified', async () => {
    vi.mocked(me).mockResolvedValueOnce({ ...USER, emailVerified: true });
    renderShell(USER);
    expect(block()).toBeInTheDocument();
    // Nothing behind the dialog: no page is rendered and the frame is inert.
    expect(screen.queryByText('Page content')).not.toBeInTheDocument();
    expect(document.querySelector('.so-shell')).toHaveAttribute('inert');

    // e.g. verified in another tab, then back to this one
    await act(async () => {
      window.dispatchEvent(new Event('focus'));
    });
    expect(me).toHaveBeenCalled();
    expect(block()).not.toBeInTheDocument();
    expect(screen.getByText('Page content')).toBeInTheDocument();
    expect(document.querySelector('.so-shell')).not.toHaveAttribute('inert');
  });

  it('does not block a verified user', () => {
    renderShell({ ...USER, emailVerified: true });
    expect(block()).not.toBeInTheDocument();
    expect(screen.getByText('Page content')).toBeInTheDocument();
  });
});
