import { act, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { getCrawlStatus } from '../../api/crawlApi';
import type { CrawlJob, CrawlStatus } from '../../types/crawl';
import type { Website } from '../../types/website';
import { CrawlStatusPanel } from './CrawlStatusPanel';

vi.mock('../../api/crawlApi', () => ({ getCrawlStatus: vi.fn(), startCrawl: vi.fn(), cancelCrawl: vi.fn() }));
vi.mock('../../api/websitesApi', () => ({ updateWebsite: vi.fn() }));

const website = { id: 'w1', name: 'spocipdata', renderMode: 'Http' } as Website;
const job = (status: CrawlJob['status'], completedAt: string | null = null): CrawlJob =>
  ({ id: 'j1', websiteId: 'w1', status, requestedAt: '2026-11-28T10:00:00Z', startedAt: null, completedAt, pagesCrawled: 3, error: null }) as CrawlJob;
const statusOf = (latestJob: CrawlJob, lastCrawlAt: string | null = null): CrawlStatus => ({ websiteId: 'w1', latestJob, lastCrawlAt, schedule: null });

async function flush() {
  await act(async () => { await Promise.resolve(); });
}

describe('CrawlStatusPanel', () => {
  beforeEach(() => { vi.useFakeTimers(); vi.mocked(getCrawlStatus).mockReset(); });
  afterEach(() => vi.useRealTimers());

  it('keeps checking a queued crawl and shows the result once it completes', async () => {
    vi.mocked(getCrawlStatus)
      .mockResolvedValueOnce(statusOf(job('Pending')))
      .mockResolvedValueOnce(statusOf(job('Running')))
      .mockResolvedValue(statusOf(job('Completed', '2026-11-28T10:01:00Z'), '2026-11-28T10:01:00Z'));
    render(<MemoryRouter><CrawlStatusPanel website={website} onClose={() => undefined} /></MemoryRouter>);
    await flush();
    expect(screen.getByText(/Queued — waiting for a crawl worker/)).toBeInTheDocument();

    await act(async () => { await vi.advanceTimersByTimeAsync(4000); });
    expect(screen.getByText(/Crawling…/)).toBeInTheDocument();

    await act(async () => { await vi.advanceTimersByTimeAsync(4000); });
    expect(screen.getByText(/Pages fetched in this crawl/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Start crawl' })).toBeInTheDocument();

    // Finished: no more polling.
    const calls = vi.mocked(getCrawlStatus).mock.calls.length;
    await act(async () => { await vi.advanceTimersByTimeAsync(12000); });
    expect(vi.mocked(getCrawlStatus).mock.calls.length).toBe(calls);
  });
});
