import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { SitemapDetailPage } from './SitemapDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './sitemap/sitemap.fixtures';
import type { SmSitemapSource } from '../../types/sitemap';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/sitemapApi', () => ({
  getSitemap: vi.fn(), getSitemapSource: vi.fn(), listSitemaps: vi.fn(), listSitemapUrls: vi.fn(), runSitemapValidation: vi.fn(),
}));

import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/sitemapApi';

const url = `/on-page-seo/sitemaps/${fx.SITEMAP}?websiteId=${WID}&auditId=${pf.AUDIT}&from=${encodeURIComponent('tab=sitemaps')}`;

// Design gap 7: the stored sitemap XML.
const source = (over: Partial<SmSitemapSource> = {}): SmSitemapSource => ({
  sitemapId: fx.SITEMAP, sitemapUrl: 'https://demo.spocorbit.com/sitemap-pages.xml', available: true,
  content: '<urlset><url><loc>https://demo.spocorbit.com/</loc></url></urlset>', truncated: false, storedChars: 64, fileSizeBytes: 64,
  contentType: 'application/xml', unavailableReason: null, ...over,
});

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes><Route path="/on-page-seo/sitemaps/:sitemapId" element={<SitemapDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('SitemapDetailPage (FE-ON-008)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getSitemap).mockReset().mockResolvedValue(fx.sitemapDetail());
    vi.mocked(api.listSitemaps).mockReset().mockResolvedValue(fx.paged([fx.indexFile(), fx.sitemap()], 2));
    vi.mocked(api.listSitemapUrls).mockReset().mockResolvedValue(fx.paged([fx.urlRow()], 9842));
    vi.mocked(api.getSitemapSource).mockReset().mockResolvedValue(source());
    vi.mocked(api.runSitemapValidation).mockReset().mockResolvedValue({ auditId: pf.AUDIT, runId: 'r1', status: 'Pending', message: '', alreadyInProgress: false });
  });

  it('shows the sitemap KPIs, a Back link that restores the dashboard, and this sitemap\'s URLs', async () => {
    renderPage();

    const kpis = within(await screen.findByRole('list', { name: 'Sitemap statistics' }));
    expect(kpis.getByText('9,842')).toBeInTheDocument();
    expect(kpis.getByText('9,712 (98.7%)')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Back to Sitemaps/ })).toHaveAttribute('href', '/on-page-seo/sitemaps?tab=sitemaps');
    expect(await screen.findByRole('link', { name: /^\/products\// })).toBeInTheDocument();
    expect(api.getSitemap).toHaveBeenCalledWith(WID, pf.AUDIT, fx.SITEMAP, expect.anything());
    expect(api.listSitemapUrls).toHaveBeenCalledWith(WID, pf.AUDIT, fx.SITEMAP, expect.objectContaining({ pageNumber: 1 }), expect.anything());
  });

  it('shows validation, the stored source XML, discovery with the parent and robots.txt, and says plainly that history is not provided', async () => {
    renderPage();

    fireEvent.click(await screen.findByRole('tab', { name: 'Validation' }));
    expect(await screen.findByText('No file-level error was reported.')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'Source XML' }));
    // The XML is shown as text, never as markup.
    expect(await screen.findByLabelText('Source of https://demo.spocorbit.com/sitemap-pages.xml')).toHaveTextContent('<urlset><url><loc>');
    expect(screen.getByRole('button', { name: 'Download' })).toBeInTheDocument();
    expect(api.getSitemapSource).toHaveBeenCalledWith(WID, pf.AUDIT, fx.SITEMAP, expect.anything());

    fireEvent.click(screen.getByRole('tab', { name: 'Discovery' }));
    expect(await screen.findByRole('link', { name: 'https://demo.spocorbit.com/robots.txt' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'https://demo.spocorbit.com/sitemap.xml' })).toHaveAttribute('href', expect.stringContaining(`/on-page-seo/sitemaps/${fx.INDEX}`));

    fireEvent.click(screen.getByRole('tab', { name: 'History' }));
    expect(await screen.findByText('History is not available')).toBeInTheDocument();
  });

  it('Revalidate Sitemap re-runs the audit validation and reloads the detail', async () => {
    renderPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Revalidate Sitemap' }));

    await waitFor(() => expect(api.runSitemapValidation).toHaveBeenCalledWith(WID, pf.AUDIT));
    await waitFor(() => expect(api.getSitemap).toHaveBeenCalledTimes(2));
  });

  it('hides Revalidate and Create Fix Task from a user without a write role', async () => {
    renderPage([]);

    await screen.findByRole('list', { name: 'Sitemap statistics' });
    expect(screen.queryByRole('button', { name: 'Revalidate Sitemap' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Create Fix Task/ })).not.toBeInTheDocument();
    expect(screen.getByText('You do not have permission to revalidate this sitemap.')).toBeInTheDocument();
  });

  it('shows why the source XML is not available, and marks a cut file as partial', async () => {
    vi.mocked(api.getSitemapSource).mockResolvedValueOnce(source({ available: false, content: null, unavailableReason: 'The sitemap could not be downloaded, so there is no source to show.' }));
    const view = renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'Source XML' }));
    expect(await screen.findByText('Source XML is not available')).toBeInTheDocument();
    expect(screen.getByText('The sitemap could not be downloaded, so there is no source to show.')).toBeInTheDocument();
    view.unmount();

    vi.mocked(api.getSitemapSource).mockResolvedValueOnce(source({ truncated: true, fileSizeBytes: 9_000_000 }));
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'Source XML' }));
    expect(await screen.findByRole('button', { name: 'Download (partial)' })).toBeInTheDocument();
    expect(screen.getByText(/only its beginning is shown and downloaded/)).toBeInTheDocument();
  });
});
