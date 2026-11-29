import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen } from '@testing-library/react';
import { AuditNotificationHistoryPage } from './AuditNotificationHistoryPage';
import { WID, website } from './crawlDiscovery.fixtures';
import { renderAt } from './auditSchedule/testRender';
import type { AnHistoryItem } from '../../types/auditNotification';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditNotificationApi', () => ({ listNotificationHistory: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { listNotificationHistory } from '../../api/auditNotificationApi';

const item: AnHistoryItem = {
  id: '66666666-6666-4666-8666-666666666666', websiteId: WID, userId: '88888888-8888-4888-8888-888888888888', eventType: 'AuditFailed', status: 'Failed', attempts: 3,
  error: 'Mailbox full', retryPending: false, sentAt: null, createdAt: '2026-11-10T09:00:00Z',
};
const renderPage = (roles?: string[]) => renderAt(<AuditNotificationHistoryPage />, '/on-page-seo/audit-notifications/history', `/on-page-seo/audit-notifications/history?websiteId=${WID}`, roles);

describe('AuditNotificationHistoryPage (FE-ON-013-F2.6)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(listNotificationHistory).mockReset().mockResolvedValue({ items: [item], page: 1, pageSize: 10, totalCount: 1, totalPages: 1 });
  });

  it('lists deliveries with a text status and shows the failure in the detail, with no retry button', async () => {
    renderPage();

    expect(await screen.findByText('Audit Failed')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /View details of Audit Failed notification/ }));

    expect(await screen.findByText(/Delivery failed: Mailbox full/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /retry/i })).not.toBeInTheDocument();
  });

  it('shows an administrators-only message to a member', async () => {
    renderPage(['Member']);

    expect(await screen.findByText(/available to organization owners and administrators only/)).toBeInTheDocument();
    expect(listNotificationHistory).not.toHaveBeenCalled();
  });
});
