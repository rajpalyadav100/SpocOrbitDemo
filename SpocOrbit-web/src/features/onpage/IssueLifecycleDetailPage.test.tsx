import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { IssueLifecycleDetailPage } from './IssueLifecycleDetailPage';
import { WID, website } from './crawlDiscovery.fixtures';
import type { AmLifecycleEvent } from '../../types/auditMonitoring';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditMonitoringApi', () => ({ getIssueHistory: vi.fn(), updateIssueReviewStatus: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getIssueHistory } from '../../api/auditMonitoringApi';

const ISSUE = '44444444-4444-4444-8444-444444444444';
const event = (over: Partial<AmLifecycleEvent> = {}): AmLifecycleEvent => ({
  id: 'e1', websiteId: WID, fingerprint: 'fp', findingId: ISSUE, ruleCode: 'META-001', pageUrl: 'https://demo.spocorbit.com/pricing', previousClassification: null,
  newClassification: 'New', previousReviewStatus: null, newReviewStatus: 'None', firstDetectedAt: '2026-10-01T09:00:00Z', lastDetectedAt: '2026-10-01T09:00:00Z',
  resolvedAt: null, reappearedAt: null, crawlJobId: null, changedBy: null, createdAt: '2026-10-01T09:00:00Z', ...over,
});

function renderPage(roles: string[]) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/issues/lifecycle/${ISSUE}?websiteId=${WID}`]}>
        <Routes><Route path="/on-page-seo/issues/lifecycle/:issueId" element={<IssueLifecycleDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('IssueLifecycleDetailPage (FE-ON-013-F1.7)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getIssueHistory).mockReset();
  });

  it('shows the timeline, keeps classification apart from review status, and offers only the backend review statuses', async () => {
    vi.mocked(getIssueHistory).mockResolvedValue([event()]);
    renderPage(['Member']);

    expect(await screen.findByText('Lifecycle classification (automatic)')).toBeInTheDocument();
    expect(screen.getByText('Review status (yours)')).toBeInTheDocument();
    expect(screen.getByText('Issue first detected')).toBeInTheDocument();
    const options = within(screen.getByLabelText('Review status')).getAllByRole('option').map((o) => o.textContent);
    expect(options).toEqual(['Open', 'In Review', 'Accepted', 'Ignored', 'Fixed (unverified)']); // GAP-18: the unified status set
  });

  it('hides the review form from a user without permission', async () => {
    vi.mocked(getIssueHistory).mockResolvedValue([event()]);
    renderPage([]);

    expect(await screen.findByText(/do not have permission to change the review status/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Update review status' })).not.toBeInTheDocument();
  });
});
