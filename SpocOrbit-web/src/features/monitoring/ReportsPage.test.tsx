import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import { ReportsPage } from './ReportsPage';
import type { WeeklyReport, WeeklyReportDetail } from '../../types/reports';

vi.mock('../../api/websitesApi', () => ({
  listWebsites: vi.fn().mockResolvedValue([{ id: 'w1', name: 'example.com', verificationStatus: 'Verified' }]),
  createWebsite: vi.fn(), updateWebsite: vi.fn(), archiveWebsite: vi.fn(), deleteWebsite: vi.fn(),
}));
vi.mock('../../api/reportsApi', () => ({
  getWeeklyReports: vi.fn(),
  getWeeklyReportDetail: vi.fn(),
}));

import { getWeeklyReports, getWeeklyReportDetail } from '../../api/reportsApi';
import { listWebsites } from '../../api/websitesApi';

function renderPage(path = '/reports') {
  const store = configureStore({ reducer: { websites: websitesReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <ReportsPage />
      </MemoryRouter>
    </Provider>,
  );
}

const report = (id: string, summary: string): WeeklyReport => ({
  id, websiteId: 'w1', comparisonId: null, periodStart: '2026-11-01T00:00:00Z', periodEnd: '2026-11-07T00:00:00Z',
  newCount: 3, resolvedCount: 5, regressedCount: 1, unchangedCount: 9, hasCriticalIssues: false,
  summary, generatedAt: '2026-11-08T10:00:00Z',
});

const detail: WeeklyReportDetail = {
  report: report('r1', 'First summary'),
  deliveries: [{ userId: 'u1', email: 'a@example.com', reportType: 'Weekly', status: 'Failed', error: 'Mailbox full', sentAt: null }],
};

describe('ReportsPage', () => {
  beforeEach(() => {
    vi.mocked(getWeeklyReports).mockReset().mockResolvedValue([report('r1', 'First summary'), report('r2', 'Second summary')]);
    vi.mocked(getWeeklyReportDetail).mockReset().mockResolvedValue(detail);
  });

  it('loads reports for the selected website, shows the verified badge, and loads detail via View', async () => {
    renderPage();
    expect(await screen.findByText('First summary', { selector: 'td' })).toBeInTheDocument();
    expect(getWeeklyReports).toHaveBeenCalledWith('w1');
    expect(screen.getAllByText('Verified').length).toBeGreaterThan(0);
    await waitFor(() => expect(getWeeklyReportDetail).toHaveBeenCalledWith('r1'));
    expect(await screen.findByText('a@example.com')).toBeInTheDocument();
    expect(screen.getByText(/Mailbox full/)).toBeInTheDocument();

    fireEvent.click(screen.getAllByRole('button', { name: 'View' })[1]);
    await waitFor(() => expect(getWeeklyReportDetail).toHaveBeenCalledWith('r2'));
  });

  it('GAP-09: preselects the website from ?websiteId', async () => {
    const second = '00000000-0000-0000-0000-000000000002';
    vi.mocked(listWebsites).mockResolvedValueOnce([
      { id: '00000000-0000-0000-0000-000000000001', name: 'first.com', verificationStatus: 'Verified' },
      { id: second, name: 'second.com', verificationStatus: 'Verified' },
    ] as never);
    renderPage(`/reports?websiteId=${second}`);
    await waitFor(() => expect(getWeeklyReports).toHaveBeenCalledWith(second));
    expect(getWeeklyReports).toHaveBeenCalledTimes(1);
  });
});
