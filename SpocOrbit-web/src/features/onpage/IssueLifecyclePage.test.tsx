import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { IssueLifecyclePage } from './IssueLifecyclePage';
import { WID, website } from './crawlDiscovery.fixtures';
import type { AmLifecycleItem } from '../../types/auditMonitoring';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditMonitoringApi', () => ({ listIssueLifecycle: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { listIssueLifecycle } from '../../api/auditMonitoringApi';

const item = (over: Partial<AmLifecycleItem> = {}): AmLifecycleItem => ({
  findingId: 'f1', fingerprint: 'fp1', ruleCode: 'LINK-001', pageUrl: 'https://demo.spocorbit.com/about', classification: 'New', reviewStatus: 'Open',
  firstDetectedAt: '2026-11-01T09:00:00Z', lastDetectedAt: '2026-11-12T09:00:00Z', resolvedAt: null, reappearedAt: null, lastCrawlJobId: null,
  severity: 'High', category: 'CanonicalRedirects', ...over,
});

function renderPage(query = '') {
  const store = configureStore({ reducer: { websites: websitesReducer, auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/issue-lifecycle?websiteId=${WID}${query}`]}><IssueLifecyclePage /></MemoryRouter>
    </Provider>,
  );
}

// Design gap 6: severity, category and last-seen filters and server-side sorting.
describe('IssueLifecyclePage (design gap 6)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(listIssueLifecycle).mockReset().mockResolvedValue({ items: [item()], page: 1, pageSize: 25, totalCount: 1, totalPages: 1 } as never);
  });

  it('shows severity and category, and sends the filters and sort from the URL', async () => {
    renderPage('&severity=High&category=Links&range=7&sort=-firstDetected');

    expect(await screen.findByText('Canonical & Redirects')).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: 'Severity' })).toBeInTheDocument();
    await waitFor(() => expect(listIssueLifecycle).toHaveBeenCalledWith(WID, expect.objectContaining({
      severity: 'High', category: 'Links', rangeDays: 7, sortBy: 'firstDetected', sortDirection: 'desc',
    }), expect.anything()));
  });

  it('ignores values the backend does not accept, and sorts when a column header is clicked', async () => {
    renderPage('&severity=Urgent&sort=pageUrl');
    fireEvent.click(await screen.findByRole('button', { name: 'Last Seen' }));

    await waitFor(() => expect(listIssueLifecycle).toHaveBeenLastCalledWith(WID, expect.objectContaining({ sortBy: 'lastDetected', sortDirection: 'asc' }), expect.anything()));
    const sent = vi.mocked(listIssueLifecycle).mock.calls.at(-1)![1];
    expect(sent.severity).toBeUndefined();
  });
});
