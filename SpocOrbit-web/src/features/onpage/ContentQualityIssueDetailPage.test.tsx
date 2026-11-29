import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { ContentQualityIssueDetailPage } from './ContentQualityIssueDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './contentQuality/contentQuality.fixtures';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/contentQualityApi', () => ({
  getContentIssue: vi.fn(), listContentIssuePages: vi.fn(), getContentIssueEvidence: vi.fn(), listContentIssueHistory: vi.fn(), updateContentIssueStatus: vi.fn(),
}));

import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/contentQualityApi';

const url = `/on-page-seo/content-quality/issues/${fx.ISSUE}?websiteId=${WID}&auditId=${pf.AUDIT}&from=${encodeURIComponent('tab=issues&severity=Warning')}`;

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes><Route path="/on-page-seo/content-quality/issues/:issueId" element={<ContentQualityIssueDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('ContentQualityIssueDetailPage (DG-ON-006)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getContentIssue).mockReset().mockResolvedValue(fx.detail());
    vi.mocked(api.listContentIssuePages).mockReset().mockResolvedValue(fx.paged([fx.affectedPage()], 126));
    vi.mocked(api.getContentIssueEvidence).mockReset().mockResolvedValue(fx.evidence());
    vi.mocked(api.listContentIssueHistory).mockReset().mockResolvedValue(fx.history());
    vi.mocked(api.updateContentIssueStatus).mockReset().mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'CONTENT-002', status: 'Ignored', findingsUpdated: 126 });
  });

  it('shows the summary for the selected audit, a Back link that restores the filters, and the affected pages', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'CONTENT-002 — Similar Content (Candidate)' })).toBeInTheDocument();
    expect(api.getContentIssue).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE);
    expect(screen.getByRole('link', { name: /Back to Content Quality Issues/ })).toHaveAttribute('href', '/on-page-seo/content-quality?tab=issues&severity=Warning');
    expect(await screen.findByRole('link', { name: 'AUD-20261112-001' })).toBeInTheDocument();
    expect(screen.getByText('v1.2.0')).toBeInTheDocument();
    expect(screen.getByText('Ensure each page provides unique, valuable content.')).toBeInTheDocument();
    expect(screen.getByText('Review 126 affected page(s): decide whether to consolidate.')).toBeInTheDocument();
    expect(await screen.findByText('/products/item-1')).toBeInTheDocument();
    expect(api.listContentIssuePages).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, expect.objectContaining({ pageNumber: 1, pageSize: 10 }));
    expect(screen.getByRole('tab', { name: 'Affected Pages (126)' })).toHaveAttribute('aria-selected', 'true');
  });

  it('loads backend evidence, rule details and history only when their tab is opened', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'Example & Evidence' }));
    expect(await screen.findByText('SpocOrbit provides a comprehensive SEO audit platform')).toBeInTheDocument();
    expect(api.getContentIssueEvidence).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE);
    expect(api.listContentIssueHistory).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole('tab', { name: 'Rule Details' }));
    expect(await screen.findByText('Similar Content')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'History' }));
    expect(await screen.findByRole('table', { name: 'Issue history' })).toHaveTextContent('126');
  });

  // GAP-22: updated for GAP-18 — Mark as Fixed is enabled (unverified) and the note covers every change, not only Ignore.
  it('offers the GAP-18 status changes and says they cover the whole website', async () => {
    renderPage();
    await screen.findByRole('heading', { name: /CONTENT-002/ });

    expect(screen.getByRole('button', { name: 'Mark as Fixed' })).toBeEnabled();
    expect(screen.queryByRole('button', { name: 'Reopen' })).not.toBeInTheDocument();
    expect(screen.getByText(/applies to CONTENT-002 for this website, including future audits/)).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Ignore Rule' }));

    await waitFor(() => expect(api.updateContentIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'Ignored' }));
    expect(await screen.findByText('Rule ignored for this website.')).toBeInTheDocument();
    await waitFor(() => expect(api.getContentIssue).toHaveBeenCalledTimes(2));
  });

  it('GAP-34: offers Ignore This Run for this audit, and an issue ignored this run can only be reopened', async () => {
    vi.mocked(api.updateContentIssueStatus).mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'CONTENT-002', status: 'IgnoredThisRun', findingsUpdated: 0 });
    const { unmount } = renderPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Ignore This Run' }));

    await waitFor(() => expect(api.updateContentIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'IgnoredThisRun' }));
    expect(await screen.findByText('Issue ignored for this audit only.')).toBeInTheDocument();
    await waitFor(() => expect(api.getContentIssue).toHaveBeenCalledTimes(2));
    unmount();

    vi.mocked(api.getContentIssue).mockResolvedValue(fx.detail({ issue: fx.issue({ status: 'IgnoredThisRun' }) }));
    renderPage();
    expect(await screen.findByRole('button', { name: 'Reopen' })).toBeEnabled();
    expect(screen.queryByRole('button', { name: 'Ignore This Run' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Ignore Rule' })).not.toBeInTheDocument();
  });

  it('shows a permission message when the status change is refused', async () => {
    vi.mocked(api.updateContentIssueStatus).mockRejectedValue({ response: { status: 403 } });
    renderPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Ignore Rule' }));

    expect(await screen.findByText('You do not have permission to do this for this website.')).toBeInTheDocument();
    expect(api.getContentIssue).toHaveBeenCalledTimes(1);
  });

  it('GAP-23: opens the Fix Center rule page for Create Fix Task, and hides it without a write role', async () => {
    const { unmount } = renderPage();
    expect(await screen.findByRole('link', { name: /Create Fix Task/ })).toHaveAttribute('href', expect.stringContaining(`/fix-center/rules/CONTENT-002?websiteId=${WID}&auditId=${pf.AUDIT}&issueId=${fx.ISSUE}`));
    unmount();

    renderPage([]);
    await screen.findByRole('heading', { name: /CONTENT-002/ });
    expect(screen.queryByRole('link', { name: /Create Fix Task/ })).not.toBeInTheDocument();
  });
});
