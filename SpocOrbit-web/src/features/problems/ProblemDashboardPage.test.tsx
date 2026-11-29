import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { ProblemDashboardPage } from './ProblemDashboardPage';
import { invalidateProblemCache } from './hooks';
import type { ProblemDashboardResponse, ProblemOverview } from '../../types/problems';

vi.mock('../../api/problemsApi', () => ({
  getProblemDashboard: vi.fn(),
  getProblemOverview: vi.fn(),
  getProblemFilterOptions: vi.fn(),
}));

import { getProblemDashboard, getProblemFilterOptions, getProblemOverview } from '../../api/problemsApi';

function renderPage(initial = '/problems') {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[initial]}>
        <ProblemDashboardPage />
      </MemoryRouter>
    </Provider>,
  );
}

const overview: ProblemOverview = {
  currentProblemCount: 42,
  bySeverity: { Error: 10, Warning: 20, Info: 12 },
  byCategory: { Seo: 30, Accessibility: 12 },
  byChange: { New: 5, Regressed: 2, Resolved: 4, NotRechecked: 1 },
  needsReviewCount: 3,
  topWebsites: [{ websiteId: 'w1', websiteName: 'example.com', errors: 4, warnings: 6, total: 10 }],
  websitesWithProblems: 1, websitesScanned: 1, websitesNeverScanned: 0,
  lastScanCompletedAt: '2026-11-01T00:00:00Z', disclaimers: [], generatedAt: '2026-11-01T01:00:00Z',
};

const sample: ProblemDashboardResponse = {
  summary: {} as never,
  page: {
    items: [{
      id: 'f1', source: 'Seo', websiteId: 'w1', websiteName: 'example.com', ruleCode: 'SEO_TITLE_MISSING', category: 'Content',
      severity: 'Error', url: 'https://example.com/checkout', description: 'Missing title', status: 'Open', problemStatus: 'New',
      firstSeenAt: '2026-08-01T00:00:00Z', lastSeenAt: '2026-08-20T00:00:00Z', changeStatus: 'Regressed',
    }],
    page: 1, pageSize: 25, totalCount: 1, totalPages: 1, hasNext: false, hasPrevious: false,
  },
};

describe('ProblemDashboardPage', () => {
  beforeEach(() => {
    invalidateProblemCache();
    vi.mocked(getProblemDashboard).mockReset();
    vi.mocked(getProblemOverview).mockReset().mockResolvedValue(overview);
    vi.mocked(getProblemFilterOptions).mockReset().mockResolvedValue({
      websites: [], categories: [], severities: [], changeStatuses: [], statuses: [], rules: [],
    });
  });

  it('renders the summary cards and the table with the server change label', async () => {
    vi.mocked(getProblemDashboard).mockResolvedValue(sample);
    renderPage();

    await waitFor(() => expect(screen.getByText('42', { exact: false })).toBeInTheDocument());
    expect(screen.getByText('Regressed', { selector: '.so-change' })).toBeInTheDocument();
    expect(screen.getByRole('table')).toHaveAccessibleName(/sorted by severity/i);
    expect(screen.getByRole('link', { name: /SEO_TITLE_MISSING/ })).toBeInTheDocument();
  });

  it('renders the breadcrumb, heading, findings count and card values from the API (FE-ON-016)', async () => {
    vi.mocked(getProblemDashboard).mockResolvedValue(sample);
    renderPage();

    await waitFor(() => expect(screen.getByRole('heading', { name: 'Findings (1)' })).toBeInTheDocument());
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' })).toHaveTextContent('DashboardMonitoringProblems');
    expect(screen.getByText('4', { selector: '.so-prob-pill--error' })).toBeInTheDocument();
    expect(screen.getByText('6', { selector: '.so-prob-pill--warning' })).toBeInTheDocument();
  });

  it('Clear All in the filter panel resets the filters and keeps the row view link (FE-ON-016)', async () => {
    vi.mocked(getProblemDashboard).mockResolvedValue(sample);
    renderPage('/problems?severity=Error');
    await waitFor(() => expect(screen.getByRole('link', { name: /^View details, example\.com/ })).toBeInTheDocument());

    fireEvent.click(screen.getByRole('button', { name: 'Clear All' }));

    await waitFor(() => expect(vi.mocked(getProblemDashboard).mock.calls.at(-1)![0]!.severities).toBeUndefined());
  });

  it('selects rows and enables selected export (FE-ON-016)', async () => {
    vi.mocked(getProblemDashboard).mockResolvedValue(sample);
    renderPage();
    await waitFor(() => expect(screen.getByRole('checkbox', { name: 'Select all problems on this page' })).toBeInTheDocument());

    fireEvent.click(screen.getByRole('checkbox', { name: 'Select all problems on this page' }));
    expect(screen.getByText('1 selected')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Export/ }));
    expect(screen.getByRole('menuitem', { name: 'Export selected (CSV)' })).toBeEnabled();
  });

  it('sends the default view (no change filter, so Resolved is excluded) and reads filters from the URL', async () => {
    vi.mocked(getProblemDashboard).mockResolvedValue(sample);
    renderPage('/problems?severity=Error&page=2');

    await waitFor(() => expect(getProblemDashboard).toHaveBeenCalled());
    const params = vi.mocked(getProblemDashboard).mock.calls[0][0]!;
    expect(params).toMatchObject({ severities: 'Error', page: 2, sort: '-severity' });
    expect(params.changes).toBeUndefined();
    // The cards use the same filters, without paging or sort.
    expect(vi.mocked(getProblemOverview).mock.calls[0][0]).toEqual({ severities: 'Error' });
  });

  it('applies a card filter to the next request', async () => {
    vi.mocked(getProblemDashboard).mockResolvedValue(sample);
    renderPage();
    // GAP-02: the filter bar also has a "Resolved" chip button; target the summary card by its accessible name.
    // GAP-22: jsdom computes the name as "Resolved 4 , apply filter" (space before the visually-hidden text), so allow whitespace.
    const card = await screen.findByRole('button', { name: /^Resolved 4\s*, apply filter$/ });

    fireEvent.click(card);

    await waitFor(() => expect(vi.mocked(getProblemDashboard).mock.calls.at(-1)![0]).toMatchObject({ changes: 'Resolved', page: 1 }));
  });

  it('shows the empty state and an error with a retry', async () => {
    vi.mocked(getProblemDashboard).mockResolvedValueOnce({ ...sample, page: { ...sample.page, items: [], totalCount: 0 } });
    const { unmount } = renderPage();
    await waitFor(() => expect(screen.getByText('No current problems found by the latest scans.')).toBeInTheDocument());
    unmount();

    invalidateProblemCache();
    vi.mocked(getProblemDashboard).mockRejectedValue(new Error('network down'));
    renderPage();
    await waitFor(() => expect(screen.getByRole('alert')).toBeInTheDocument());
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument();
  });
});
