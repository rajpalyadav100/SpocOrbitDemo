import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { RecentCrawlHistory } from './RecentCrawlHistory';
import type { CrawlJob } from '../../../types/crawl';

vi.mock('../../../api/crawlApi', () => ({ getCrawlPostRuns: vi.fn(), getCrawlJob: vi.fn() }));

import { getCrawlPostRuns } from '../../../api/crawlApi';

const WID = '11111111-1111-4111-8111-111111111111';

const job = (id: string, completedAt: string): CrawlJob => ({
  id, websiteId: WID, status: 'Completed', requestedAt: completedAt, startedAt: completedAt, completedAt, pagesCrawled: 10, error: null,
});

// GAP-08
describe('RecentCrawlHistory', () => {
  beforeEach(() => {
    vi.mocked(getCrawlPostRuns).mockReset().mockResolvedValue({
      crawlJobId: 'j1', runStatus: 'Completed', completedAt: '2026-11-05T10:00:00Z',
      modules: [{ module: 'ContentQuality', status: 'Skipped', reason: 'No extracted page facts for this crawl.', finishedAt: '2026-11-05T10:00:00Z' }],
    });
  });

  it("loads a job's post-crawl analyses only when its row is expanded, and hides them on collapse", async () => {
    render(
      <MemoryRouter>
        <RecentCrawlHistory websiteId={WID} jobs={[job('j2', '2026-11-12T09:24:00Z'), job('j1', '2026-11-05T09:24:00Z')]} loading={false} error={null} issueTotal={null} />
      </MemoryRouter>,
    );
    expect(getCrawlPostRuns).not.toHaveBeenCalled();

    const toggle = screen.getAllByRole('button', { name: /^Show/ })[1];
    fireEvent.click(toggle);

    const list = await screen.findByRole('list', { name: /Post-crawl analyses for crawl/ });
    expect(getCrawlPostRuns).toHaveBeenCalledTimes(1);
    expect(getCrawlPostRuns).toHaveBeenCalledWith(WID, 'j1');
    expect(within(list).getByText('Content Quality')).toBeInTheDocument();
    expect(within(list).getByText('Skipped')).toBeInTheDocument();
    expect(within(list).getByText('No extracted page facts for this crawl.')).toBeInTheDocument();
    expect(toggle).toHaveAttribute('aria-expanded', 'true');

    fireEvent.click(toggle);
    await waitFor(() => expect(screen.queryByRole('list', { name: /Post-crawl analyses for crawl/ })).not.toBeInTheDocument());
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
  });
});
