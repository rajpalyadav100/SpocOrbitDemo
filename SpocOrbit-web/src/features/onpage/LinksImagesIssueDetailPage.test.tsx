import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { LinksImagesIssueDetailPage } from './LinksImagesIssueDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './linksImages/linksImages.fixtures';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/linksImagesApi', () => ({ getLinksImagesIssue: vi.fn(), updateLinksImagesIssueStatus: vi.fn() }));

import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/linksImagesApi';

const url = `/on-page-seo/links-images/issues/${fx.ISSUE}?websiteId=${WID}&auditId=${pf.AUDIT}&from=${encodeURIComponent('tab=link-issues&severity=Error')}`;

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes><Route path="/on-page-seo/links-images/issues/:issueId" element={<LinksImagesIssueDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('LinksImagesIssueDetailPage (DG-ON-007)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getLinksImagesIssue).mockReset().mockResolvedValue(fx.detail());
    vi.mocked(api.updateLinksImagesIssueStatus).mockReset().mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'LINK-001', status: 'Ignored', findingsUpdated: 3 });
  });

  it('shows the issue summary, a Back link that restores the filters, and a searchable, filterable affected-pages table', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'LINK-001 — Broken Internal Link' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Back to Internal Link & Image Issues/ })).toHaveAttribute('href', '/on-page-seo/links-images?tab=link-issues&severity=Error');
    expect(await screen.findByRole('link', { name: 'AUD-20261112-001' })).toBeInTheDocument();
    expect(screen.getByText('Point the link at a working page.')).toBeInTheDocument();
    expect(await screen.findByRole('columnheader', { name: 'Broken Link (Target URL)' })).toBeInTheDocument();
    expect(api.getLinksImagesIssue).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, expect.anything());
    expect(screen.getByText('Showing the first 2 of 57 occurrences.')).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: /View details for/ })).toHaveLength(2);
    // Design gap 5: anchor text and last crawled from the backend; a missing one reads "Not available".
    expect(screen.getByRole('columnheader', { name: 'Anchor Text' })).toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: 'Last Crawled' })).toBeInTheDocument();
    expect(screen.getByText('Old pricing')).toBeInTheDocument();

    fireEvent.change(screen.getByRole('combobox', { name: /Status/ }), { target: { value: '5xx' } });
    await waitFor(() => expect(screen.getAllByRole('link', { name: /View details for/ })).toHaveLength(1));
    expect(screen.getByRole('link', { name: 'View details for /about' })).toBeInTheDocument();
  });

  it('shows evidence, rule details (detection apart from recommendation) and history from the detail payload', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'Example & Evidence' }));
    expect((await screen.findAllByText('Referring Page URL')).length).toBeGreaterThan(0);
    expect(screen.getAllByText('Validation Evidence').length).toBeGreaterThan(0);

    fireEvent.click(screen.getByRole('tab', { name: 'Rule Details' }));
    expect(screen.getByRole('heading', { name: 'Detection rule' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Recommended remediation' })).toBeInTheDocument();
    expect(screen.getByText('Rule description')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'History' }));
    expect(screen.getByRole('table', { name: 'Issue history' })).toHaveTextContent('42');
  });

  it('ignores the rule and reloads the detail; a refusal shows the permission message', async () => {
    renderPage();
    await screen.findByRole('heading', { name: /LINK-001/ });
    // GAP-22: the GAP-10 scope note — Ignore This Run is per audit, the other changes apply to the rule for the whole website.
    expect(screen.getByText(/apply to LINK-001 for this website, including future audits/)).toBeInTheDocument();
    expect(screen.queryByText('Mark as Fixed is set automatically after a passed verification.')).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Ignore Rule' }));

    await waitFor(() => expect(api.updateLinksImagesIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'Ignored' }));
    expect(await screen.findByText('Rule ignored for this website, including future audits.')).toBeInTheDocument();
    await waitFor(() => expect(vi.mocked(api.getLinksImagesIssue).mock.calls.length).toBeGreaterThan(1));

    vi.mocked(api.updateLinksImagesIssueStatus).mockRejectedValue({ response: { status: 403 } });
    fireEvent.click(await screen.findByRole('button', { name: 'Ignore Rule' }));
    expect(await screen.findByText('You do not have permission to do this for this website.')).toBeInTheDocument();
  });

  it('marks the issue as fixed for this audit only (GAP-10)', async () => {
    renderPage();
    await screen.findByRole('heading', { name: /LINK-001/ });

    fireEvent.click(screen.getByRole('button', { name: 'Mark as Fixed' }));

    await waitFor(() => expect(api.updateLinksImagesIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'Fixed' }));
    expect(await screen.findByText('Marked as fixed for this website. The next audit or a verification confirms it.')).toBeInTheDocument();
  });

  it('opens the existing Fix Center rule page for Create Fix Task, and offers no actions without a write role', async () => {
    const { unmount } = renderPage();
    expect(await screen.findByRole('link', { name: /Create Fix Task/ })).toHaveAttribute('href', expect.stringContaining(`/fix-center/rules/LINK-001?websiteId=${WID}&auditId=${pf.AUDIT}&issueId=${fx.ISSUE}`));
    unmount();

    renderPage([]);
    expect(await screen.findByText('You do not have permission to change this issue.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Ignore Rule' })).not.toBeInTheDocument();
  });
});
