import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { RegisterPage } from './RegisterPage';
import { REGISTER_ERRORS } from './registerErrors';

vi.mock('../../api/authApi', () => ({ register: vi.fn(), externalLoginUrl: vi.fn() }));

import { register } from '../../api/authApi';

function renderRegister() {
  const store = configureStore({ reducer: { auth: authReducer } });
  render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/register']}>
        <Routes>
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/verify-email" element={<p>Check email screen</p>} />
          <Route path="/dashboard" element={<p>Dashboard</p>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const type = (label: RegExp, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const submit = () => fireEvent.click(screen.getByRole('button', { name: /create free account/i }));

function fillRequired(password = 'Secret-pass1') {
  type(/full name/i, '  Ada Lovelace ');
  type(/work email/i, ' ada@acme.io ');
  type(/^password/i, password);
}

// FE-REG-001: Sign Up page — validation, registration request, verification routing and duplicate email.
describe('RegisterPage', () => {
  beforeEach(() => {
    vi.mocked(register).mockReset();
  });

  it('shows required-field errors and does not call the API', () => {
    renderRegister();
    submit();

    expect(screen.getByText('Full name is required.')).toBeInTheDocument();
    expect(screen.getByText('Work email is required.')).toBeInTheDocument();
    expect(screen.getByText('Password is required.')).toBeInTheDocument();
    expect(screen.getByLabelText(/full name/i)).toHaveAttribute('aria-invalid', 'true');
    expect(register).not.toHaveBeenCalled();
  });

  it('blocks a password that does not meet the policy', () => {
    renderRegister();
    fillRequired('weakpass');
    submit();

    expect(screen.getByText(/password must:.*uppercase letter/i)).toBeInTheDocument();
    expect(register).not.toHaveBeenCalled();
  });

  it.each([
    ['', false, "Ada Lovelace's Workspace", 'Check email screen'],
    ['Acme', true, 'Acme', 'Dashboard'],
  ])('company "%s" (emailVerified=%s) sends trimmed values and routes by verification state', async (company, emailVerified, organizationName, destination) => {
    vi.mocked(register).mockResolvedValueOnce({ userId: 'u1', email: 'ada@acme.io', organizationId: 'o1', roles: [], emailVerified });
    renderRegister();
    fillRequired();
    type(/company/i, company);
    submit();

    expect(await screen.findByText(destination)).toBeInTheDocument();
    expect(register).toHaveBeenCalledWith({
      displayName: 'Ada Lovelace',
      email: 'ada@acme.io',
      organizationName,
      password: 'Secret-pass1',
    });
  });

  it('sends one request and shows the loading state on repeated clicks', () => {
    vi.mocked(register).mockReturnValueOnce(new Promise(() => {}));
    renderRegister();
    fillRequired();
    submit();
    fireEvent.submit(screen.getByRole('button', { name: /creating account/i }));

    expect(screen.getByRole('button', { name: /creating account/i })).toBeDisabled();
    expect(register).toHaveBeenCalledTimes(1);
  });

  it('explains an already registered email with Sign In and reset links', async () => {
    vi.mocked(register).mockRejectedValueOnce({ isAxiosError: true, response: { status: 409 } });
    renderRegister();
    fillRequired();
    submit();

    expect(await screen.findByText(new RegExp(REGISTER_ERRORS.emailTaken))).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/login');
    expect(screen.getByRole('link', { name: 'reset your password' })).toHaveAttribute('href', '/forgot-password');
    expect(screen.getByRole('button', { name: /create free account/i })).toBeEnabled();
  });
});
