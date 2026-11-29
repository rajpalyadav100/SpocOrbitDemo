import { describe, it, expect } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { CrawlBreakdownPanel } from './CrawlBreakdownPanel';
import type { CrawlJobDetail } from '../../../types/crawl';

const detail = (over: Partial<CrawlJobDetail> = {}, counts: Partial<CrawlJobDetail['counts']> = {}): CrawlJobDetail => ({
  jobId: 'j1', websiteId: 'w1', status: 'Completed', requestedAt: '2026-11-12T09:00:00Z', startedAt: '2026-11-12T09:01:00Z',
  completedAt: '2026-11-12T09:05:00Z', cancelledAt: null, progressPercent: 100, elapsedSeconds: 240, issuesFound: 3,
  ruleSetVersion: null, crawlSourceSummary: null, error: null,
  counts: { discovered: 10, queued: 0, crawled: 8, skipped: 0, failed: 0, ...counts },
  ...over,
});

const renderPanel = (props: Partial<Parameters<typeof CrawlBreakdownPanel>[0]> = {}) =>
  render(<MemoryRouter><CrawlBreakdownPanel detail={null} loading={false} error={null} {...props} /></MemoryRouter>);

// FE-CRAWL-LIMIT-001
describe('CrawlBreakdownPanel', () => {
  it('shows 8 / 25 pages with no quota warning below the limit', () => {
    renderPanel({ detail: detail({ pageLimit: 25, limitReached: false }, { uniqueEligible: 8, duplicates: 41 }) });

    expect(screen.getByText('8 / 25 pages')).toBeInTheDocument();
    expect(screen.getByRole('progressbar', { name: 'Pages fetched in this crawl' })).toHaveAttribute('aria-valuenow', '8');
    expect(screen.getByText('Duplicate URLs')).toBeInTheDocument();
    expect(screen.queryByText(/limit .* was reached/)).not.toBeInTheDocument();
    expect(screen.queryByText('Skipped due to plan limit')).not.toBeInTheDocument();
  });

  it('explains the limit was reached, with the skipped count and a Billing link', () => {
    renderPanel({ detail: detail({ pageLimit: 25, limitReached: true }, { crawled: 25, discovered: 40, skippedByPlanLimit: 12 }) });

    expect(screen.getByText('25 / 25 pages')).toBeInTheDocument();
    expect(screen.getByText(/limit of 25 pages per website was reached/)).toHaveTextContent('12 eligible URLs were skipped due to the plan limit.');
    expect(screen.getByRole('link', { name: 'View plans' })).toHaveAttribute('href', '/billing');
  });

  it('does not mention a skipped count the API did not send', () => {
    renderPanel({ detail: detail({ pageLimit: 25, limitReached: true }, { crawled: 25, uniqueEligible: 30 }) });

    expect(screen.getByText(/was reached/)).not.toHaveTextContent(/skipped due to the plan limit/);
  });

  // DG-CRAWL-XXX: a crawl-settings cap below the plan allowance is not the plan's limit and does not point to Billing.
  it('describes a crawl-settings cap as a settings limit, not the plan limit', () => {
    renderPanel({ detail: detail({ pageLimit: 50, limitReached: true, stopReason: 'ConfiguredLimitReached' }, { crawled: 49, failed: 1, skippedByLimit: 30 }) });

    expect(screen.getByText(/page limit of 50 pages from the crawl settings was reached/)).toHaveTextContent('30 eligible URLs were skipped due to the crawl settings limit.');
    expect(screen.queryByText(/Your plan's limit/)).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'View plans' })).not.toBeInTheDocument();
  });

  it('shows loading, error, no-pages and older-response states', () => {
    const { rerender } = renderPanel({ loading: true });
    expect(screen.getByRole('status', { name: 'Loading Pages in this crawl' })).toBeInTheDocument();

    rerender(<MemoryRouter><CrawlBreakdownPanel detail={null} loading={false} error="boom" /></MemoryRouter>);
    expect(screen.getByRole('alert')).toHaveTextContent('Pages in this crawl is unavailable. boom');

    rerender(<MemoryRouter><CrawlBreakdownPanel detail={detail({}, { discovered: 0, crawled: 0 })} loading={false} error={null} /></MemoryRouter>);
    expect(screen.getByText('No pages discovered')).toBeInTheDocument();

    rerender(<MemoryRouter><CrawlBreakdownPanel detail={detail()} loading={false} error={null} /></MemoryRouter>);
    expect(screen.getByText(/detailed breakdown .* is not available for this crawl/)).toBeInTheDocument();
    expect(screen.getByText('8 pages')).toBeInTheDocument();
  });
});
