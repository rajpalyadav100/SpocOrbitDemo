import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { ResetPasswordPage } from './ResetPasswordPage';

vi.mock('../../api/authApi', () => ({ validateResetToken: vi.fn(), resetPassword: vi.fn() }));

import { resetPassword, validateResetToken } from '../../api/authApi';

const TOKEN = 'Q2hhbmdlTWVQbGVhc2VUaGlzSXNBVGVzdFRva2VuMTIz';
const NETWORK = 'Network error. Check your connection and try again.';

function renderAt(path: string) {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/reset-password" element={<ResetPasswordPage />} />
          </Route>
          <Route path="/forgot-password" element={<p>Forgot screen</p>} />
          <Route path="/login" element={<p>Login screen</p>} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const NEW = /^New Password/;
const CONFIRM = /^Confirm New Password/;
const type = (label: RegExp, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const submit = () => fireEvent.click(screen.getByRole('button', { name: /update password|updating/i }));
const metRows = () => screen.getAllByRole('listitem').filter((li) => li.getAttribute('data-met') === 'true');

// FE-AUTH-RP-001 (token and submit behaviour carried over from UTH-001).
describe('ResetPasswordPage', () => {
  beforeEach(() => {
    vi.mocked(validateResetToken).mockReset();
    vi.mocked(resetPassword).mockReset();
  });

  it('shows the invalid-link state for a missing token without calling the API', () => {
    renderAt('/reset-password');
    expect(screen.getByRole('heading', { name: 'This link is invalid' })).toBeInTheDocument();
    expect(screen.queryByLabelText(/New Password/)).not.toBeInTheDocument();
    expect(validateResetToken).not.toHaveBeenCalled();
  });

  it('shows the expired state and Request a New Link goes to Forgot Password', async () => {
    vi.mocked(validateResetToken).mockResolvedValueOnce({ status: 'expired' });
    renderAt(`/reset-password?token=${TOKEN}`);

    expect(screen.getByText('Checking your reset link…')).toBeInTheDocument();
    expect(await screen.findByRole('heading', { name: 'Reset link has expired' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Back to Sign In' })).toHaveAttribute('href', '/login');

    fireEvent.click(screen.getByRole('link', { name: 'Request a New Link' }));
    expect(screen.getByText('Forgot screen')).toBeInTheDocument();
  });

  it('shows the invalid state for an already-used token and never renders the token', async () => {
    vi.mocked(validateResetToken).mockResolvedValueOnce({ status: 'invalid' });
    renderAt(`/reset-password?token=${TOKEN}`);

    expect(await screen.findByRole('heading', { name: 'This link is invalid' })).toBeInTheDocument();
    expect(document.body.textContent).not.toContain(TOKEN);
  });

  it('renders the approved sections with the masked email, validates, and shows success only after the API confirms', async () => {
    vi.mocked(validateResetToken).mockResolvedValueOnce({ status: 'valid', maskedEmail: 'ra****@example.com' });
    let confirmReset!: () => void;
    vi.mocked(resetPassword).mockReturnValueOnce(new Promise<void>((resolve) => (confirmReset = resolve)));
    renderAt(`/reset-password?token=${TOKEN}`);

    expect(await screen.findByRole('heading', { name: 'Create New Password' })).toBeInTheDocument();
    expect(screen.getByRole('banner')).toBeInTheDocument();
    expect(screen.getByRole('contentinfo')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Set a New Password');
    expect(screen.getByText('ra****@example.com')).toBeInTheDocument();
    expect(screen.queryByRole('textbox', { name: /email/i })).not.toBeInTheDocument();
    expect(screen.getByRole('img', { name: /SpocOrbit robot/ })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Password Requirements' })).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Need Help?' })).getByRole('link', { name: 'Contact Support' }),
    ).toHaveAttribute('href', '/contact');
    expect(
      within(screen.getByRole('region', { name: 'New to SpocOrbit?' })).getByRole('link', { name: 'Start Free Trial' }),
    ).toHaveAttribute('href', '/register');

    // Checklist: the upper+lower row needs both cases.
    const checklist = within(screen.getByRole('list', { name: 'Password requirements' }));
    expect(checklist.getAllByRole('listitem')).toHaveLength(4);
    type(NEW, 'abcdefgh');
    expect(metRows().map((li) => li.textContent)).toEqual([expect.stringContaining('At least 8 characters')]);
    type(NEW, 'Abcdefg1!');
    expect(checklist.getAllByRole('listitem').every((li) => li.getAttribute('data-met') === 'true')).toBe(true);

    type(CONFIRM, 'Different1!');
    submit();
    expect(screen.getByText('Passwords do not match.')).toBeInTheDocument();
    expect(resetPassword).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Show new password' }));
    expect(screen.getByLabelText(NEW)).toHaveAttribute('type', 'text');
    fireEvent.click(screen.getByRole('button', { name: 'Show confirm new password' }));
    expect(screen.getByLabelText(CONFIRM)).toHaveAttribute('type', 'text');

    type(CONFIRM, 'Abcdefg1!');
    submit();
    submit();
    expect(screen.getByRole('button', { name: 'Updating…' })).toBeDisabled();
    expect(resetPassword).toHaveBeenCalledTimes(1);
    expect(resetPassword).toHaveBeenCalledWith(TOKEN, 'Abcdefg1!', 'Abcdefg1!');
    expect(screen.queryByRole('heading', { name: 'Password updated' })).not.toBeInTheDocument();

    confirmReset();
    expect(await screen.findByRole('heading', { name: 'Password updated' })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('link', { name: 'Continue to Sign In' }));
    expect(screen.getByText('Login screen')).toBeInTheDocument();
  });

  it('keeps the form and allows a retry after a network error', async () => {
    vi.mocked(validateResetToken).mockResolvedValueOnce({ status: 'valid' });
    vi.mocked(resetPassword).mockRejectedValueOnce(new Error('offline'));
    renderAt(`/reset-password?token=${TOKEN}`);

    await screen.findByRole('heading', { name: 'Create New Password' });
    expect(screen.queryByText('Account Email')).not.toBeInTheDocument();
    type(NEW, 'Abcdefg1!');
    type(CONFIRM, 'Abcdefg1!');
    submit();

    await waitFor(() => expect(screen.getAllByText(NETWORK).length).toBeGreaterThan(0));
    expect(screen.queryByRole('heading', { name: 'Password updated' })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Update Password' })).toBeEnabled();
  });
});
