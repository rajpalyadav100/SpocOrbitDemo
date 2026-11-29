import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { SitemapIssueDetailPage } from './SitemapIssueDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './sitemap/sitemap.fixtures';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/sitemapApi', () => ({ getSitemapIssue: vi.fn(), updateSitemapIssueStatus: vi.fn() }));

import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/sitemapApi';

const url = `/on-page-seo/sitemaps/issues/${fx.ISSUE}?websiteId=${WID}&auditId=${pf.AUDIT}&from=${encodeURIComponent('tab=issues&severity=Error')}`;

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes><Route path="/on-page-seo/sitemaps/issues/:issueId" element={<SitemapIssueDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('SitemapIssueDetailPage (FE-ON-008)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getSitemapIssue).mockReset().mockResolvedValue(fx.issueDetail());
    vi.mocked(api.updateSitemapIssueStatus).mockReset().mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'SM-001', status: 'IgnoredThisRun', updatedFindings: 0 });
  });

  it('shows the issue summary, a Back link that restores the filters, and a searchable affected-URLs table', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'SM-001 — Invalid Sitemap XML' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Back to Sitemap Issues/ })).toHaveAttribute('href', '/on-page-seo/sitemaps?tab=issues&severity=Error');
    expect(await screen.findByRole('link', { name: 'AUD-20261112-001' })).toBeInTheDocument();
    expect(await screen.findByText('Malformed entry')).toBeInTheDocument();
    expect(screen.getByText('Showing the first 2 of 37 affected URLs.')).toBeInTheDocument();
    expect(api.getSitemapIssue).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, expect.anything());

    fireEvent.change(screen.getByRole('searchbox', { name: 'Search affected URLs' }), { target: { value: 'invalid tag' } });
    await waitFor(() => expect(screen.queryByText('Malformed entry')).not.toBeInTheDocument());
    expect(screen.getByText('Invalid tag')).toBeInTheDocument();
  });

  it('shows the evidence and the rule details with the recommended correction', async () => {
    renderPage();

    fireEvent.click(await screen.findByRole('tab', { name: 'Example & Evidence' }));
    expect(await within(screen.getByRole('tabpanel')).findByText('XML parse error: mismatched tag at line 12')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'Rule Details' }));
    expect(within(screen.getByRole('tabpanel')).getByText('Fix the XML syntax error in the sitemap file.')).toBeInTheDocument();
  });

  it('GAP-24: offers Create Fix Task and the shared status actions, sends Ignore This Run to the status API and reloads the issue', async () => {
    renderPage();

    expect(await screen.findByRole('link', { name: /Create Fix Task/ })).toHaveAttribute('href', expect.stringContaining('/fix-center'));
    expect(screen.getByRole('button', { name: 'Mark as Fixed' })).toBeEnabled();
    const loads = vi.mocked(api.getSitemapIssue).mock.calls.length;

    fireEvent.click(screen.getByRole('button', { name: 'Ignore This Run' }));

    await waitFor(() => expect(api.updateSitemapIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'IgnoredThisRun' }));
    await waitFor(() => expect(vi.mocked(api.getSitemapIssue).mock.calls.length).toBeGreaterThan(loads));
  });

  it('hides the write actions from a user without a write role', async () => {
    renderPage([]);

    await screen.findByRole('heading', { name: 'SM-001 — Invalid Sitemap XML' });
    expect(screen.queryByRole('link', { name: /Create Fix Task/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Mark as Fixed' })).not.toBeInTheDocument();
    expect(screen.getByText('You do not have permission to change this issue.')).toBeInTheDocument();
  });
});
