import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import uiReducer from '../ui/uiSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { MaintenancePage } from './MaintenancePage';
import type { MaintenanceInfo } from '../../types';

vi.mock('../../api/systemApi', () => ({
  getSystemStatus: vi.fn(),
  subscribeToMaintenanceNotification: vi.fn(),
}));

import { getSystemStatus, subscribeToMaintenanceNotification } from '../../api/systemApi';

const ACTIVE: MaintenanceInfo = {
  active: true,
  startsAtUtc: '2026-11-23T16:30:00Z',
  endsAtUtc: '2026-11-23T18:00:00Z',
  timeZone: 'Asia/Kolkata',
};

function renderPage(info: MaintenanceInfo | null = ACTIVE, entry = '/maintenance') {
  const store = configureStore({
    reducer: { auth: authReducer, ui: uiReducer },
    preloadedState: { ui: { sidebarOpen: false, maintenance: { info, status: 'ready' as const, error: null } } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[entry]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/maintenance" element={<MaintenancePage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const page = () => within(document.querySelector('.so-mnt') as HTMLElement);

// FE-MNT-001
describe('MaintenancePage', () => {
  beforeEach(() => {
    vi.mocked(getSystemStatus).mockReset();
    vi.mocked(subscribeToMaintenanceNotification).mockReset();
    window.sessionStorage.clear();
  });

  it('renders the approved content, the configured schedule and an unavailable trial CTA', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('We’re Under Maintenance');
    expect(page().getAllByRole('heading', { level: 2 }).map((h) => h.textContent)).toEqual([
      'Expected Downtime',
      'Estimated Duration',
      'What’s Happening?',
      'Grow with SpocOrbit',
    ]);
    expect(page().getAllByRole('heading', { level: 3 }).map((h) => h.textContent)).toEqual([
      'Better Performance',
      'Enhanced Security',
      'New Improvements',
    ]);
    expect(screen.getByText(/10:00 PM – 11:30 PM \(IST\)/)).toBeInTheDocument();
    expect(screen.getByText('~ 1 hour 30 minutes')).toBeInTheDocument();
    expect(page().getByRole('button', { name: /Start Free Trial/ })).toHaveAttribute('aria-disabled', 'true');
    expect(page().queryByRole('link', { name: /Start Free Trial/ })).not.toBeInTheDocument();
    expect(screen.getByRole('banner')).toBeInTheDocument();
    expect(screen.getByRole('contentinfo')).toBeInTheDocument();
  });

  it('shows fallbacks when the schedule is not available', () => {
    renderPage(null);
    expect(screen.getByText('Schedule to be confirmed')).toBeInTheDocument();
    expect(screen.getByText('To be confirmed')).toBeInTheDocument();
  });

  it('checks status once for repeated clicks and offers a way back when services are restored', async () => {
    vi.mocked(getSystemStatus).mockResolvedValue({ maintenance: { active: false }, serverTimeUtc: '2026-11-23T18:05:00Z' });
    renderPage(ACTIVE, '/maintenance?from=/dashboard');

    const button = screen.getByRole('button', { name: 'Check System Status' });
    fireEvent.click(button);
    fireEvent.click(button);
    expect(screen.getByRole('button', { name: 'Checking…' })).toBeDisabled();
    expect(getSystemStatus).toHaveBeenCalledTimes(1);

    expect(await screen.findByText('Good news! SpocOrbit services have been restored.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Continue to SpocOrbit' })).toHaveAttribute('href', '/dashboard');
    expect(page().getByRole('link', { name: /Start Free Trial/ })).toHaveAttribute('href', '/register');
  });

  it('shows a generic message when the status check fails', async () => {
    vi.mocked(getSystemStatus).mockRejectedValue(new Error('Network Error'));
    renderPage();

    fireEvent.click(screen.getByRole('button', { name: 'Check System Status' }));
    expect(await screen.findByText('We couldn’t reach the status service. Please try again in a moment.')).toBeInTheDocument();
  });

  it('validates the email before registering for a notification', () => {
    renderPage();
    fireEvent.click(screen.getByRole('button', { name: /Notify Me When It’s Back/ }));
    const dialog = within(screen.getByRole('dialog'));

    fireEvent.change(dialog.getByLabelText('Email address'), { target: { value: 'not-an-email' } });
    fireEvent.click(dialog.getByRole('button', { name: 'Notify Me' }));

    expect(dialog.getByText('Enter a valid email address.')).toBeInTheDocument();
    expect(subscribeToMaintenanceNotification).not.toHaveBeenCalled();
  });

  it('confirms only after the backend accepts the registration', async () => {
    vi.mocked(subscribeToMaintenanceNotification).mockResolvedValue({ message: null });
    renderPage();
    fireEvent.click(screen.getByRole('button', { name: /Notify Me When It’s Back/ }));
    const dialog = within(screen.getByRole('dialog'));

    fireEvent.change(dialog.getByLabelText('Email address'), { target: { value: 'me@example.com' } });
    fireEvent.click(dialog.getByRole('button', { name: 'Notify Me' }));

    expect(await dialog.findByText('Thanks! We’ll email you as soon as SpocOrbit is back.')).toBeInTheDocument();
    expect(subscribeToMaintenanceNotification).toHaveBeenCalledWith('me@example.com');
  });

  it('shows the error when registration fails', async () => {
    vi.mocked(subscribeToMaintenanceNotification).mockRejectedValue(new Error('Too many requests.'));
    renderPage();
    fireEvent.click(screen.getByRole('button', { name: /Notify Me When It’s Back/ }));
    const dialog = within(screen.getByRole('dialog'));

    fireEvent.change(dialog.getByLabelText('Email address'), { target: { value: 'me@example.com' } });
    fireEvent.click(dialog.getByRole('button', { name: 'Notify Me' }));

    await waitFor(() => expect(dialog.getByRole('alert')).toHaveTextContent('Too many requests.'));
    expect(dialog.queryByText(/We’ll email you/)).not.toBeInTheDocument();
  });
});
