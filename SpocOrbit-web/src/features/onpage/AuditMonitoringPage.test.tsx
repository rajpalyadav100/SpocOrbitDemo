import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { AuditMonitoringPage } from './AuditMonitoringPage';
import { WID, website } from './crawlDiscovery.fixtures';
import type { AmOverview } from '../../types/auditMonitoring';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlStatus: vi.fn(), startCrawl: vi.fn() }));
vi.mock('../../api/auditMonitoringApi', () => ({ getAuditMonitoringOverview: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlStatus } from '../../api/crawlApi';
import { getAuditMonitoringOverview } from '../../api/auditMonitoringApi';

const stats = { totalAudits: 12, completedAudits: 11, failedAudits: 1, cancelledAudits: 0, newIssues: 14, resolvedIssues: 56, regressedIssues: 6 };
const overview: AmOverview = {
  websiteId: WID, from: '2026-10-11T00:00:00Z', to: '2026-11-10T00:00:00Z', current: stats, previous: { ...stats, totalAudits: 10, resolvedIssues: 46 },
  persistentIssues: 52, dataState: 'Available', severityDistribution: null,
  trend: [
    { snapshotId: 's1', date: '2026-10-15T00:00:00Z', totalIssues: 70, newIssues: 10, resolvedIssues: 5, regressedIssues: 2, overallScore: 80 },
    { snapshotId: 's2', date: '2026-11-01T00:00:00Z', totalIssues: 72, newIssues: 14, resolvedIssues: 9, regressedIssues: 6, overallScore: 82 },
  ],
  lifecycleDistribution: [{ key: 'New', count: 14 }, { key: 'Persistent', count: 52 }, { key: 'Resolved', count: 56 }, { key: 'Regressed', count: 6 }],
};

function renderPage() {
  const store = configureStore({ reducer: { websites: websitesReducer, auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/audit-monitoring?websiteId=${WID}`]}><AuditMonitoringPage /></MemoryRouter>
    </Provider>,
  );
}

describe('AuditMonitoringPage (FE-ON-013-F1.1)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlStatus).mockReset().mockResolvedValue({ latestJob: null, lastCrawlAt: null } as never);
    vi.mocked(getAuditMonitoringOverview).mockReset();
  });

  it('shows backend statistics, deltas and the current status split with counts and percentages', async () => {
    vi.mocked(getAuditMonitoringOverview).mockResolvedValue(overview);
    renderPage();

    expect(await screen.findByText('Total Audits')).toBeInTheDocument();
    expect(screen.getByText('12')).toBeInTheDocument();
    expect(screen.getByText('+2 vs previous period')).toBeInTheDocument();
    expect(screen.getByText('+10 vs previous period')).toBeInTheDocument();
    expect(screen.getByText(/Resolved: 56 \(44%\)/)).toBeInTheDocument();
  });

  it('shows an empty-history message when no audits exist', async () => {
    vi.mocked(getAuditMonitoringOverview).mockResolvedValue({ ...overview, current: { ...stats, totalAudits: 0 }, previous: null, trend: [], lifecycleDistribution: [] });
    renderPage();

    expect(await screen.findByText('No audit history yet')).toBeInTheDocument();
    expect(screen.getByText('Not enough history yet')).toBeInTheDocument();
    expect(screen.getAllByText('No comparison available').length).toBeGreaterThan(0);
  });

  it('shows the error with a retry when the overview fails', async () => {
    vi.mocked(getAuditMonitoringOverview).mockRejectedValue(new Error('Network down'));
    renderPage();

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Network down'));
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });
});
