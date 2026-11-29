import { describe, it, expect } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { PostCrawlAnalysesPanel } from './PostCrawlAnalysesPanel';
import type { CrawlPostRuns } from '../../../types/crawl';

// GAP-08
describe('PostCrawlAnalysesPanel', () => {
  it('lists every module in run order with its result, and an unselected module as "Not selected"', () => {
    const data: CrawlPostRuns = {
      crawlJobId: 'j1', runStatus: 'Completed', completedAt: '2026-11-26T10:00:00Z',
      modules: [
        { module: 'Metadata', status: 'Done', reason: null, finishedAt: '2026-11-26T09:50:00Z' },
        { module: 'TechnicalSeo', status: 'Skipped', reason: 'No pages changed since the previous crawl.', finishedAt: '2026-11-26T10:00:00Z' },
        { module: 'PagePerformance', status: 'NotSelected', reason: null, finishedAt: null },
      ],
    };

    render(<PostCrawlAnalysesPanel data={data} loading={false} error={null} />);

    const rows = within(screen.getByRole('list', { name: 'Post-crawl analyses' })).getAllByRole('listitem');
    expect(rows).toHaveLength(8);
    expect(rows[0]).toHaveTextContent('Technical SEO & Indexability');
    expect(rows[0]).toHaveTextContent('Skipped');
    expect(rows[0]).toHaveTextContent('No pages changed since the previous crawl.');
    expect(rows[1]).toHaveTextContent('Metadata & Headings');
    expect(rows[1]).toHaveTextContent('Done');
    expect(rows[6]).toHaveTextContent('Page Performance');
    expect(rows[6]).toHaveTextContent('Not selected');
  });
});
