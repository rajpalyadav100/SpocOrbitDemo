import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { ContentQualityPage } from './ContentQualityPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './contentQuality/contentQuality.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/contentQualityApi', () => ({
  getContentSummary: vi.fn(), runContentAnalysis: vi.fn(), listContentIssues: vi.fn(), listContentPages: vi.fn(),
  listContentSimilarity: vi.fn(), exportContentQuality: vi.fn(),
}));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/contentQualityApi';

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(search = ctx) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles: ['Owner'] } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/content-quality?${search}`]}>
        <Routes><Route path="/on-page-seo/content-quality" element={<ContentQualityPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('ContentQualityPage (DG-ON-006)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getContentSummary).mockReset().mockResolvedValue(fx.summary());
    vi.mocked(api.listContentIssues).mockReset().mockResolvedValue(fx.paged([fx.issue()], 368));
    vi.mocked(api.listContentPages).mockReset().mockResolvedValue(fx.paged([fx.pageRow()], 2348));
    vi.mocked(api.listContentSimilarity).mockReset().mockResolvedValue(fx.paged([fx.similarityRow()], 126));
    vi.mocked(api.runContentAnalysis).mockReset();
  });

  it('renders the cards, chart, insights and tab counts from the API; only the Issues tab loads', async () => {
    renderPage();

    expect(screen.getByRole('link', { name: 'Content Quality' })).toHaveAttribute('aria-current', 'page');
    const stats = within(await screen.findByRole('list', { name: 'Content quality statistics' }));
    expect(stats.getByText('2,074')).toBeInTheDocument();
    expect(stats.getByText('88.4%')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /Good 1,992 \(85\.0%\), Needs Improvement 258 \(11\.0%\), Poor 98 \(4\.0%\)/ })).toBeInTheDocument();
    expect(stats.getByText('Pages Analyzed')).toBeInTheDocument(); // its percent/change are omitted by the backend and must not crash the page
    expect(screen.getByText('126 pages have similar content (candidates)')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Issues (368)' })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByRole('tab', { name: 'Similarity (126)' })).toBeInTheDocument();
    expect(await screen.findByRole('link', { name: 'CONTENT-002' })).toBeInTheDocument();
    expect(api.listContentIssues).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ pageNumber: 1, pageSize: 10 }));
    expect(api.listContentPages).not.toHaveBeenCalled();
    expect(api.listContentSimilarity).not.toHaveBeenCalled();
  });

  it('filters Issues server-side and opens Similarity with candidate wording and a link to the issue', async () => {
    renderPage();
    await screen.findByRole('link', { name: 'CONTENT-002' });

    fireEvent.change(screen.getByRole('combobox', { name: /Severity/ }), { target: { value: 'Error' } });
    await waitFor(() => expect(api.listContentIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', pageNumber: 1 })));

    fireEvent.click(screen.getByRole('tab', { name: 'Similarity (126)' }));
    expect(await screen.findByText(/not confirmed duplicates/)).toBeInTheDocument();
    const view = await screen.findByRole('link', { name: /View details for \/products\/item-1 and \/products\/item-2/ });
    expect(view).toHaveAttribute('href', expect.stringContaining(`/on-page-seo/content-quality/issues/${fx.ISSUE}`));
    expect(screen.getByText('92.8%')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Similarity (126)' })).toHaveAttribute('aria-selected', 'true');
  });

  it('shows an error alert when the summary fails, without breaking the page', async () => {
    vi.mocked(api.getContentSummary).mockRejectedValue(new Error('Summary unavailable'));
    renderPage();

    expect(await screen.findByText(/Summary unavailable/)).toBeInTheDocument();
    expect(screen.queryByRole('tab', { name: /Issues/ })).not.toBeInTheDocument();
  });

  it('starts Run Analysis once even when clicked twice', async () => {
    vi.mocked(api.runContentAnalysis).mockReturnValue(new Promise(() => {}));
    renderPage();
    const run = await screen.findByRole('button', { name: 'Run Analysis' });

    fireEvent.click(run);
    fireEvent.click(run);

    expect(api.runContentAnalysis).toHaveBeenCalledTimes(1);
    expect(api.runContentAnalysis).toHaveBeenCalledWith(WID, pf.AUDIT);
    expect(screen.getByRole('button', { name: 'Starting…' })).toBeDisabled();
  });
});
