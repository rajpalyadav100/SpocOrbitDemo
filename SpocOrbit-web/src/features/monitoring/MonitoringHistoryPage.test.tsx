import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import { MonitoringHistoryPage } from './MonitoringHistoryPage';
import type { ComparisonSummary, ComparisonDetail } from '../../types/comparisons';

vi.mock('../../api/websitesApi', () => ({
  listWebsites: vi.fn().mockResolvedValue([{ id: 'w1', name: 'example.com' }]),
  createWebsite: vi.fn(), updateWebsite: vi.fn(), archiveWebsite: vi.fn(), deleteWebsite: vi.fn(),
}));
vi.mock('../../api/comparisonsApi', () => ({
  getComparisonHistory: vi.fn(),
  getComparisonDetail: vi.fn(),
}));

import { getComparisonHistory, getComparisonDetail } from '../../api/comparisonsApi';
import { listWebsites } from '../../api/websitesApi';

function renderPage(path = '/history') {
  const store = configureStore({ reducer: { websites: websitesReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <MonitoringHistoryPage />
      </MemoryRouter>
    </Provider>,
  );
}

const history: ComparisonSummary[] = Array.from({ length: 6 }, (_, i) => ({
  id: `c${i + 1}`, crawlJobId: `j${i + 1}`, previousCrawlJobId: null, isBaseline: false,
  newCount: i === 0 ? 7 : 0, regressedCount: i === 0 ? 2 : 0, resolvedCount: i === 0 ? 4 : 0, unchangedCount: i === 0 ? 133 : 1,
  baselineCount: 0, createdAt: `2026-11-0${6 - i}T10:00:00Z`,
}));

const detail: ComparisonDetail = {
  summary: history[0],
  items: Array.from({ length: 6 }, (_, i) => ({
    source: 'Seo' as const, findingId: `f${i + 1}`, fingerprint: `fp${i + 1}`, ruleCode: `RULE_${i + 1}`, classification: 'Unchanged' as const,
  })),
};

describe('MonitoringHistoryPage', () => {
  beforeEach(() => {
    vi.mocked(getComparisonHistory).mockReset().mockResolvedValue(history);
    vi.mocked(getComparisonDetail).mockReset().mockResolvedValue(detail);
  });

  it('shows the latest comparison values and loads detail via View details', async () => {
    renderPage();
    const cards = await screen.findByRole('group', { name: 'Latest comparison trend' });
    expect(within(cards).getByText('7')).toBeInTheDocument();
    expect(within(cards).getByText('133')).toBeInTheDocument();
    expect(getComparisonHistory).toHaveBeenCalledWith('w1');

    fireEvent.click(screen.getAllByRole('button', { name: /View details/ })[1]);
    await waitFor(() => expect(getComparisonDetail).toHaveBeenCalledWith('w1', 'c2', undefined));
  });

  it('keeps the History and Comparison pagers independent', async () => {
    renderPage();
    expect(await screen.findByText(/Showing 1 – 5 of 6 history records/)).toBeInTheDocument();
    expect(await screen.findByText(/Showing 1 – 5 of 6 items/)).toBeInTheDocument();

    fireEvent.click(screen.getAllByRole('button', { name: 'Next' })[0]);

    expect(screen.getByText(/Showing 6 – 6 of 6 history records/)).toBeInTheDocument();
    expect(screen.getByText(/Showing 1 – 5 of 6 items/)).toBeInTheDocument();
  });

  it('filters comparison items by search text and updates the total', async () => {
    renderPage();
    await screen.findByText('Total: 6 items');
    fireEvent.change(screen.getByLabelText('Search comparison items'), { target: { value: 'rule_3' } });
    expect(screen.getByText('Total: 1 items')).toBeInTheDocument();
    expect(screen.getByText('RULE_3')).toBeInTheDocument();
  });

  it('shows the error alert when history fails to load', async () => {
    vi.mocked(getComparisonHistory).mockRejectedValue(new Error('boom'));
    renderPage();
    expect(await screen.findByRole('alert')).toBeInTheDocument();
  });

  it('GAP-09: preselects the website from ?websiteId', async () => {
    const second = '00000000-0000-0000-0000-000000000002';
    vi.mocked(listWebsites).mockResolvedValueOnce([
      { id: '00000000-0000-0000-0000-000000000001', name: 'first.com' },
      { id: second, name: 'second.com' },
    ] as never);
    renderPage(`/history?websiteId=${second}`);
    await waitFor(() => expect(getComparisonHistory).toHaveBeenCalledWith(second));
    expect(getComparisonHistory).toHaveBeenCalledTimes(1);
  });
});
