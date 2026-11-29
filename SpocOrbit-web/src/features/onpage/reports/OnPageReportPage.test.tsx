import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { OnPageReportPage } from './OnPageReportPage';
import type { OprPreview, OprReport, OprStatusInfo } from '../../../types/onPageReport';

vi.mock('../../../api/onPageReportApi', () => ({
  getOnPageReport: vi.fn(), getOnPageReportStatus: vi.fn(), getOnPageReportPreview: vi.fn(), listOnPageReportTypes: vi.fn(), createOnPageReport: vi.fn(),
}));
vi.mock('../../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));

import { getOnPageReport, getOnPageReportPreview, getOnPageReportStatus, listOnPageReportTypes } from '../../../api/onPageReportApi';

const report: OprReport = {
  id: 'r1', websiteId: 'w1', name: 'Nov 2026 audit report', reportType: 'FullOnPage', auditRunId: 'a1', format: 'Pdf', status: 'Processing', progressPercent: 42,
  requestedAt: '2026-11-12T09:24:00Z', startedAt: null, completedAt: null, requestedBy: 'u1', requestedByName: 'Sam', sections: ['summary', 'performance'], file: null, error: null,
};
const info = (over: Partial<OprStatusInfo>): OprStatusInfo => ({ id: 'r1', status: 'Processing', progressPercent: 42, requestedAt: report.requestedAt, startedAt: null, completedAt: null, error: null, attempts: 1, history: [], ...over });

const preview: OprPreview = {
  schemaVersion: 1, reportId: 'r1', name: report.name, reportType: 'FullOnPage', format: 'Pdf', websiteName: 'demo.spocorbit.com', websiteUrl: 'https://demo.spocorbit.com',
  audit: { auditRunId: 'a1', crawlJobId: 'j1', auditName: 'AUD-1', auditDate: '2026-11-12T09:00:00Z', ruleSetVersion: '2026.4', crawlScope: 'Whole site', pagesCrawled: 1248 },
  generatedAt: '2026-11-12T09:30:00Z', isPartial: true,
  sections: [
    {
      key: 'summary', name: 'Summary', status: 'Partial', reason: 'Scores are unavailable for this audit.', rowCount: 1, totalRows: 1,
      data: { websiteName: 'demo.spocorbit.com', websiteUrl: 'https://demo.spocorbit.com', auditRunId: 'a1', auditDate: '2026-11-12T09:00:00Z', crawlScope: 'Whole site', pagesCrawled: 1248, totalIssues: 128,
        severity: { critical: 0, high: 14, medium: 56, low: 52 }, overallScore: null, categoryScores: [], keyRecommendations: [], limitations: [] },
    },
    { key: 'performance', name: 'Performance', status: 'Unavailable', reason: 'No performance audit exists for this crawl.', rowCount: 0, totalRows: 0, data: null },
  ],
};

function renderPage() {
  return render(
    <MemoryRouter initialEntries={['/on-page-seo/reports/r1?websiteId=w1']}>
      <Routes><Route path="/on-page-seo/reports/:reportId" element={<OnPageReportPage />} /></Routes>
    </MemoryRouter>,
  );
}

describe('OnPageReportPage', () => {
  beforeEach(() => {
    vi.mocked(getOnPageReport).mockReset().mockResolvedValue(report);
    vi.mocked(getOnPageReportStatus).mockReset();
    vi.mocked(getOnPageReportPreview).mockReset().mockResolvedValue(preview);
    vi.mocked(listOnPageReportTypes).mockReset().mockResolvedValue([]);
  });

  it('shows the progress view with the server percentage while the report is processing', async () => {
    vi.mocked(getOnPageReportStatus).mockResolvedValue(info({}));
    renderPage();

    const bar = await screen.findByRole('progressbar', { name: 'Report generation' });
    expect(bar).toHaveAttribute('aria-valuenow', '42');
    expect(screen.getByText('Request received')).toBeInTheDocument();
    expect(getOnPageReportPreview).not.toHaveBeenCalled();
  });

  it('keeps a missing score unavailable and shows the server reason for an unavailable section', async () => {
    vi.mocked(getOnPageReportStatus).mockResolvedValue(info({ status: 'Completed', progressPercent: 100 }));
    renderPage();

    expect(await screen.findByText('This report is incomplete.')).toBeInTheDocument();
    // The overall score is null in the summary: Unavailable, not 0.
    // Design gap 4: the score ring says so in its label and its centre.
    expect(screen.getByRole('img', { name: 'On-Page SEO score unavailable' })).toHaveTextContent('Unavailable');

    fireEvent.click(screen.getByRole('tab', { name: 'Performance' }));
    await waitFor(() => expect(screen.getByText('No performance audit exists for this crawl.')).toBeInTheDocument());
    expect(screen.getByText('Section unavailable')).toBeInTheDocument();
  });
});
