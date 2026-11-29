import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../../../websites/websitesSlice';
import authReducer from '../../../auth/authSlice';
import { WID, website } from '../../crawlDiscovery.fixtures';
import { FixPlanDetailPage } from './FixPlanDetailPage';
import type { FixPlanDetail, FixPlanItem } from '../../../../types/performanceFix';

vi.mock('../../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../../api/performanceApi', () => ({ getPerformanceAudit: vi.fn(), runPerformanceAudit: vi.fn() }));
vi.mock('../../../../api/performanceFixApi', () => ({
  getFixPlan: vi.fn(), getFixPlanProgress: vi.fn(), updateFixPlanItemStatus: vi.fn(), updateFixPlan: vi.fn(), createFixPlanItem: vi.fn(), updateFixPlanItem: vi.fn(),
  reauditPerformancePage: vi.fn(),
}));

import { listWebsites } from '../../../../api/websitesApi';
import * as api from '../../../../api/performanceFixApi';

const PLAN = 'plan-1';

const item = (id: string, title: string, status: FixPlanItem['status'], eTag: string): FixPlanItem => ({
  id, planId: PLAN, title, recommendationId: null, recommendationTitle: null, metric: 'LCP', priority: 'High', effort: 'Low', instructions: null,
  assignedUserId: null, assignedUserName: null, status, notes: null, updatedAt: '2026-11-12T09:00:00Z', eTag,
});

const plan = (over: Partial<FixPlanDetail> = {}): FixPlanDetail => ({
  id: PLAN, name: 'Fix pricing page', pageId: 'p1', pageUrl: 'https://demo.spocorbit.com/pricing', status: 'Active', baselineAuditId: 'a1', baselineScore: 68, targetScore: 90,
  createdBy: 'Rajpal Yadav', createdAt: '2026-11-10T09:00:00Z', updatedAt: '2026-11-12T09:00:00Z', totalItems: 2, completedItems: 1, pendingItems: 1, inProgressItems: 0,
  blockedItems: 0, deferredItems: 0, completionPercent: 50, description: null, websiteName: 'Demo', baselineAuditLabel: 'AUD-A1', device: 'Mobile', source: 'PageSpeed',
  measurementType: 'Lab', items: [item('i1', 'Optimize images', 'Completed', 'etag-1'), item('i2', 'Enable caching', 'Pending', 'etag-2')], recommendations: [],
  assignmentSupported: false, assignableUsers: [], canEdit: true, canChangeStatus: true, ...over,
});

function renderPage() {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles: ['Owner'] } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/performance/fix-plans/${PLAN}?websiteId=${WID}`]}>
        <Routes><Route path="/on-page-seo/performance/fix-plans/:planId" element={<FixPlanDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('Fix plan detail (FE-ON-012-F2.3)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(api.getFixPlan).mockReset().mockResolvedValue(plan());
    vi.mocked(api.getFixPlanProgress).mockReset().mockResolvedValue({ totalItems: 2, completedItems: 1, pendingItems: 1, inProgressItems: 0, blockedItems: 0, deferredItems: 0, completionPercent: 50 });
    vi.mocked(api.updateFixPlanItemStatus).mockReset().mockResolvedValue(item('i2', 'Enable caching', 'InProgress', 'etag-3'));
  });

  it('shows the server progress and the checklist, and a status change sends the ETag and reloads the plan and progress', async () => {
    renderPage();

    const bar = await screen.findByRole('progressbar', { name: 'Fix plan completion' });
    expect(bar).toHaveAttribute('aria-valuetext', '1 of 2 tasks completed, 50 percent');
    expect(screen.getByRole('table', { name: 'Implementation checklist' })).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Status for Enable caching'), { target: { value: 'InProgress' } });

    await waitFor(() => expect(api.updateFixPlanItemStatus).toHaveBeenCalledWith(WID, PLAN, 'i2', { status: 'InProgress' }, 'etag-2'));
    await waitFor(() => expect(api.getFixPlan).toHaveBeenCalledTimes(2));
    expect(api.getFixPlanProgress).toHaveBeenCalledTimes(2);
  });

  it('shows a read-only status and no edit actions when the server does not allow changes', async () => {
    vi.mocked(api.getFixPlan).mockResolvedValue(plan({ canEdit: false, canChangeStatus: false }));

    renderPage();

    const table = await screen.findByRole('table', { name: 'Implementation checklist' });
    expect(screen.queryByLabelText('Status for Enable caching')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Add Task' })).not.toBeInTheDocument();
    // GAP-02: the progress panel also has a "Pending" stat; the read-only status is the one in the checklist.
    expect(within(table).getByText('Pending')).toBeInTheDocument();
  });
});
