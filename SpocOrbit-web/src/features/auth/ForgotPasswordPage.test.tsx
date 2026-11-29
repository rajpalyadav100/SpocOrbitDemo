import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { ForgotPasswordPage } from './ForgotPasswordPage';

vi.mock('../../api/authApi', () => ({ forgotPassword: vi.fn() }));

import { forgotPassword } from '../../api/authApi';

const GENERIC = 'If an account exists for this email address, a password reset link will be sent.';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/forgot-password']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/forgot-password" element={<ForgotPasswordPage />} />
          </Route>
          <Route path="/login" element={<p>Login screen</p>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const emailInput = () => screen.getByLabelText(/work email/i);
const submit = () => fireEvent.click(screen.getByRole('button', { name: /send reset link|sending/i }));

// FE-AUTH-FP-001 (form behaviour carried over from UTH-001).
describe('ForgotPasswordPage', () => {
  beforeEach(() => vi.mocked(forgotPassword).mockReset());

  it('renders inside the shared public layout with the approved sections and links', () => {
    renderPage();

    expect(screen.getByRole('banner')).toBeInTheDocument();
    expect(screen.getByRole('contentinfo')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Forgot Your Password?');
    expect(screen.getByRole('img', { name: /SpocOrbit robot/ })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'How It Works?' })).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Still Need Help?' })).getByRole('link', { name: 'Contact Support' }),
    ).toHaveAttribute('href', '/contact');
    expect(
      within(screen.getByRole('region', { name: 'New to SpocOrbit?' })).getByRole('link', { name: 'Start Free Trial' }),
    ).toHaveAttribute('href', '/register');
  });

  it('validates required and well-formed email before calling the API', () => {
    renderPage();
    submit();
    expect(screen.getByText('Email is required.')).toBeInTheDocument();

    fireEvent.change(emailInput(), { target: { value: 'not-an-email' } });
    submit();
    expect(screen.getByText('Enter a valid email address.')).toBeInTheDocument();
    expect(emailInput()).toHaveAttribute('aria-invalid', 'true');
    expect(forgotPassword).not.toHaveBeenCalled();
  });

  it('shows loading, blocks repeat submits, then a generic confirmation that does not echo the email', async () => {
    let accept = () => {};
    vi.mocked(forgotPassword).mockReturnValueOnce(
      new Promise<void>((resolve) => {
        accept = () => resolve();
      }),
    );
    renderPage();

    fireEvent.change(emailInput(), { target: { value: ' ada@example.com ' } });
    submit();
    submit();

    expect(screen.getByRole('button', { name: 'Sending…' })).toBeDisabled();
    expect(forgotPassword).toHaveBeenCalledTimes(1);
    expect(forgotPassword).toHaveBeenCalledWith('ada@example.com');

    accept();
    expect(await screen.findByText(GENERIC)).toBeInTheDocument();
    expect(screen.queryByText(/ada@example\.com/)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('link', { name: 'Sign In' }));
    expect(screen.getByText('Login screen')).toBeInTheDocument();
  });

  it('resends to the same address and shows the backend rate-limit message', async () => {
    vi.mocked(forgotPassword)
      .mockResolvedValueOnce(undefined)
      .mockRejectedValueOnce({ response: { status: 429, data: {}, headers: { 'retry-after': '60' } } });
    renderPage();

    fireEvent.change(emailInput(), { target: { value: 'ada@example.com' } });
    submit();
    fireEvent.click(await screen.findByRole('button', { name: 'Resend Link' }));

    await waitFor(() =>
      expect(screen.getByRole('alert')).toHaveTextContent('Too many attempts. Please wait 60 seconds and try again.'),
    );
    expect(forgotPassword).toHaveBeenCalledTimes(2);
    expect(forgotPassword).toHaveBeenLastCalledWith('ada@example.com');
  });

  it('shows a safe error and stays on the form when the request fails', async () => {
    vi.mocked(forgotPassword).mockRejectedValueOnce({ response: { status: 500, data: {}, headers: {} } });
    renderPage();

    fireEvent.change(emailInput(), { target: { value: 'ada@example.com' } });
    submit();

    await waitFor(() =>
      expect(screen.getByRole('alert')).toHaveTextContent('Unable to send reset link. Please try again.'),
    );
    expect(screen.queryByText(GENERIC)).not.toBeInTheDocument();
    expect(emailInput()).toBeInTheDocument();
  });
});
