import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { AuditNotificationsPage } from './AuditNotificationsPage';
import { WID, website } from './crawlDiscovery.fixtures';
import { renderAt } from './auditSchedule/testRender';
import type { AnPreferences } from '../../types/auditNotification';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditNotificationApi', () => ({ getAuditNotificationPreferences: vi.fn(), saveAuditNotificationPreferences: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getAuditNotificationPreferences, saveAuditNotificationPreferences } from '../../api/auditNotificationApi';

const prefs: AnPreferences = {
  emailEnabled: true, inAppEnabled: true, auditCompleted: true, auditPartial: true, auditFailed: true, newIssues: true, resolvedIssues: false, regressedIssues: true,
  scheduledRun: false, weeklySummary: true,
};
const renderPage = (roles?: string[]) => renderAt(<AuditNotificationsPage />, '/on-page-seo/audit-notifications', `/on-page-seo/audit-notifications?websiteId=${WID}`, roles);

describe('AuditNotificationsPage (FE-ON-013-F2.5)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getAuditNotificationPreferences).mockReset().mockResolvedValue(prefs);
    vi.mocked(saveAuditNotificationPreferences).mockReset().mockResolvedValue({ ...prefs, resolvedIssues: true });
  });

  it('loads the preferences and saves a changed one', async () => {
    renderPage();

    expect(await screen.findByLabelText('Audit completed')).toBeChecked();
    expect(screen.getByLabelText('Issues resolved')).not.toBeChecked();
    fireEvent.click(screen.getByLabelText('Issues resolved'));
    fireEvent.click(screen.getByRole('button', { name: 'Save Preferences' }));

    await waitFor(() => expect(saveAuditNotificationPreferences).toHaveBeenCalledWith({ ...prefs, resolvedIssues: true }));
  });

  it('disables the event rows while email notifications are off', async () => {
    renderPage();
    fireEvent.click(await screen.findByLabelText('Enable email notifications'));

    expect(screen.getByLabelText('Audit completed')).toBeDisabled();
    expect(screen.getByLabelText('Enable in-app notifications')).toBeEnabled();
    // GAP-02: the hint describes the switch instead of being part of its name.
    expect(screen.getByLabelText('Enable in-app notifications')).toHaveAccessibleDescription(/not shown anywhere yet/);
  });
});
