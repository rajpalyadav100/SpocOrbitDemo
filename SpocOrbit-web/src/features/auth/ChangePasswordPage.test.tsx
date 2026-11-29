import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { ChangePasswordPage } from './ChangePasswordPage';

vi.mock('../../api/authApi', () => ({ changePassword: vi.fn() }));

import { changePassword } from '../../api/authApi';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/settings/password']}>
        <Routes>
          <Route path="/settings/password" element={<ChangePasswordPage />} />
          <Route path="/login" element={<p>Login screen</p>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
  return store;
}

const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });

function fillValidForm() {
  type('Current password', 'Old-pass1');
  type('New password', 'Newpass1!');
  type('Confirm new password', 'Newpass1!');
  fireEvent.click(screen.getByRole('button', { name: 'Update Password' }));
}

// UTH-001 Screens 9 + 10.
describe('ChangePasswordPage', () => {
  beforeEach(() => vi.mocked(changePassword).mockReset());

  it('requires all fields and the password policy before calling the API', () => {
    renderPage();
    type('New password', 'short');
    fireEvent.click(screen.getByRole('button', { name: 'Update Password' }));

    expect(screen.getByText('Current password is required.')).toBeInTheDocument();
    expect(screen.getByText('Password does not meet all requirements.')).toBeInTheDocument();
    expect(screen.getByText('Please confirm your new password.')).toBeInTheDocument();
    expect(changePassword).not.toHaveBeenCalled();
  });

  it('shows an incorrect current password as a field error', async () => {
    vi.mocked(changePassword).mockRejectedValueOnce({
      response: { status: 422, data: { errors: { currentPassword: ['Wrong password.'] } }, headers: {} },
    });
    renderPage();
    fillValidForm();

    expect(await screen.findByText('Current password is incorrect.', { selector: '.so-field-error' })).toBeInTheDocument();
    expect(screen.getByLabelText('Current password')).toHaveAttribute('aria-invalid', 'true');
    expect(screen.queryByRole('heading', { name: 'Password changed successfully!' })).not.toBeInTheDocument();
  });

  it('shows the success screen after the API confirms, without sending a user id', async () => {
    vi.mocked(changePassword).mockResolvedValueOnce({ sessionRevoked: false });
    renderPage();
    fillValidForm();

    expect(await screen.findByRole('heading', { name: 'Password changed successfully!' })).toBeInTheDocument();
    expect(changePassword).toHaveBeenCalledWith('Old-pass1', 'Newpass1!', 'Newpass1!');
    expect(screen.getByRole('link', { name: 'Back to Dashboard' })).toHaveAttribute('href', '/dashboard');
  });

  it('sends the user to sign in when the backend revoked the session', async () => {
    vi.mocked(changePassword).mockResolvedValueOnce({ sessionRevoked: true });
    const store = renderPage();
    fillValidForm();

    expect(await screen.findByText('Login screen')).toBeInTheDocument();
    expect(store.getState().auth.user).toBeNull();
  });
});
