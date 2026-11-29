import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { SitemapsPage } from './SitemapsPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './sitemap/sitemap.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/sitemapApi', () => ({
  getSitemapSummary: vi.fn(), getSitemapComparison: vi.fn(), listSitemaps: vi.fn(), listSitemapUrls: vi.fn(), listSitemapIssues: vi.fn(), runSitemapValidation: vi.fn(),
  exportSitemaps: vi.fn(),
}));
vi.mock('./metadata/lib', async (original) => ({ ...(await original<typeof import('./metadata/lib')>()), saveBlob: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/sitemapApi';
import { saveBlob } from './metadata/lib';

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(roles: string[] = ['Owner'], search = ctx) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/sitemaps?${search}`]}>
        <Routes><Route path="/on-page-seo/sitemaps" element={<SitemapsPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('SitemapsPage (FE-ON-008)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getSitemapSummary).mockReset().mockResolvedValue(fx.summary());
    vi.mocked(api.getSitemapComparison).mockReset().mockResolvedValue(fx.comparison());
    vi.mocked(api.listSitemaps).mockReset().mockResolvedValue(fx.paged([fx.indexFile(), fx.sitemap()], 3));
    vi.mocked(api.listSitemapUrls).mockReset().mockResolvedValue(fx.paged([fx.urlRow()], 9842));
    vi.mocked(api.listSitemapIssues).mockReset().mockResolvedValue(fx.paged([fx.issue()], 406));
    vi.mocked(api.runSitemapValidation).mockReset();
    vi.mocked(api.exportSitemaps).mockReset();
    vi.mocked(saveBlob).mockReset();
  });

  it('exports the Issues tab with its filters and saves the server file (GAP-06)', async () => {
    const blob = new Blob(['csv']);
    vi.mocked(api.exportSitemaps).mockResolvedValue({ blob, filename: 'sitemaps-issues.csv' });
    renderPage(['Owner'], `${ctx}&tab=issues&severity=Error&rule=SM-001`);
    const button = await screen.findByRole('button', { name: 'Export CSV' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    await waitFor(() => expect(saveBlob).toHaveBeenCalledWith(blob, 'sitemaps-issues.csv'));
    expect(api.exportSitemaps).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ scope: 'issues', severity: 'Error', ruleCode: 'SM-001' }));
    expect(await screen.findByText('Export ready: sitemaps-issues.csv.')).toBeInTheDocument();
  });

  it('exports the URLs of the sitemap file the URL tab shows (GAP-06)', async () => {
    vi.mocked(api.exportSitemaps).mockResolvedValue({ blob: new Blob(['csv']), filename: 'sitemaps-urls.csv' });
    renderPage(['Owner'], `${ctx}&tab=urls&canonical=Conflict`);
    const button = await screen.findByRole('button', { name: 'Export CSV' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    await waitFor(() => expect(api.exportSitemaps).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ scope: 'urls', sitemapId: fx.SITEMAP, canonicalStatus: 'Conflict' })));
  });

  it('renders the cards, chart, comparison, summary, insights and tab counts from the API; only the Sitemaps tab loads', async () => {
    renderPage();

    const stats = within(await screen.findByRole('list', { name: 'Sitemap statistics' }));
    expect(stats.getByText('12,468')).toBeInTheDocument();
    expect(stats.getByText('10,284')).toBeInTheDocument(); // Matched with Crawl
    expect(screen.getByRole('img', { name: /Sitemap URL status: Valid 11,962, Warnings 299, Errors 107, Not Crawled 2,184/ })).toBeInTheDocument();
    expect(await screen.findByRole('list', { name: 'Sitemap versus crawl comparison' })).toHaveTextContent('10,284 (82.5%)');
    // The primary sitemap is the top-level file listed in robots.txt.
    expect(await screen.findByRole('link', { name: /sitemap\.xml.*opens in a new tab/ })).toHaveAttribute('href', 'https://demo.spocorbit.com/sitemap.xml');
    expect(screen.getByText('406 URL issues found (299 warnings, 107 errors).')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Sitemaps (3)' })).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByRole('link', { name: 'https://demo.spocorbit.com/sitemap-pages.xml' })).toHaveAttribute('href', expect.stringContaining(`/on-page-seo/sitemaps/${fx.SITEMAP}`));
    expect(api.listSitemaps).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ pageNumber: 1, pageSize: 10 }), expect.anything());
    expect(api.listSitemapUrls).not.toHaveBeenCalled();
    // Only the "Top Sitemap Issues" card (5 rows) reads issues here; the Issues tab's own table (10 rows) is not mounted.
    expect(await screen.findByRole('table', { name: 'Top sitemap issues' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Top Sitemap Issues (406)' })).toBeInTheDocument();
    expect(api.listSitemapIssues).toHaveBeenCalledTimes(1);
    expect(api.listSitemapIssues).toHaveBeenCalledWith(WID, pf.AUDIT, { pageNumber: 1, pageSize: 5 }, expect.anything());
    expect(within(stats.getByText('Valid URLs').closest('li')!).getByText('95.9%')).toBeInTheDocument();
    expect(screen.getByText('Yes (1)')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeDisabled(); // GAP-06: the Sitemaps tab has no export scope
  });

  it('says so when crawl data is unavailable instead of showing zero matches', async () => {
    vi.mocked(api.getSitemapSummary).mockResolvedValue(fx.summary({ matchedCrawlCount: null, sitemapOnlyCount: null, crawlOnlyCount: null, comparisonState: 'Unavailable' }));
    vi.mocked(api.getSitemapComparison).mockResolvedValue(fx.comparison({ state: 'Unavailable', matchedWithCrawl: null, sitemapOnly: null, crawlOnly: null }));
    renderPage();

    expect(await screen.findByText('Crawl data is not available')).toBeInTheDocument();
    expect(within(screen.getByRole('list', { name: 'Sitemap statistics' })).getByText('Crawl data unavailable')).toBeInTheDocument();
  });

  it('shows the empty state when no sitemap was discovered, and the not-validated state before a first run', async () => {
    vi.mocked(api.getSitemapSummary).mockResolvedValue(fx.summary({ sitemapCount: 0 }));
    renderPage();
    expect(await screen.findByText('No sitemap was discovered')).toBeInTheDocument();
    expect(screen.queryByRole('tablist')).not.toBeInTheDocument();
  });

  it('shows the not-validated state before a first run', async () => {
    vi.mocked(api.getSitemapSummary).mockResolvedValue(fx.summary({ processingStatus: 'NotEvaluated', sitemapCount: 0 }));
    renderPage();
    expect(await screen.findByText('This audit has not been validated yet')).toBeInTheDocument();
  });

  it('pages and filters the Issues tab server-side, and reads the URL tabs from the chosen sitemap file', async () => {
    renderPage();
    await screen.findByRole('link', { name: 'https://demo.spocorbit.com/sitemap-pages.xml' });

    fireEvent.click(screen.getByRole('tab', { name: 'Issues (406)' }));
    fireEvent.change(await screen.findByRole('combobox', { name: /Severity/ }), { target: { value: 'Error' } });
    await waitFor(() => expect(api.listSitemapIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', pageNumber: 1 }), expect.anything()));
    fireEvent.click(screen.getByRole('button', { name: 'Next page' }));
    await waitFor(() => expect(api.listSitemapIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', pageNumber: 2 }), expect.anything()));

    fireEvent.click(screen.getByRole('tab', { name: 'Sitemap URLs (12,468)' }));
    fireEvent.change(await screen.findByRole('combobox', { name: /Canonical Match/ }), { target: { value: 'Conflict' } });
    await waitFor(() => expect(api.listSitemapUrls).toHaveBeenLastCalledWith(WID, pf.AUDIT, fx.SITEMAP, expect.objectContaining({ canonicalStatus: 'Conflict', pageNumber: 1 }), expect.anything()));
  });

  it('Run Analysis calls the validate API once and reports the request', async () => {
    vi.mocked(api.runSitemapValidation).mockResolvedValue({ auditId: pf.AUDIT, runId: 'r1', status: 'Pending', message: '', alreadyInProgress: false });
    renderPage();

    const run = await screen.findByRole('button', { name: 'Run Analysis' });
    await waitFor(() => expect(run).toBeEnabled());
    fireEvent.click(run);
    fireEvent.click(run);

    await waitFor(() => expect(api.runSitemapValidation).toHaveBeenCalledTimes(1));
    expect(api.runSitemapValidation).toHaveBeenCalledWith(WID, pf.AUDIT);
    expect(await screen.findByText(/Validation requested\. Status: Queued\./)).toBeInTheDocument();
  });

  it('disables Run Analysis for a user without a role that allows it', async () => {
    renderPage([]);
    expect(await screen.findByRole('button', { name: 'Run Analysis' })).toBeDisabled();
  });
});
