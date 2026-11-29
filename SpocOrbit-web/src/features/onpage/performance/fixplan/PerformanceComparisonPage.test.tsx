import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../../../websites/websitesSlice';
import authReducer from '../../../auth/authSlice';
import { WID, website } from '../../crawlDiscovery.fixtures';
import { PerformanceComparisonPage } from './PerformanceComparisonPage';
import type { PerfComparison } from '../../../../types/performanceFix';

vi.mock('../../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../../api/performanceApi', () => ({ getPerformancePage: vi.fn() }));
vi.mock('../../../../api/performanceFixApi', () => ({ listPageComparisons: vi.fn(), createPageComparison: vi.fn() }));

import { listWebsites } from '../../../../api/websitesApi';
import { getPerformancePage } from '../../../../api/performanceApi';
import { listPageComparisons } from '../../../../api/performanceFixApi';

const side = (auditId: string, over: Partial<PerfComparison['baseline']> = {}): PerfComparison['baseline'] => ({
  auditId, at: '2026-11-10T09:00:00Z', device: 'Mobile', source: 'PageSpeed', measurementType: 'Lab', ...over,
});

const comparison = (current = side('a2')): PerfComparison => ({
  id: 'c1', pageId: 'p1', pageUrl: 'https://demo.spocorbit.com/pricing', planId: null, baseline: side('a1'), current, compatible: true, incompatibleReason: null,
  rows: [
    { metric: 'Score', unit: null, before: 68, after: 88 },
    { metric: 'LCP', unit: 's', before: 3.2, after: 2.1 },
    { metric: 'INP', unit: 'ms', before: null, after: 98 },
  ],
  trends: { Score: [], LCP: [], INP: [], CLS: [] },
});

function renderPage() {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles: ['Owner'] } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/performance/pages/p1/comparison?websiteId=${WID}`]}>
        <Routes><Route path="/on-page-seo/performance/pages/:pageId/comparison" element={<PerformanceComparisonPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('Before/after comparison (FE-ON-012-F2.8)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getPerformancePage).mockReset().mockResolvedValue({ pageId: 'p1', url: 'https://demo.spocorbit.com/pricing' } as never);
    vi.mocked(listPageComparisons).mockReset();
  });

  it('shows calculated differences as text, and a missing value as Unavailable with no result', async () => {
    vi.mocked(listPageComparisons).mockResolvedValue({ items: [comparison()], canCreate: true });

    renderPage();

    const table = await screen.findByRole('table', { name: 'Before and after metric comparison' });
    expect(within(table).getAllByText('Improved')).toHaveLength(2);
    expect(within(table).getByText('+20')).toBeInTheDocument();
    expect(within(table).getByText('−1.1 s')).toBeInTheDocument();
    const inpRow = within(table).getByRole('row', { name: /INP/ });
    expect(within(inpRow).getAllByText('Unavailable').length).toBeGreaterThan(0);
    expect(within(inpRow).queryByText(/Improved|Regressed|Unchanged/)).not.toBeInTheDocument();
  });

  it('explains why a Lab and Field pair cannot be compared and shows no comparison table', async () => {
    vi.mocked(listPageComparisons).mockResolvedValue({ items: [comparison(side('a2', { measurementType: 'Field' }))], canCreate: true });

    renderPage();

    expect(await screen.findByText(/These measurements cannot be compared/)).toBeInTheDocument();
    expect(screen.getByText(/Lab measurement cannot be compared with a Field measurement/)).toBeInTheDocument();
    expect(screen.queryByRole('table', { name: 'Before and after metric comparison' })).not.toBeInTheDocument();
  });
});
