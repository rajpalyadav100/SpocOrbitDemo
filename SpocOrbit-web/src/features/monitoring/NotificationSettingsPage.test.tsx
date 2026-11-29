import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { NotificationSettingsPage } from './NotificationSettingsPage';

vi.mock('../../api/reportsApi', () => ({
  getNotificationPreference: vi.fn(),
  updateNotificationPreference: vi.fn(),
}));

import { getNotificationPreference, updateNotificationPreference } from '../../api/reportsApi';

function renderPage() {
  return render(
    <MemoryRouter>
      <NotificationSettingsPage />
    </MemoryRouter>,
  );
}

describe('NotificationSettingsPage (FE-UI-016)', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(getNotificationPreference).mockResolvedValue({ weeklyReportEnabled: true, criticalAlertsEnabled: false });
  });

  it('shows breadcrumb, heading and loaded preference values', async () => {
    renderPage();
    const boxes = await screen.findAllByRole('checkbox');
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Notification settings' })).toBeInTheDocument();
    expect(boxes[0]).toBeChecked();
    expect(boxes[1]).not.toBeChecked();
  });

  it('saves the toggled values with an unchanged payload', async () => {
    vi.mocked(updateNotificationPreference).mockResolvedValue({ weeklyReportEnabled: true, criticalAlertsEnabled: true });
    renderPage();
    const boxes = await screen.findAllByRole('checkbox');
    fireEvent.click(boxes[1]);
    fireEvent.click(screen.getByRole('button', { name: 'Save preferences' }));
    await waitFor(() => expect(updateNotificationPreference).toHaveBeenCalledWith({ weeklyReportEnabled: true, criticalAlertsEnabled: true }));
    expect(await screen.findByRole('button', { name: 'Saved!' })).toBeInTheDocument();
  });

  it('shows the error alert when save fails', async () => {
    vi.mocked(updateNotificationPreference).mockRejectedValue(new Error('boom'));
    renderPage();
    await screen.findAllByRole('checkbox');
    fireEvent.click(screen.getByRole('button', { name: 'Save preferences' }));
    expect(await screen.findByRole('alert')).toBeInTheDocument();
  });
});
