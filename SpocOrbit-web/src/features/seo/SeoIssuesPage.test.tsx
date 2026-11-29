import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { SeoIssuesPage } from './SeoIssuesPage';
import { WID, website } from '../onpage/crawlDiscovery.fixtures';
import { renderAt } from '../onpage/auditSchedule/testRender';
import type { Problem, ProblemDashboardResponse } from '../../types/problems';
import type { SeoFinding } from '../../types/seo';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/problemsApi', () => ({ getProblemDashboard: vi.fn(), getProblemDetail: vi.fn() }));
vi.mock('../../api/seoApi', () => ({ updateSeoFindingStatus: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getProblemDashboard } from '../../api/problemsApi';
import { updateSeoFindingStatus } from '../../api/seoApi';

const finding = (id: string, over: Partial<Problem> = {}): Problem => ({
  id, source: 'Seo', websiteId: WID, websiteName: 'example.com', ruleCode: 'SEO_TITLE_MISSING', category: 'Content', severity: 'Error',
  url: `https://example.com/${id}`, description: 'Missing title', status: 'Open', problemStatus: 'New',
  firstSeenAt: '2026-11-12T10:24:00Z', lastSeenAt: '2026-11-12T10:24:00Z', ...over,
});

// GAP-01: updateSeoFindingStatus resolves a SeoFinding (not a Problem).
const seoFinding = (id: string): SeoFinding => ({
  id, ruleCode: 'SEO_TITLE_MISSING', category: 'Content', severity: 'Error', url: `https://example.com/${id}`, evidence: null,
  description: 'Missing title', status: 'Open', firstSeenAt: '2026-11-12T10:24:00Z', lastSeenAt: '2026-11-12T10:24:00Z',
});

const response = (items: Problem[]): ProblemDashboardResponse => ({
  summary: { total: 1176, errors: 104, warnings: 396, infos: 676, new: 0, confirmed: 0, regressed: 0, resolved: 0, ignored: 0, verifiedFixedCount: 0 },
  page: { items, page: 1, pageSize: 10, totalCount: 1176, totalPages: 118, hasNext: true, hasPrevious: false },
});

const renderPage = (roles?: string[]) => renderAt(<SeoIssuesPage />, '/seo', `/seo?websiteId=${WID}`, roles);

describe('SeoIssuesPage (FE-ON-016)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getProblemDashboard).mockReset().mockResolvedValue(response([finding('a'), finding('b')]));
    vi.mocked(updateSeoFindingStatus).mockReset();
  });

  it('shows the heading, breadcrumb, backend summary counts, table columns and pagination text', async () => {
    renderPage();
    expect(await screen.findByRole('heading', { name: 'SEO Issues – Findings' })).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' })).toHaveTextContent('DashboardMonitoringSEO IssuesFindings');
    expect(await screen.findByText('1,176 Issues')).toBeInTheDocument();
    expect(screen.getByText('104 Errors')).toBeInTheDocument();
    expect(screen.getByText('396 Warnings')).toBeInTheDocument();
    expect(screen.getByText('676 Info')).toBeInTheDocument();

    const table = screen.getByRole('table', { name: 'SEO findings' });
    for (const h of ['Severity', 'Issue Code', 'Issue Title', 'Category', 'Page URL', 'Status', 'Detected On', 'Actions']) {
      expect(within(table).getByRole('columnheader', { name: new RegExp(h) })).toBeInTheDocument();
    }
    // GAP-02: the range comes from page/pageSize (10), not from the 2 mocked rows.
    expect(screen.getByText(/Showing 1–10 of 1,176 issues/)).toBeInTheDocument();
    expect(getProblemDashboard).toHaveBeenCalledWith(expect.objectContaining({ websiteId: WID, source: 'Seo', page: 1, pageSize: 10 }), expect.anything());
  });

  it('sends the chosen filter to the API, and Clear All removes it', async () => {
    renderPage();
    await screen.findByRole('table', { name: 'SEO findings' });
    fireEvent.change(screen.getByLabelText('Severity:'), { target: { value: 'Warning' } });
    await waitFor(() => expect(getProblemDashboard).toHaveBeenLastCalledWith(expect.objectContaining({ severity: 'Warning', page: 1 }), expect.anything()));
    fireEvent.click(screen.getByRole('button', { name: 'Clear All' }));
    await waitFor(() => expect(vi.mocked(getProblemDashboard).mock.calls.at(-1)?.[0]?.severity).toBeUndefined());
  });

  it('confirms a bulk change, reports a partial failure and reloads from the API', async () => {
    vi.mocked(updateSeoFindingStatus).mockResolvedValueOnce(seoFinding('a')).mockRejectedValueOnce(new Error('Finding not found'));
    renderPage();
    await screen.findByRole('table', { name: 'SEO findings' });
    fireEvent.click(screen.getByRole('checkbox', { name: 'Select all findings on this page' }));
    expect(screen.getByText('2 selected')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Bulk Actions/ }));
    fireEvent.click(screen.getByRole('menuitem', { name: 'Ignore selected' }));
    expect(await screen.findByRole('dialog', { name: 'Ignore 2 findings?' })).toBeInTheDocument();
    expect(updateSeoFindingStatus).not.toHaveBeenCalled();

    const calls = vi.mocked(getProblemDashboard).mock.calls.length;
    fireEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Ignore' }));
    expect(await screen.findByText(/1 updated, 1 failed/)).toBeInTheDocument();
    expect(updateSeoFindingStatus).toHaveBeenCalledTimes(2);
    await waitFor(() => expect(vi.mocked(getProblemDashboard).mock.calls.length).toBeGreaterThan(calls));
  });

  it('hides status actions from non-admin roles', async () => {
    renderPage(['Member']);
    await screen.findByRole('table', { name: 'SEO findings' });
    fireEvent.click(screen.getByRole('checkbox', { name: 'Select all findings on this page' }));
    expect(screen.getByText('2 selected')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Bulk Actions/ })).not.toBeInTheDocument();
  });

  it('shows an access-denied state on 403 and an empty state with Clear filters', async () => {
    vi.mocked(getProblemDashboard).mockRejectedValue({ isAxiosError: true, response: { status: 403, data: {} }, message: 'Forbidden' });
    const first = renderPage();
    expect(await screen.findByText('Access denied')).toBeInTheDocument();
    first.unmount();

    vi.mocked(getProblemDashboard).mockReset().mockResolvedValue(response([]));
    renderAt(<SeoIssuesPage />, '/seo', `/seo?websiteId=${WID}&severity=Info`);
    expect(await screen.findByText('No findings match your filters')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Clear filters' })).toBeInTheDocument();
  });
});
