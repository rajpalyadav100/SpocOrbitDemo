import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { DashboardPage } from './DashboardPage';
import type { Website } from '../../types/website';
import type { ProblemOverview } from '../../types/problems';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/dashboardApi', () => ({
  getDashboardProblems: vi.fn(),
  getDashboardPlanName: vi.fn(),
  getDashboardScans: vi.fn(),
  getDashboardHealth: vi.fn(),
  getDashboardTrend: vi.fn(),
}));

import { listWebsites } from '../../api/websitesApi';
import {
  getDashboardHealth, getDashboardPlanName, getDashboardProblems, getDashboardScans, getDashboardTrend,
} from '../../api/dashboardApi';

const website: Website = {
  id: 'w1', name: 'Example', url: 'https://example.com', status: 'Active', verificationStatus: 'Verified',
  renderMode: 'Http', createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z',
};

const overview = (count: number): ProblemOverview => ({
  currentProblemCount: count, bySeverity: {}, byCategory: {}, byChange: {}, needsReviewCount: 0,
  topWebsites: count ? [{ websiteId: 'w1', websiteName: 'Example', errors: count, warnings: 0, total: count }] : [],
  websitesWithProblems: count ? 1 : 0, websitesScanned: 1, websitesNeverScanned: 0,
  lastScanCompletedAt: null, disclaimers: [], generatedAt: '2026-11-18T00:00:00Z',
});

function mockLoaded() {
  vi.mocked(listWebsites).mockResolvedValue([website]);
  vi.mocked(getDashboardProblems).mockResolvedValue(overview(12));
  vi.mocked(getDashboardPlanName).mockResolvedValue('Pro');
  vi.mocked(getDashboardScans).mockResolvedValue({
    weeklyScans: 3,
    recent: [{ id: 'j1', kind: 'scan-completed', text: 'Scan completed for Example', at: '2026-11-17T10:00:00Z' }],
  });
  vi.mocked(getDashboardHealth).mockResolvedValue([{ websiteId: 'w1', score: 82, lastScanAt: '2026-11-17T10:00:00Z' }]);
  vi.mocked(getDashboardTrend).mockResolvedValue([{ date: '2026-11-01', total: 5 }, { date: '2026-11-10', total: 8 }]);
}

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter>
        <DashboardPage />
      </MemoryRouter>
    </Provider>,
  );
}

describe('DashboardPage', () => {
  beforeEach(() => {
    [listWebsites, getDashboardProblems, getDashboardPlanName, getDashboardScans, getDashboardHealth, getDashboardTrend]
      .forEach((fn) => vi.mocked(fn).mockReset());
  });

  it('shows API-driven values on the four cards, in order, each linking to its existing page', async () => {
    mockLoaded();
    renderPage();

    await waitFor(() => expect(screen.getByRole('link', { name: /Current plan/ })).toHaveTextContent('Pro'));
    // Each card loads independently; wait for the scans card too instead of relying on load order.
    await waitFor(() => expect(screen.getByRole('link', { name: /Weekly scans/ })).toHaveTextContent('3'));
    const metrics = within(screen.getByRole('region', { name: 'Key metrics' })).getAllByRole('link');
    expect(metrics.map((a) => a.getAttribute('href'))).toEqual(['/websites', '/problems', '/history', '/billing']);
    expect(metrics[0]).toHaveTextContent('1');
    expect(metrics[1]).toHaveTextContent('12');
    expect(metrics[2]).toHaveTextContent('3');
    expect(screen.getByText('Scan completed for Example')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'View All' })).toHaveAttribute('href', '/history');
  });

  it('offers no Off-Page SEO widget, quick action or module link (OFF-REMOVE-001)', async () => {
    mockLoaded();
    renderPage();

    await waitFor(() => expect(screen.getByRole('link', { name: /Current plan/ })).toHaveTextContent('Pro'));
    const hrefs = screen.getAllByRole('link').map((a) => a.getAttribute('href') ?? '');
    expect(hrefs.filter((h) => h.startsWith('/off-page-seo'))).toEqual([]);
    expect(screen.queryByText(/Campaign Performance/i)).not.toBeInTheDocument();
  });

  it('shows the empty state and disables scan-dependent quick actions when there is no website', async () => {
    mockLoaded();
    vi.mocked(listWebsites).mockResolvedValue([]);
    vi.mocked(getDashboardProblems).mockResolvedValue(overview(0));
    vi.mocked(getDashboardScans).mockResolvedValue({ weeklyScans: 0, recent: [] });
    vi.mocked(getDashboardHealth).mockResolvedValue([]);
    vi.mocked(getDashboardTrend).mockResolvedValue([]);
    renderPage();

    await waitFor(() => expect(screen.getByText('No website data yet')).toBeInTheDocument());
    expect(screen.getByRole('button', { name: /Run Scan/ })).toBeDisabled();
    expect(screen.getByText(/Add a website to enable scans/)).toBeInTheDocument();
    expect(await screen.findByText('No issue history yet')).toBeInTheDocument();
    expect(await screen.findByText('No recent activity')).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: /Add Website/ }).length).toBeGreaterThan(0);
  });

  it('shows an em dash, not zero, when weekly scans are unavailable', async () => {
    mockLoaded();
    vi.mocked(getDashboardScans).mockResolvedValue(null);
    renderPage();

    await waitFor(() => expect(screen.getByRole('link', { name: /Current plan/ })).toHaveTextContent('Pro'));
    await waitFor(() => expect(screen.getByRole('link', { name: /Weekly scans/ })).toHaveTextContent('—'));
  });

  it('keeps other sections usable when one widget fails, and refetches trend when the range changes', async () => {
    mockLoaded();
    vi.mocked(getDashboardTrend).mockRejectedValueOnce(new Error('Trend service down'));
    renderPage();

    await waitFor(() => expect(screen.getByText('Trend service down')).toBeInTheDocument());
    expect(screen.getByRole('link', { name: /Current plan/ })).toHaveTextContent('Pro');

    fireEvent.change(screen.getByLabelText('Date range'), { target: { value: '7' } });
    await waitFor(() => expect(getDashboardTrend).toHaveBeenLastCalledWith([website], 7, expect.anything()));
  });
});
