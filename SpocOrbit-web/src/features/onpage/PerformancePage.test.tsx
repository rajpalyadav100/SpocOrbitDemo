import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import billingReducer from '../billing/billingSlice';
import { freePlan } from '../billing/planFixtures';
import type { CurrentPlan } from '../../types/billing';
import { PerformancePage } from './PerformancePage';
import { WID, website } from './crawlDiscovery.fixtures';
import type { PerfMetric, PerfOverview } from '../../types/performance';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/performanceApi', () => ({
  listPerformanceAudits: vi.fn(), getPerformanceAudit: vi.fn(), runPerformanceAudit: vi.fn(), getPerformanceOverview: vi.fn(), listPerformancePages: vi.fn(),
  exportPerformancePages: vi.fn(),
}));

import { listWebsites } from '../../api/websitesApi';
import * as api from '../../api/performanceApi';

const AUDIT = '22222222-2222-4222-8222-222222222222';

const metric = (name: PerfMetric['name'], value: number | null, over: Partial<PerfMetric> = {}): PerfMetric => ({
  name, value, unit: null, rating: value === null ? null : 'Good', source: 'PageSpeed', device: 'Mobile', measurementType: 'Lab', measuredAt: '2026-11-12T09:24:00Z',
  unavailableReason: value === null ? 'The provider did not return INP for this page.' : null, ...over,
});

const overview: PerfOverview = {
  auditId: AUDIT, website: { verified: true, statusLabel: 'Verified' },
  score: metric('Score', 92), lcp: metric('LCP', 2.1, { unit: 's' }), inp: metric('INP', null), cls: metric('CLS', 0.03),
  scoreTrend: [], byDevice: [], bySource: [], insights: [], partial: false, canRunAudit: true, canGenerateReport: true, scheduleSupported: false, fixPlanSupported: false,
  cwvComparison: [metric('LCP', 2.1, { unit: 's' }), metric('LCP', 2.4, { unit: 's', measurementType: 'Field', source: 'CrUX' })],
};

function renderPage(tab: string, plan?: CurrentPlan) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer, billing: billingReducer },
    preloadedState: { auth: { user: { roles: ['Owner'] } as never, status: 'authenticated' as const, error: null } },
  });
  // PLAN-FREE-001: a loaded plan, or a failed plan request (nothing locked, nothing fetched).
  store.dispatch(plan ? { type: 'billing/fetchCurrent/fulfilled', payload: plan } : { type: 'billing/fetchCurrent/rejected', payload: 'not loaded' });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/performance?websiteId=${WID}&auditId=${AUDIT}&tab=${tab}`]}>
        <Routes><Route path="/on-page-seo/performance" element={<PerformancePage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('Page Performance (FE-ON-012)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(api.listPerformanceAudits).mockReset().mockResolvedValue([{ id: AUDIT, status: 'Completed', device: 'Both', requestedAt: '2026-11-12T09:00:00Z', completedAt: '2026-11-12T09:24:00Z', progressPercent: 100, pagesAnalyzed: 128, failureReason: null }]);
    vi.mocked(api.getPerformanceOverview).mockReset().mockResolvedValue(overview);
    vi.mocked(api.listPerformancePages).mockReset();
  });

  it('overview shows a missing metric as Unavailable (not 0) and keeps Lab and Field in separate tables', async () => {
    renderPage('overview');

    const inp = await screen.findByRole('group', { name: 'INP' });
    expect(within(inp).getByText('Unavailable')).toBeInTheDocument();
    expect(within(inp).queryByText(/^0/)).not.toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Core Web Vitals, Lab' })).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Core Web Vitals, Field' })).toBeInTheDocument();
  });

  it('PLAN-FREE-001: on the Free plan, Run Performance Audit is replaced by an upgrade notice and earlier results stay visible', async () => {
    renderPage('overview', freePlan());

    expect(await screen.findByRole('group', { name: 'INP' })).toBeInTheDocument();
    expect(screen.getByRole('note', { name: 'Page performance testing is available on paid plans' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Upgrade plan' })).toHaveAttribute('href', '/billing');
    expect(screen.queryByRole('button', { name: /Run Performance Audit/ })).not.toBeInTheDocument();
  });

  it('pages tab links each row to the page detail with the website and audit context', async () => {
    const row = { pageId: 'p1', url: 'https://demo.spocorbit.com/pricing', title: 'Pricing', score: metric('Score', 96), lcp: metric('LCP', 1.8, { unit: 's' }), inp: metric('INP', null), cls: metric('CLS', 0.02), source: 'PageSpeed', measurementType: 'Lab' as const, device: 'Mobile' as const, measuredAt: '2026-11-12T09:18:00Z', status: 'Good' as const };
    vi.mocked(api.listPerformancePages).mockResolvedValue({ items: [row], page: 1, pageSize: 10, totalCount: 1, totalPages: 1, sources: ['PageSpeed'] });

    renderPage('pages');

    const link = await screen.findByRole('link', { name: 'View details for /pricing' });
    await waitFor(() => expect(link).toHaveAttribute('href', `/on-page-seo/performance/pages/p1?websiteId=${WID}&auditId=${AUDIT}`));
  });
});
