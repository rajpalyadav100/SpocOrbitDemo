import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { AuditRetentionPage } from './AuditRetentionPage';
import { WID, website } from './crawlDiscovery.fixtures';
import { renderAt } from './auditSchedule/testRender';
import type { ArPolicy } from '../../types/auditRetention';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditRetentionApi', () => ({ getRetentionPolicy: vi.fn(), saveRetentionPolicy: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getRetentionPolicy, saveRetentionPolicy } from '../../api/auditRetentionApi';

const policy: ArPolicy = {
  id: null, websiteId: null, source: 'PlanDefault', snapshotRetentionDays: 90, pageDataRetentionDays: 60, comparisonRetentionDays: 180, autoCleanupEnabled: false,
  planMaxDays: 365, minSnapshotDays: 30, minPageDataDays: 7, minComparisonDays: 30, updatedAt: null, updatedBy: null,
};
const renderPage = (roles?: string[]) => renderAt(<AuditRetentionPage />, '/on-page-seo/audit-retention', `/on-page-seo/audit-retention?websiteId=${WID}`, roles);

describe('AuditRetentionPage (FE-ON-013-F2.7)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getRetentionPolicy).mockReset().mockResolvedValue(policy);
    vi.mocked(saveRetentionPolicy).mockReset().mockResolvedValue({ ...policy, pageDataRetentionDays: 30 });
  });

  it('rejects a period above the plan maximum, and saves a shorter period only after confirmation', async () => {
    renderPage();
    const audit = await screen.findByLabelText('Audit retention period (days)');
    fireEvent.change(audit, { target: { value: '999' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Retention Settings' }));
    expect(await screen.findByText(/between 30 and 365/)).toBeInTheDocument();
    expect(saveRetentionPolicy).not.toHaveBeenCalled();

    fireEvent.change(audit, { target: { value: '90' } });
    fireEvent.change(screen.getByLabelText('Detailed page data retention (days)'), { target: { value: '30' } });
    fireEvent.click(screen.getByRole('button', { name: 'Save Retention Settings' }));
    expect(await screen.findByText(/archived or deleted the next time cleanup runs/)).toBeInTheDocument();
    expect(saveRetentionPolicy).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('button', { name: 'Save changes' }));
    await waitFor(() => expect(saveRetentionPolicy).toHaveBeenCalledWith(WID, { snapshotRetentionDays: 90, pageDataRetentionDays: 30, comparisonRetentionDays: 180, autoCleanupEnabled: false }));
  });

  it('shows an administrators-only message to a member and does not load the policy', async () => {
    renderPage(['Member']);

    expect(await screen.findByText(/available to organization owners and administrators only/)).toBeInTheDocument();
    expect(getRetentionPolicy).not.toHaveBeenCalled();
  });
});
