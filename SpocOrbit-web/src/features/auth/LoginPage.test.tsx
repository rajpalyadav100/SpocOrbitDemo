import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes, type MemoryRouterProps } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { LoginPage } from './LoginPage';
import { LOGIN_ERRORS } from './loginErrors';
import type { AuthUser } from '../../types';

vi.mock('../../api/authApi', () => ({
  login: vi.fn(),
  register: vi.fn(),
  me: vi.fn(),
  logout: vi.fn(),
  externalLoginUrl: vi.fn(),
}));

import { login } from '../../api/authApi';

// GAP-19: react-router-dom doesn't export InitialEntry; derive it from MemoryRouter's props.
type InitialEntry = NonNullable<MemoryRouterProps['initialEntries']>[number];

const USER: AuthUser = { userId: 'u1', email: 'ada@example.com', organizationId: 'o1', roles: [] };

function renderLogin(entry: InitialEntry = '/login', signedIn = false) {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: signedIn ? { auth: { user: USER, status: 'authenticated' as const, error: null } } : undefined,
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[entry]}>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/forgot-password" element={<p>Forgot screen</p>} />
          <Route path="/dashboard" element={<p>Dashboard</p>} />
          <Route path="/websites" element={<p>Websites</p>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

function fillAndSubmit(email: string, password: string) {
  fireEvent.change(screen.getByLabelText('Work Email'), { target: { value: email } });
  fireEvent.change(screen.getByLabelText('Password'), { target: { value: password } });
  fireEvent.click(screen.getByRole('button', { name: 'Sign In' }));
}

// UTH-001 Screen 1, rebuilt for FE-LOGIN-001.
describe('LoginPage', () => {
  beforeEach(() => {
    vi.mocked(login).mockReset();
    localStorage.clear();
  });

  it('opens Forgot Password from the Forgot password? link', () => {
    renderLogin();
    fireEvent.click(screen.getByRole('link', { name: 'Forgot password?' }));
    expect(screen.getByText('Forgot screen')).toBeInTheDocument();
  });

  it('shows required and email-format errors without calling the API', () => {
    renderLogin();
    fireEvent.click(screen.getByRole('button', { name: 'Sign In' }));
    expect(screen.getByText('Email is required.')).toBeInTheDocument();
    expect(screen.getByText('Password is required.')).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Work Email'), { target: { value: 'not-an-email' } });
    fireEvent.click(screen.getByRole('button', { name: 'Sign In' }));
    expect(screen.getByText('Enter a valid email address.')).toBeInTheDocument();
    expect(login).not.toHaveBeenCalled();
  });

  it('signs in with the trimmed email and untouched password, and Remember me keeps only the email', async () => {
    vi.mocked(login).mockResolvedValueOnce(USER);
    renderLogin();

    fireEvent.click(screen.getByLabelText('Remember me'));
    fillAndSubmit('  ada@example.com ', ' Secret1! ');

    expect(await screen.findByText('Dashboard')).toBeInTheDocument();
    expect(login).toHaveBeenCalledWith('ada@example.com', ' Secret1! ');
    await waitFor(() => expect(localStorage.getItem('spocorbit.auth.rememberedEmail')).toBe('ada@example.com'));
    expect(JSON.stringify(localStorage)).not.toContain('Secret1!');
  });

  it('sends one request on a double submit', () => {
    vi.mocked(login).mockReturnValue(new Promise(() => {}));
    renderLogin();
    fillAndSubmit('ada@example.com', 'Secret1!');
    fireEvent.submit(screen.getByRole('button', { name: /Sign/ }).closest('form')!);
    expect(login).toHaveBeenCalledTimes(1);
    expect(screen.getByRole('button', { name: 'Signing in…' })).toBeDisabled();
  });

  it('shows a friendly message for invalid credentials', async () => {
    vi.mocked(login).mockRejectedValueOnce({ isAxiosError: true, response: { status: 401 } });
    renderLogin();
    fillAndSubmit('ada@example.com', 'wrong');
    expect(await screen.findByRole('alert')).toHaveTextContent(LOGIN_ERRORS.invalidCredentials);
  });

  it('returns to the page the user came from after signing in', async () => {
    vi.mocked(login).mockResolvedValueOnce(USER);
    renderLogin({ pathname: '/login', state: { from: { pathname: '/websites', search: '', hash: '' } } });
    fillAndSubmit('ada@example.com', 'Secret1!');
    expect(await screen.findByText('Websites')).toBeInTheDocument();
  });

  it('sends signed-in visitors to the dashboard', () => {
    renderLogin('/login', true);
    expect(screen.getByText('Dashboard')).toBeInTheDocument();
  });

  it('offers Google, Microsoft and GitHub and explains a failed social sign-in', () => {
    renderLogin('/login?error=oauth_state');
    expect(screen.getByRole('button', { name: 'Continue with Google' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Continue with Microsoft' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Continue with GitHub' })).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('Social sign-in was cancelled');
    expect(screen.getByRole('link', { name: 'Sign Up Free' })).toHaveAttribute('href', '/register');
  });
});
