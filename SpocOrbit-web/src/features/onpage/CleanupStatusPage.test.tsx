import { describe, it, expect, vi, beforeEach } from 'vitest';
import { screen } from '@testing-library/react';
import { CleanupStatusPage } from './CleanupStatusPage';
import { WID, website } from './crawlDiscovery.fixtures';
import { renderAt } from './auditSchedule/testRender';
import type { ArCleanupStatus } from '../../types/auditRetention';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditRetentionApi', () => ({ getCleanupStatus: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getCleanupStatus } from '../../api/auditRetentionApi';

const status = (over: Partial<ArCleanupStatus> = {}): ArCleanupStatus => ({
  autoCleanupEnabled: true, nextRunAt: '2026-11-16T02:00:00Z', eligiblePages: 12, eligibleComparisons: 3, eligibleSnapshots: 1,
  lastRun: { id: '77777777-7777-4777-8777-777777777777', websiteId: null, status: 'Completed', attempts: 1, startedAt: '2026-11-09T02:00:00Z', completedAt: '2026-11-09T02:05:00Z', pagesPurged: 140, comparisonsDeleted: 5, snapshotsArchived: 30, error: null },
  ...over,
});
const renderPage = (roles?: string[]) => renderAt(<CleanupStatusPage />, '/on-page-seo/audit-retention/cleanup-status', `/on-page-seo/audit-retention/cleanup-status?websiteId=${WID}`, roles);

describe('CleanupStatusPage (FE-ON-013-F2.8)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCleanupStatus).mockReset();
  });

  it('shows only the counts the backend returned, with a text status for the last run', async () => {
    vi.mocked(getCleanupStatus).mockResolvedValue(status());
    renderPage();

    expect(await screen.findByText('Eligible Pages')).toBeInTheDocument();
    expect(screen.getByText('140', { selector: '.so-am__metric-value' })).toBeInTheDocument();
    expect(screen.getByText(/Completed/)).toBeInTheDocument();
  });

  it('shows the empty state when nothing has run and nothing is eligible', async () => {
    vi.mocked(getCleanupStatus).mockResolvedValue(status({ lastRun: null, eligiblePages: 0, eligibleComparisons: 0, eligibleSnapshots: 0 }));
    renderPage();

    expect(await screen.findByText('No records are currently eligible for cleanup.')).toBeInTheDocument();
    expect(screen.getByText('No cleanup yet')).toBeInTheDocument();
  });
});
