import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from './authSlice';
import { ResendVerificationPage } from './ResendVerificationPage';
import { VERIFY_MESSAGES } from './verificationMessages';

vi.mock('../../api/authApi', () => ({ resendVerification: vi.fn() }));

import { resendVerification } from '../../api/authApi';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  render(
    <Provider store={store}>
      <MemoryRouter>
        <ResendVerificationPage />
      </MemoryRouter>
    </Provider>,
  );
}

const submit = (email: string) => {
  fireEvent.change(screen.getByLabelText('Email address'), { target: { value: email } });
  fireEvent.click(screen.getByRole('button', { name: 'Resend Email' }));
};

// AUTH-002 Screen 6.
describe('ResendVerificationPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    vi.mocked(resendVerification).mockReset();
  });
  afterEach(() => {
    vi.useRealTimers();
  });

  it('sends once, shows generic feedback and counts the cooldown down', async () => {
    vi.mocked(resendVerification).mockResolvedValueOnce({ cooldownSeconds: 60 });
    renderPage();

    submit('rajpal@spocorbit.com');
    fireEvent.click(screen.getByRole('button', { name: /Sending|Resend Email/ }));

    expect(await screen.findByText('You can request a new verification email in 60 seconds.')).toBeInTheDocument();
    expect(resendVerification).toHaveBeenCalledTimes(1);
    expect(resendVerification).toHaveBeenCalledWith('rajpal@spocorbit.com');
    expect(screen.getAllByText(VERIFY_MESSAGES.acceptedGeneric).length).toBeGreaterThan(0);
    expect(screen.getByRole('button', { name: 'Resend Email' })).toBeDisabled();

    act(() => {
      vi.advanceTimersByTime(1000);
    });
    expect(screen.getByText('You can request a new verification email in 59 seconds.')).toBeInTheDocument();
  });

  it('shows the server rate-limit message and waits for Retry-After', async () => {
    vi.mocked(resendVerification).mockRejectedValueOnce({ response: { status: 429, headers: { 'retry-after': '30' }, data: {} } });
    renderPage();

    submit('rajpal@spocorbit.com');

    expect(await screen.findByRole('alert')).toHaveTextContent('Too many resend requests. Please wait 30 seconds and try again.');
    expect(screen.getByText('You can request a new verification email in 30 seconds.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Resend Email' })).toBeDisabled();
  });
});
