import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { LinksImagesPage } from './LinksImagesPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './linksImages/linksImages.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/linksImagesApi', () => ({
  getLinksImagesSummary: vi.fn(), listLinksImagesIssues: vi.fn(), listInternalLinks: vi.fn(), listImages: vi.fn(), updateLinksImagesIssueStatus: vi.fn(),
  exportLinksImages: vi.fn(), runLinksImagesAnalysis: vi.fn(),
}));
vi.mock('../fixes/lib/code', () => ({ copyText: vi.fn().mockResolvedValue('copied') }));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import { copyText } from '../fixes/lib/code';
import * as api from '../../api/linksImagesApi';

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/links-images?${ctx}`]}>
        <Routes><Route path="/on-page-seo/links-images" element={<LinksImagesPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('LinksImagesPage (DG-ON-007)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getLinksImagesSummary).mockReset().mockResolvedValue(fx.summary());
    vi.mocked(api.listLinksImagesIssues).mockReset().mockResolvedValue(fx.paged([fx.issue()], 25));
    vi.mocked(api.listInternalLinks).mockReset().mockResolvedValue(fx.paged([fx.linkRow()], 18420));
    vi.mocked(api.listImages).mockReset().mockResolvedValue(fx.paged([fx.imageRow()], 9604));
    vi.mocked(api.updateLinksImagesIssueStatus).mockReset().mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'LINK-001', status: 'Ignored', findingsUpdated: 3 });
    vi.mocked(api.runLinksImagesAnalysis).mockReset();
    vi.mocked(api.exportLinksImages).mockReset();
  });

  it('renders the cards, panels, insights and tab counts from the API; only the Link Issues tab loads', async () => {
    // GAP-11: the change figures come from the backend summary; the page requests only the selected audit's summary and derives nothing.
    vi.mocked(api.getLinksImagesSummary).mockResolvedValue(fx.summary({ changes: { totalInternalLinks: 8.4, brokenInternalLinks: -30 } }));
    renderPage();

    const stats = within(await screen.findByRole('list', { name: 'Links and images statistics' }));
    expect(stats.getByText('18,420')).toBeInTheDocument();
    expect(await stats.findByText(/\+8\.4%/)).toBeInTheDocument();
    expect(stats.getByText(/-30%/)).toBeInTheDocument();
    expect(stats.getAllByText(/compared with the previous audit/)).toHaveLength(2);
    expect(api.getLinksImagesSummary).toHaveBeenCalledTimes(1);
    expect(api.getLinksImagesSummary).toHaveBeenCalledWith(WID, pf.AUDIT, expect.anything());
    expect(stats.getByText('Orphan Page Candidates')).toBeInTheDocument();
    expect(stats.getByText('311')).toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Link issues by type' })).toHaveTextContent('Broken Internal Link');
    expect(screen.getByRole('img', { name: /Linked Pages 2,200, Low Linked Pages 121, Orphan Candidates 27/ })).toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Image issues by type' })).toHaveTextContent('Large Image Payload');
    expect(screen.getByText('42 broken internal links were found')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Link Issues (6)' })).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByRole('link', { name: 'LINK-001' })).toBeInTheDocument();
    expect(api.listLinksImagesIssues).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ type: 'Link', pageNumber: 1, pageSize: 10 }), expect.anything());
    expect(api.listInternalLinks).not.toHaveBeenCalled();
    expect(api.listImages).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: 'Run Analysis' })).toBeEnabled();

    fireEvent.click(screen.getByRole('button', { name: 'Show Broken Internal Link issues, 42' }));
    await waitFor(() => expect(api.listLinksImagesIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ type: 'Link', ruleCode: 'LINK-001' }), expect.anything()));
  });

  it('filters and pages server-side, switches tabs and copies a URL', async () => {
    renderPage();
    await screen.findByRole('link', { name: 'LINK-001' });

    fireEvent.change(screen.getByRole('combobox', { name: /Severity/ }), { target: { value: 'Error' } });
    await waitFor(() => expect(api.listLinksImagesIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', pageNumber: 1 }), expect.anything()));

    fireEvent.click(screen.getByRole('button', { name: 'Next page' }));
    await waitFor(() => expect(api.listLinksImagesIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', pageNumber: 2 }), expect.anything()));

    fireEvent.click(screen.getByRole('tab', { name: 'Internal Links (18,420)' }));
    fireEvent.change(await screen.findByRole('combobox', { name: /Link Status/ }), { target: { value: '4xx' } });
    await waitFor(() => expect(api.listInternalLinks).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ status: '4xx', pageNumber: 1 }), expect.anything()));
    expect(api.listLinksImagesIssues).toHaveBeenCalledTimes(3);

    fireEvent.click(await screen.findByRole('button', { name: 'Copy URL https://demo.spocorbit.com/old-page' }));
    await waitFor(() => expect(copyText).toHaveBeenCalledWith('https://demo.spocorbit.com/old-page'));
  });

  it('ignores a rule from the row menu, then reloads the table and the counts', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('button', { name: 'More actions for LINK-001' }));
    expect(screen.getByRole('menuitem', { name: 'Create Fix Task' })).toHaveAttribute('href', expect.stringContaining('/fix-center/rules/LINK-001'));

    fireEvent.click(screen.getByRole('menuitem', { name: 'Ignore Rule' }));

    await waitFor(() => expect(api.updateLinksImagesIssueStatus).toHaveBeenCalledTimes(1));
    expect(api.updateLinksImagesIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'Ignored' });
    expect(await screen.findByText('Rule ignored for this website, including future audits.')).toBeInTheDocument();
    await waitFor(() => expect(vi.mocked(api.getLinksImagesSummary).mock.calls.filter((c) => c[1] === pf.AUDIT)).toHaveLength(2));
    await waitFor(() => expect(api.listLinksImagesIssues).toHaveBeenCalledTimes(2));
  });

  it('hides the status actions from a user without a write role', async () => {
    renderPage([]);
    fireEvent.click(await screen.findByRole('button', { name: 'More actions for LINK-001' }));

    expect(screen.getByRole('menuitem', { name: 'View details' })).toBeInTheDocument();
    expect(screen.queryByRole('menuitem', { name: 'Ignore Rule' })).not.toBeInTheDocument();
    expect(screen.queryByRole('menuitem', { name: 'Create Fix Task' })).not.toBeInTheDocument();
  });

  it('shows empty, summary-error and failed-export states without breaking the page', async () => {
    vi.mocked(api.listLinksImagesIssues).mockResolvedValue(fx.paged([]));
    vi.mocked(api.exportLinksImages).mockRejectedValue({ response: { status: 403 } });
    renderPage();

    expect(await screen.findByText('No link issues found')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Export CSV' }));
    expect(await screen.findByText('You do not have permission to do this for this website.')).toBeInTheDocument();
    expect(api.exportLinksImages).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ scope: 'issues', type: 'Link' }));
  });

  it('starts Run Analysis once even when clicked twice', async () => {
    vi.mocked(api.runLinksImagesAnalysis).mockReturnValue(new Promise(() => {}));
    renderPage();
    const run = await screen.findByRole('button', { name: 'Run Analysis' });

    fireEvent.click(run);
    fireEvent.click(run);

    expect(api.runLinksImagesAnalysis).toHaveBeenCalledTimes(1);
    expect(api.runLinksImagesAnalysis).toHaveBeenCalledWith(WID, pf.AUDIT);
    expect(screen.getByRole('button', { name: 'Starting…' })).toBeDisabled();
  });

  it('shows an error alert when the summary fails', async () => {
    vi.mocked(api.getLinksImagesSummary).mockRejectedValue(new Error('Summary unavailable'));
    renderPage();

    expect(await screen.findByText(/Summary unavailable/)).toBeInTheDocument();
    expect(screen.queryByRole('tab', { name: /Link Issues/ })).not.toBeInTheDocument();
  });
});
