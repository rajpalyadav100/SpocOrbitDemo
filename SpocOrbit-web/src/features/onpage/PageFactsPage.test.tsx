import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import { PageFactsPage } from './PageFactsPage';
import { PageFactsDetailPage } from './PageFactsDetailPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as fx from './pageFacts/pageFacts.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));
vi.mock('../../api/pageFactsApi', () => ({
  startExtraction: vi.fn(), getExtractionSummary: vi.fn(), getPageFactsOverview: vi.fn(),
  listPageFacts: vi.fn(), getPageFacts: vi.fn(), listPageFactElements: vi.fn(),
}));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import { getExtractionSummary, getPageFacts, getPageFactsOverview, listPageFacts, startExtraction } from '../../api/pageFactsApi';

const ctx = `websiteId=${WID}&auditId=${fx.AUDIT}`;

function renderPage(search = ctx) {
  const store = configureStore({ reducer: { websites: websitesReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/page-facts?${search}`]}>
        <Routes>
          <Route path="/on-page-seo/page-facts" element={<PageFactsPage />} />
          <Route path="/on-page-seo/page-facts/:crawlPageId" element={<PageFactsDetailPage />} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('PageFactsPage (DG-ON-003)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(fx.history);
    vi.mocked(getExtractionSummary).mockReset().mockResolvedValue(fx.summary);
    vi.mocked(getPageFactsOverview).mockReset().mockResolvedValue(fx.overview);
    vi.mocked(listPageFacts).mockReset().mockResolvedValue(fx.pageList());
    vi.mocked(startExtraction).mockReset();
    vi.mocked(getPageFacts).mockReset().mockResolvedValue(fx.detail);
  });

  it('shows the active tab and renders summary, coverage, overview and the pages table from the API', async () => {
    renderPage();

    expect(screen.getByRole('link', { name: /Page Facts/ })).toHaveAttribute('aria-current', 'page');
    expect(await screen.findByText('8,965')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /2,155 Successful \(91\.8%\)/ })).toBeInTheDocument();
    expect(screen.getByText('2,287 (97.4%)')).toBeInTheDocument();
    expect(screen.getByText('en (2,286), hi (42)')).toBeInTheDocument();
    expect(await screen.findByRole('link', { name: '/products' })).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Pages' })).toHaveAttribute('aria-selected', 'true');
  });

  it('starts one extraction on a double click and shows the status the backend returned', async () => {
    vi.mocked(startExtraction).mockImplementation(() => new Promise((r) => setTimeout(() => r({ auditId: fx.AUDIT, status: 'Queued', totalPages: 2348, eligiblePages: 2223, message: 'HTML extraction has been queued.' }), 20)));
    renderPage();
    const button = await screen.findByRole('button', { name: 'Start Extraction' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);
    fireEvent.click(button);

    expect(await screen.findByText(/Status: Queued/)).toBeInTheDocument();
    expect(startExtraction).toHaveBeenCalledTimes(1);
    expect(startExtraction).toHaveBeenCalledWith(WID, fx.AUDIT, 'test-key', false);
  });

  it('keeps search and filters visible when nothing matches', async () => {
    vi.mocked(listPageFacts).mockResolvedValue(fx.pageList([]));
    renderPage(`${ctx}&q=zzz`);

    expect(await screen.findByText('No pages match your search')).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Search pages' })).toHaveValue('zzz');
    expect(listPageFacts).toHaveBeenCalledWith(WID, fx.AUDIT, expect.objectContaining({ search: 'zzz', pageNumber: 1 }));
  });

  it('opens the page detail and links back to the Pages tab of the same audit', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('link', { name: '/products' }));

    expect(await screen.findByText('Our products')).toBeInTheDocument();
    expect(getPageFacts).toHaveBeenCalledWith(WID, fx.AUDIT, fx.PAGE_ID);
    expect(screen.getByRole('link', { name: '← Back to Pages' })).toHaveAttribute('href', expect.stringContaining(`auditId=${fx.AUDIT}&tab=pages`));
  });
});
