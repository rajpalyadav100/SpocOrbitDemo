import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { StructuredDataIssueDetailPage } from './StructuredDataIssueDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './structuredData/structuredData.fixtures';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/structuredDataApi', () => ({ getStructuredDataIssue: vi.fn(), updateStructuredDataIssueStatus: vi.fn() }));

import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/structuredDataApi';

const url = `/on-page-seo/structured-data/issues/${fx.ISSUE}?websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({ reducer: { auth: authReducer }, preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes><Route path="/on-page-seo/structured-data/issues/:issueId" element={<StructuredDataIssueDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('StructuredDataIssueDetailPage (FE-ON-009)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getStructuredDataIssue).mockReset().mockResolvedValue(fx.issueDetail());
    vi.mocked(api.updateStructuredDataIssueStatus).mockReset().mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'SD-002', status: 'Ignored', updatedFindings: 1 });
  });

  it('shows the summary, recommendation and the evidence snippet from the backend', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'SD-002 — Missing Required Property' })).toBeInTheDocument();
    expect(api.getStructuredDataIssue).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, expect.anything());
    expect(screen.getAllByText('Add the required property for the detected schema type.').length).toBeGreaterThan(0);
    expect(screen.getAllByText('v1.0.0', { selector: 'dd' }).length).toBeGreaterThan(0); // rule and validator versions

    fireEvent.click(screen.getByRole('tab', { name: 'Example & Evidence' }));
    expect(screen.getByLabelText('Evidence snippet')).toHaveTextContent('"@type": "Article"');
    expect(screen.getByText('Missing "headline"')).toBeInTheDocument();
  });

  it('ignores the issue for this audit after confirmation and re-reads the detail (GAP-10)', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'SD-002 — Missing Required Property' });
    expect(screen.queryByText('Mark as Fixed is set automatically after a passed verification.')).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Ignore This Run' }));
    fireEvent.click(await screen.findByRole('button', { name: 'Ignore issue' }));

    await waitFor(() => expect(api.updateStructuredDataIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'IgnoredThisRun' }));
    await waitFor(() => expect(api.getStructuredDataIssue).toHaveBeenCalledTimes(2));
  });

  it('marks the issue as fixed without a confirmation (GAP-10)', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'SD-002 — Missing Required Property' });

    fireEvent.click(screen.getByRole('button', { name: 'Mark as Fixed' }));

    await waitFor(() => expect(api.updateStructuredDataIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'Fixed' }));
  });
});
