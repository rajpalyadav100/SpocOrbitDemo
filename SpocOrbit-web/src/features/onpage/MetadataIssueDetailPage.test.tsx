import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { MetadataIssueDetailPage } from './MetadataIssueDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './metadata/metadata.fixtures';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/metadataAnalysisApi', () => ({ getMetadataIssue: vi.fn(), listMetadataIssuePages: vi.fn(), updateMetadataIssueStatus: vi.fn() }));

import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/metadataAnalysisApi';

const url = `/on-page-seo/metadata-headings/issues/${fx.ISSUE}?websiteId=${WID}&auditId=${pf.AUDIT}&from=${encodeURIComponent('tab=metadata&severity=Error')}`;

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes><Route path="/on-page-seo/metadata-headings/issues/:issueId" element={<MetadataIssueDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('MetadataIssueDetailPage (DG-ON-005)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getMetadataIssue).mockReset().mockResolvedValue(fx.detail());
    vi.mocked(api.listMetadataIssuePages).mockReset().mockResolvedValue(fx.paged([fx.affectedPage()], 118));
    vi.mocked(api.updateMetadataIssueStatus).mockReset().mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'META-003', status: 'Fixed', updatedFindings: 118 });
  });

  it('shows the summary for the selected audit, a Back link that restores the issue filters, and the affected pages', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'META-003 — Missing Meta Description' })).toBeInTheDocument();
    expect(api.getMetadataIssue).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE);
    expect(screen.getByRole('link', { name: /Back to Metadata Issues/ })).toHaveAttribute('href', '/on-page-seo/metadata-headings?tab=metadata&severity=Error');
    expect(screen.getByText('5.0%')).toBeInTheDocument();
    expect(await screen.findByRole('link', { name: 'AUD-20261112-001' })).toBeInTheDocument();
    expect(screen.getByText('Write a unique summary for each page.')).toBeInTheDocument();
    expect(screen.getByText(/120-160 characters \(guidance/)).toBeInTheDocument();
    expect(await screen.findByText('/products/item-1')).toBeInTheDocument();
    expect(api.listMetadataIssuePages).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, expect.objectContaining({ pageNumber: 1, pageSize: 10 }));
    expect(screen.getByRole('tab', { name: 'Affected Pages (118)' })).toHaveAttribute('aria-selected', 'true');
  });

  it('switches between the Evidence, Rule Details and History tabs', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'Example & Evidence' }));
    expect(await screen.findByText('No meta description tag found')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'Rule Details' }));
    expect(await screen.findByText('Update 118 affected page(s).')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'History' }));
    expect(await screen.findByRole('table', { name: 'Issue history' })).toHaveTextContent('118');
  });

  it('GAP-24: offers the shared status actions, sends Mark as Fixed to the status API and reloads the issue', async () => {
    renderPage();
    await screen.findByRole('heading', { name: /META-003/ });
    for (const name of ['Mark In Review', 'Accept', 'Mark as Fixed', 'Ignore This Run', 'Ignore Rule']) {
      expect(screen.getByRole('button', { name })).toBeEnabled();
    }
    const loads = vi.mocked(api.getMetadataIssue).mock.calls.length;

    fireEvent.click(screen.getByRole('button', { name: 'Mark as Fixed' }));

    await waitFor(() => expect(api.updateMetadataIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'Fixed' }));
    await waitFor(() => expect(vi.mocked(api.getMetadataIssue).mock.calls.length).toBeGreaterThan(loads));
  });

  it('GAP-23: opens the Fix Center rule page for Create Fix Task, and hides it without a write role', async () => {
    const { unmount } = renderPage();
    expect(await screen.findByRole('link', { name: /Create Fix Task/ })).toHaveAttribute('href', expect.stringContaining(`/fix-center/rules/META-003?websiteId=${WID}&auditId=${pf.AUDIT}&issueId=${fx.ISSUE}`));
    unmount();

    renderPage([]);
    await screen.findByRole('heading', { name: /META-003/ });
    expect(screen.queryByRole('link', { name: /Create Fix Task/ })).not.toBeInTheDocument();
  });
});
