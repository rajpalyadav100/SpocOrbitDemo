import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import { OnPageOverviewPage } from './OnPageOverviewPage';
import type { Website } from '../../types/website';
import type { CrawlJob } from '../../types/crawl';
import type { SeoOverview } from '../../types/seo';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/seoApi', () => ({ getSeoOverview: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlStatus: vi.fn(), listCrawlJobs: vi.fn(), startCrawl: vi.fn(), getCrawlPostRuns: vi.fn() }));
vi.mock('../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));

import { listWebsites } from '../../api/websitesApi';
import { getSeoOverview } from '../../api/seoApi';
import { getCrawlPostRuns, getCrawlStatus, listCrawlJobs, startCrawl } from '../../api/crawlApi';

const WID = '11111111-1111-4111-8111-111111111111';

const site = (over: Partial<Website> = {}): Website => ({
  id: WID, name: 'demo.spocorbit.com', url: 'https://demo.spocorbit.com', status: 'Active',
  verificationStatus: 'Verified', renderMode: 'Http', createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z', ...over,
});

const job: CrawlJob = {
  id: 'j1', websiteId: WID, status: 'Completed', requestedAt: '2026-11-12T09:00:00Z', startedAt: '2026-11-12T09:01:00Z',
  completedAt: '2026-11-12T09:24:00Z', pagesCrawled: 2864, error: null,
};

const overview: SeoOverview = {
  website: { id: WID, name: 'demo.spocorbit.com', url: 'https://demo.spocorbit.com', verificationStatus: 'Verified' },
  latestCrawl: job,
  summary: { pagesCrawled: 2864, errors: 286, warnings: 379, info: 478, totalIssues: 1143 },
  topIssues: [{ ruleCode: 'SEO_TITLE_MISSING', category: 'Content', severity: 'Error', pagesAffected: 92, percentageOfPages: 3.2 }],
  topAffectedPages: [{ url: '/products', issueCount: 37 }],
  recentIssues: [],
};

function renderPage() {
  const store = configureStore({ reducer: { websites: websitesReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/on-page-seo']}>
        <OnPageOverviewPage />
      </MemoryRouter>
    </Provider>,
  );
}

describe('OnPageOverviewPage', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([site()]);
    vi.mocked(getSeoOverview).mockReset().mockResolvedValue(overview);
    vi.mocked(getCrawlStatus).mockReset().mockResolvedValue({ websiteId: WID, latestJob: job, lastCrawlAt: job.completedAt, schedule: null });
    vi.mocked(listCrawlJobs).mockReset().mockResolvedValue([job]);
    vi.mocked(startCrawl).mockReset();
    vi.mocked(getCrawlPostRuns).mockReset().mockResolvedValue({ crawlJobId: 'j1', runStatus: null, completedAt: null, modules: [] });
  });

  // GAP-08
  it("shows the latest crawl's post-crawl analyses as Done, Skipped with its reason, or Failed", async () => {
    vi.mocked(getCrawlPostRuns).mockResolvedValue({
      crawlJobId: 'j1', runStatus: 'CompletedWithErrors', completedAt: '2026-11-12T09:40:00Z',
      modules: [
        { module: 'TechnicalSeo', status: 'Done', reason: null, finishedAt: '2026-11-12T09:30:00Z' },
        { module: 'PagePerformance', status: 'Skipped', reason: 'Plan performance page limit reached.', finishedAt: '2026-11-12T09:40:00Z' },
        { module: 'Sitemaps', status: 'Failed', reason: 'The analysis failed.', finishedAt: '2026-11-12T09:35:00Z' },
        { module: 'Metadata', status: 'NotSelected', reason: null, finishedAt: null },
      ],
    });
    renderPage();

    const rows = await waitFor(() => within(screen.getByRole('list', { name: 'Post-crawl analyses' })).getAllByRole('listitem'));
    expect(getCrawlPostRuns).toHaveBeenCalledWith(WID, 'j1');
    expect(rows).toHaveLength(3);
    expect(rows[0]).toHaveTextContent('Technical SEO & Indexability');
    expect(rows[0]).toHaveTextContent('Done');
    expect(rows[1]).toHaveTextContent('Sitemaps');
    expect(rows[1]).toHaveTextContent('Failed');
    expect(rows[1]).toHaveTextContent('The analysis failed.');
    expect(rows[2]).toHaveTextContent('Page Performance');
    expect(rows[2]).toHaveTextContent('Skipped');
    expect(rows[2]).toHaveTextContent('Plan performance page limit reached.');
  });

  it('shows crawl status, metrics and a severity chart whose values match the counts', async () => {
    renderPage();

    // Each count appears twice: in its metric card and in the chart legend.
    await waitFor(() => expect(screen.getAllByText('286')).toHaveLength(2));
    expect(screen.getByText('Last crawl completed')).toBeInTheDocument();
    expect(screen.getAllByText('379')).toHaveLength(2);
    expect(screen.getAllByText('478')).toHaveLength(2);
    expect(screen.getByRole('img', { name: /286 errors, 379 warnings, 478 info, 1143 in total/ })).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Top on-page SEO issues' })).toBeInTheDocument();
    expect(screen.getByText('Missing title')).toBeInTheDocument();
  });

  // FE-CRAWL-LIMIT-001 (AC1, AC2, AC8)
  it("shows the new crawl's own fetched count and keeps each historical run separate", async () => {
    const latest: CrawlJob = { ...job, id: 'j2', pagesCrawled: 8, pagesFetched: 8, pageLimit: 25, limitReached: false };
    const older: CrawlJob = { ...job, id: 'j1', completedAt: '2026-11-05T09:24:00Z', pagesCrawled: 41, pagesFetched: 41, pageLimit: 50 };
    vi.mocked(getCrawlStatus).mockResolvedValue({ websiteId: WID, latestJob: latest, lastCrawlAt: latest.completedAt, schedule: null });
    vi.mocked(listCrawlJobs).mockResolvedValue([latest, older]);
    vi.mocked(getSeoOverview).mockResolvedValue({ ...overview, latestCrawl: latest, summary: { ...overview.summary!, pagesCrawled: 8, pagesFetched: 8, pageLimit: 25 } });
    renderPage();

    await waitFor(() => expect(screen.getByText(/Pages fetched in this crawl: 8 \/ 25 pages/)).toBeInTheDocument());
    expect(screen.getByText('8 / 25')).toBeInTheDocument();
    const table = within(screen.getByRole('table', { name: 'Recent Crawl History' }));
    expect(table.getByText('8 / 25 pages')).toBeInTheDocument();
    expect(table.getByText('41 / 50 pages')).toBeInTheDocument();
    expect(screen.queryByText(/49/)).not.toBeInTheDocument();
    expect(screen.queryByText(/was reached/)).not.toBeInTheDocument();
  });

  it('shows placeholders, not zeros, when no crawl has completed', async () => {
    vi.mocked(getSeoOverview).mockResolvedValue({ ...overview, latestCrawl: null, summary: null, topIssues: [], topAffectedPages: [] });
    vi.mocked(getCrawlStatus).mockResolvedValue({ websiteId: WID, latestJob: null, lastCrawlAt: null, schedule: null });
    renderPage();

    await waitFor(() => expect(screen.getByText(/No crawl has been completed/)).toBeInTheDocument());
    expect(screen.getAllByText('—').length).toBeGreaterThanOrEqual(4);
  });

  it('shows the no-website state with a link to Websites', async () => {
    vi.mocked(listWebsites).mockResolvedValue([]);
    renderPage();

    await waitFor(() => expect(screen.getByText('No website added')).toBeInTheDocument());
    expect(screen.getByRole('link', { name: 'Go to Websites' })).toHaveAttribute('href', '/websites');
  });

  it('shows an error with a Refresh action when the overview fails', async () => {
    vi.mocked(getSeoOverview).mockRejectedValue(new Error('network down'));
    renderPage();

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent(/network down/));
    expect(screen.getByRole('button', { name: 'Refresh' })).toBeInTheDocument();
  });

  it('disables Start Crawl for an unverified website', async () => {
    vi.mocked(listWebsites).mockResolvedValue([site({ verificationStatus: 'Pending' })]);
    renderPage();

    await waitFor(() => expect(screen.getByRole('button', { name: 'Start Crawl' })).toBeDisabled());
    expect(screen.getByRole('link', { name: 'Verify this website' })).toBeInTheDocument();
  });

  it('confirms, sends the idempotency key once, and reports success only after the API answers', async () => {
    vi.mocked(startCrawl).mockResolvedValue({ ...job, id: 'j2', status: 'Pending', completedAt: null });
    renderPage();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Start Crawl' })).toBeEnabled());

    fireEvent.click(screen.getByRole('button', { name: 'Start Crawl' }));
    const dialog = screen.getByRole('dialog');
    expect(startCrawl).not.toHaveBeenCalled();
    expect(screen.queryByText(/Crawl request accepted/)).not.toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Start crawl' }));

    await waitFor(() => expect(screen.getByText(/Crawl request accepted/)).toBeInTheDocument());
    expect(startCrawl).toHaveBeenCalledTimes(1);
    expect(startCrawl).toHaveBeenCalledWith(WID, 'test-key');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('shows a friendly message for HTTP 429', async () => {
    vi.mocked(startCrawl).mockRejectedValue({ response: { status: 429, headers: { 'retry-after': '60' } } });
    renderPage();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Start Crawl' })).toBeEnabled());

    fireEvent.click(screen.getByRole('button', { name: 'Start Crawl' }));
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Start crawl' }));

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent(/Too many crawl requests\. Please wait 60 seconds/));
  });
});
