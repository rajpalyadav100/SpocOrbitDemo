import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { CreateOnPageReportPage } from './CreateOnPageReportPage';
import { renderAt } from '../auditSchedule/testRender';
import type { Website } from '../../../types/website';

vi.mock('../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../api/auditMonitoringApi', () => ({ listAuditHistory: vi.fn() }));
vi.mock('../../../api/onPageReportApi', () => ({
  listOnPageReportTypes: vi.fn(), getOnPageReportConfiguration: vi.fn(), validateOnPageReport: vi.fn(), createOnPageReport: vi.fn(),
}));
vi.mock('../../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));

import { listWebsites } from '../../../api/websitesApi';
import { listAuditHistory } from '../../../api/auditMonitoringApi';
import { createOnPageReport, getOnPageReportConfiguration, listOnPageReportTypes, validateOnPageReport } from '../../../api/onPageReportApi';

const WID = '11111111-1111-4111-8111-111111111111';
const site: Website = {
  id: WID, name: 'demo.spocorbit.com', url: 'https://demo.spocorbit.com', status: 'Active', verificationStatus: 'Verified', renderMode: 'Http',
  createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z',
};

describe('CreateOnPageReportPage', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([site]);
    vi.mocked(listAuditHistory).mockReset().mockResolvedValue({
      items: [{ snapshotId: 's1', auditId: 'a1', name: 'AUD-1', startedAt: null, completedAt: '2026-11-12T09:00:00Z' }], page: 1, pageSize: 50, totalCount: 1, totalPages: 1,
    } as never);
    vi.mocked(listOnPageReportTypes).mockReset().mockResolvedValue([
      { type: 'Custom', name: 'Custom Report', description: 'Pick sections', sections: ['summary'], defaultSections: [], formats: ['Pdf', 'Csv'] },
    ]);
    vi.mocked(getOnPageReportConfiguration).mockReset().mockResolvedValue({
      entitled: true, sections: [{ key: 'summary', name: 'Summary' }], formats: ['Pdf', 'Csv'], severities: ['Critical', 'High', 'Medium', 'Low'], maxSectionRows: 500, retentionDays: 30,
    });
    vi.mocked(validateOnPageReport).mockReset().mockResolvedValue({ valid: true, reportType: 'Custom', sections: ['summary'], format: 'Pdf', auditRunId: 's1', crawlJobId: 'j1', ruleSetVersion: '1', warnings: [] });
    vi.mocked(createOnPageReport).mockReset().mockResolvedValue({ id: 'r1' } as never);
  });

  it('blocks a custom report with no section, then validates and creates it with an idempotency key', async () => {
    renderAt(<CreateOnPageReportPage />, '/on-page-seo/reports/new', `/on-page-seo/reports/new?websiteId=${WID}`);

    fireEvent.change(await screen.findByLabelText('Report name'), { target: { value: 'Nov report' } });
    await waitFor(() => expect(screen.getByLabelText('Audit run')).toHaveValue('s1'));
    fireEvent.click(screen.getByRole('button', { name: 'Generate Report' }));

    expect(await screen.findByText('Select at least one section.')).toBeInTheDocument();
    expect(createOnPageReport).not.toHaveBeenCalled();

    fireEvent.click(screen.getByLabelText('Summary'));
    fireEvent.click(screen.getByRole('button', { name: 'Generate Report' }));

    await waitFor(() => expect(createOnPageReport).toHaveBeenCalledWith(
      { websiteId: WID, auditRunId: 's1', name: 'Nov report', reportType: 'Custom', sections: ['summary'], format: 'Pdf', severity: undefined, category: undefined }, 'test-key',
    ));
    expect(validateOnPageReport).toHaveBeenCalledTimes(1);
  });
});
