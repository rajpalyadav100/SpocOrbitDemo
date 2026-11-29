import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import { CrawlDiscoveryPage } from './CrawlDiscoveryPage';
import * as fx from './crawlDiscovery.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/seoApi', () => ({ getSeoOverview: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({
  getCrawlStatus: vi.fn(), startCrawl: vi.fn(), cancelCrawl: vi.fn(),
  getCrawlConfiguration: vi.fn(), saveCrawlConfiguration: vi.fn(), getCrawlJob: vi.fn(), getCrawlHistory: vi.fn(), getCrawlPostRuns: vi.fn(),
}));
vi.mock('../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));
vi.mock('../../api/technicalSeoApi', () => ({ getTechnicalSummary: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getSeoOverview } from '../../api/seoApi';
import {
  getCrawlStatus, startCrawl, cancelCrawl, getCrawlConfiguration, saveCrawlConfiguration, getCrawlJob, getCrawlHistory, getCrawlPostRuns,
} from '../../api/crawlApi';
import { getTechnicalSummary } from '../../api/technicalSeoApi';
import type { TechnicalSummary } from '../../types/technicalSeo';

// Design gap 1: the Technical SEO summary of the newest completed audit feeds the indexability panel.
const techSummary = (over: Partial<TechnicalSummary> = {}): TechnicalSummary => ({
  auditId: 'f9e8d7c6-0000-4000-8000-000000000002', status: 'Completed', rulesEvaluated: 15, pagesAnalyzed: 2801, errors: 1, warnings: 2, info: 3,
  indexabilityScore: 85, changes: null, categories: [],
  indexability: [
    { type: 'Indexable', pages: 2436, percentage: 87 }, { type: 'Noindex', pages: 214, percentage: 7.6 }, { type: 'Nofollow', pages: 78, percentage: 2.8 },
    { type: 'Robots.txt blocked', pages: 40, percentage: 1.4 }, { type: 'Redirected', pages: 33, percentage: 1.2 },
  ],
  ...over,
});

const status = (latestJob: typeof fx.runningJob | null) => ({ websiteId: fx.WID, latestJob, lastCrawlAt: latestJob?.completedAt ?? null, schedule: null });

function renderPage() {
  const store = configureStore({ reducer: { websites: websitesReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/on-page-seo/crawl-discovery']}>
        <CrawlDiscoveryPage />
      </MemoryRouter>
    </Provider>,
  );
}

describe('CrawlDiscoveryPage (DG-ON-002)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([fx.website()]);
    vi.mocked(getSeoOverview).mockReset().mockResolvedValue(fx.overview);
    vi.mocked(getCrawlStatus).mockReset().mockResolvedValue(status(fx.runningJob));
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(fx.history);
    vi.mocked(getCrawlConfiguration).mockReset().mockResolvedValue(fx.config);
    vi.mocked(getCrawlJob).mockReset().mockImplementation(async (_w, jobId) => (jobId === 'j1' ? fx.runningDetail : fx.completedDetail));
    // GAP-08: no post-crawl run yet for the running crawl
    vi.mocked(getCrawlPostRuns).mockReset().mockResolvedValue({ crawlJobId: 'j1', runStatus: null, completedAt: null, modules: [] });
    vi.mocked(startCrawl).mockReset();
    vi.mocked(cancelCrawl).mockReset();
    vi.mocked(saveCrawlConfiguration).mockReset();
    vi.mocked(getTechnicalSummary).mockReset().mockResolvedValue(techSummary());
  });

  it('shows the active tab and renders every panel from backend data', async () => {
    renderPage();

    expect(screen.getByRole('link', { name: /Crawl & Discovery/ })).toHaveAttribute('aria-current', 'page');
    expect(await screen.findByRole('progressbar', { name: 'Audit progress' })).toHaveAttribute('aria-valuenow', '68');
    // Running appears in the Current Audit header and in the runs table.
    expect(screen.getAllByText('Running')).toHaveLength(2);
    expect(screen.getByText('286')).toBeInTheDocument();
    expect(screen.getByText('5,000')).toBeInTheDocument();
    expect(screen.getByText('Respect robots.txt')).toBeInTheDocument();
    expect(screen.getByText('v1.3.0')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /2,348 Fetched/ })).toBeInTheDocument();
    // Design gap 2: the backend's readable audit number; a run without one (older backend) falls back to the short id.
    const runs = within(screen.getByRole('table', { name: 'Recent audit runs' }));
    expect(runs.getByText('AUD-20261105-001')).toBeInTheDocument();
    expect(runs.getByText('12345678')).toBeInTheDocument();
    expect(await screen.findByRole('img', { name: /Audit history/ })).toBeInTheDocument();
  });

  it('shows indexability from the latest completed audit, with the other classes grouped as Other', async () => {
    renderPage();

    const list = await screen.findByRole('list', { name: 'Indexability summary' });
    expect(getTechnicalSummary).toHaveBeenCalledWith(fx.WID, 'f9e8d7c6-0000-4000-8000-000000000002');
    expect(within(list).getByText('2,436')).toBeInTheDocument();
    expect(within(list).getByText('214')).toBeInTheDocument();
    expect(within(list).getByText('73')).toBeInTheDocument(); // robots.txt blocked 40 + redirected 33
    // The running crawl is newer than the audit the figures come from.
    expect(screen.getByText('From the latest completed audit.')).toBeInTheDocument();
  });

  it('says indexability is not available while the latest completed audit has no technical evaluation', async () => {
    vi.mocked(getTechnicalSummary).mockResolvedValue(techSummary({ status: 'NotEvaluated', indexability: [] }));
    renderPage();

    expect(await screen.findByText(/Indexability appears once a completed audit has been evaluated/)).toBeInTheDocument();
    expect(screen.queryByRole('list', { name: 'Indexability summary' })).not.toBeInTheDocument();
  });

  it('confirms, sends the selected sources, and shows the status the backend returned', async () => {
    vi.mocked(getCrawlStatus).mockResolvedValue(status(fx.completedJob));
    vi.mocked(startCrawl).mockResolvedValue({ ...fx.completedJob, id: 'j3', status: 'Pending', completedAt: null });
    renderPage();
    await screen.findByRole('checkbox', { name: 'Homepage' });
    await waitFor(() => expect(screen.getByRole('button', { name: 'Start Audit' })).toBeEnabled());

    fireEvent.click(screen.getByRole('button', { name: 'Start Audit' }));
    expect(startCrawl).not.toHaveBeenCalled();
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Start crawl' }));

    await waitFor(() => expect(screen.getByText(/Status: Queued/)).toBeInTheDocument());
    expect(startCrawl).toHaveBeenCalledTimes(1);
    expect(startCrawl).toHaveBeenCalledWith(fx.WID, 'test-key', { sources: { homepage: true, sitemap: true, seedUrls: true } });
  });

  it('does not start an audit when no discovery source is selected', async () => {
    vi.mocked(getCrawlStatus).mockResolvedValue(status(fx.completedJob));
    renderPage();
    for (const name of ['Homepage', 'Sitemap', 'Seed URLs']) fireEvent.click(await screen.findByRole('checkbox', { name }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Start Audit' })).toBeEnabled());

    fireEvent.click(screen.getByRole('button', { name: 'Start Audit' }));

    expect(screen.getByRole('alert')).toHaveTextContent('Select at least one discovery source.');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(startCrawl).not.toHaveBeenCalled();
  });

  it('asks for confirmation before cancelling and then shows Cancelling', async () => {
    vi.mocked(cancelCrawl).mockResolvedValue({ ...fx.runningJob });
    renderPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Cancel Audit' }));
    expect(cancelCrawl).not.toHaveBeenCalled();
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Cancel audit' }));

    await waitFor(() => expect(cancelCrawl).toHaveBeenCalledWith(fx.WID, 'j1'));
    expect(await screen.findByText('Cancelling')).toBeInTheDocument();
  });

  it('shows one panel as unavailable without blanking the rest of the page', async () => {
    vi.mocked(getCrawlConfiguration).mockRejectedValue(new Error('not found'));
    renderPage();

    expect(await screen.findByText(/Crawl Configuration is unavailable/)).toBeInTheDocument();
    expect(await screen.findByRole('img', { name: /2,348 Fetched/ })).toBeInTheDocument();
  });

  it('rejects limits above the plan maximum and saves a valid configuration', async () => {
    vi.mocked(saveCrawlConfiguration).mockResolvedValue(fx.config);
    renderPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Edit' }));
    const dialog = screen.getByRole('dialog');
    fireEvent.change(within(dialog).getByLabelText('Max Pages'), { target: { value: '20000' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    expect(await within(dialog).findByText('Your plan allows at most 10000.')).toBeInTheDocument();
    expect(saveCrawlConfiguration).not.toHaveBeenCalled();

    fireEvent.change(within(dialog).getByLabelText('Max Pages'), { target: { value: '100' } });
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));
    // DG-ON-XXX: the fixture has no postCrawlAnalyses, so the dialog starts from (and saves) the default selection.
    await waitFor(() => expect(saveCrawlConfiguration).toHaveBeenCalledWith(fx.WID, 'c1', {
      limits: expect.objectContaining({ maxPages: 100 }),
      seedUrls: fx.config.seedUrls,
      postCrawlAnalyses: ['TechnicalSeo', 'Metadata', 'ContentQuality', 'LinksImages', 'Sitemaps', 'StructuredData', 'Recommendations'],
    }));
  });

  // DG-ON-XXX: the automatic post-crawl selection is visible on the page and editable in the dialog.
  it('shows and saves the analyses that run automatically after each crawl', async () => {
    renderPage();

    expect(await screen.findByText('Run after each crawl')).toBeInTheDocument();
    fireEvent.click(await screen.findByRole('button', { name: 'Edit' }));
    const dialog = screen.getByRole('dialog');
    expect(within(dialog).getByRole('checkbox', { name: /Page Performance/ })).not.toBeChecked();

    fireEvent.click(within(dialog).getByRole('checkbox', { name: /Page Performance/ }));
    fireEvent.click(within(dialog).getByRole('checkbox', { name: /Sitemaps/ }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }));

    await waitFor(() => expect(saveCrawlConfiguration).toHaveBeenCalledWith(fx.WID, 'c1', expect.objectContaining({
      postCrawlAnalyses: ['TechnicalSeo', 'Metadata', 'ContentQuality', 'LinksImages', 'StructuredData', 'PagePerformance', 'Recommendations'],
    })));
  });
});
