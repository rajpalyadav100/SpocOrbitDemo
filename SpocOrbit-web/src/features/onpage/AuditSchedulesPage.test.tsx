import { describe, it, expect, vi, beforeEach } from 'vitest';
import { screen } from '@testing-library/react';
import { AuditSchedulesPage } from './AuditSchedulesPage';
import { WID, website } from './crawlDiscovery.fixtures';
import { renderAt } from './auditSchedule/testRender';
import type { AuditSchedule } from '../../types/auditSchedule';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditScheduleApi', () => ({ listAuditSchedules: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { listAuditSchedules } from '../../api/auditScheduleApi';

const SID = '55555555-5555-4555-8555-555555555555';
const schedule = (over: Partial<AuditSchedule> = {}): AuditSchedule => ({
  id: SID, websiteId: WID, websiteName: 'demo.spocorbit.com', name: 'Nightly', frequency: 'Weekly', enabled: true, status: 'Active', timezone: 'UTC', dayOfWeek: 1, timeOfDay: '09:00',
  pageScope: 'All', selectedPages: [], nextRunAt: '2026-11-17T09:00:00Z', lastRunAt: '2026-11-10T09:00:00Z', lastRunStatus: 'Success', lastError: null, lastJobId: null,
  consecutiveFailures: 0, planPageLimit: 500, estimatedPages: 100, createdBy: null, createdAt: '2026-10-01T00:00:00Z', ...over,
});
const page = (items: AuditSchedule[]) => ({ items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1 });
const renderList = (roles?: string[]) => renderAt(<AuditSchedulesPage />, '/on-page-seo/audit-schedules', `/on-page-seo/audit-schedules?websiteId=${WID}`, roles);

describe('AuditSchedulesPage (FE-ON-013-F2.1, GAP-09)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(listAuditSchedules).mockReset();
  });

  // GAP-09: the list is read-only; changing the schedule happens on the On-Page SEO Settings page.
  it('lists the schedule read-only and sends changes to the Settings page', async () => {
    vi.mocked(listAuditSchedules).mockResolvedValue(page([schedule()]));
    renderList();

    expect(await screen.findByText('Weekly on Monday at 09:00')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Create Schedule' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Disable schedule Nightly' })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Change schedule Nightly in Settings' })).toHaveAttribute('href', `/on-page-seo/settings?websiteId=${WID}`);
  });

  it('shows the empty state with Create Schedule when none exists', async () => {
    vi.mocked(listAuditSchedules).mockResolvedValue(page([]));
    renderList();

    expect(await screen.findByText('No schedules configured')).toBeInTheDocument();
    expect(await screen.findByRole('link', { name: 'Create Schedule' })).toHaveAttribute('href', `/on-page-seo/settings?websiteId=${WID}`);
  });
});
