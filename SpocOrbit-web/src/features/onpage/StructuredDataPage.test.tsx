import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { StructuredDataPage } from './StructuredDataPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './structuredData/structuredData.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/structuredDataApi', () => ({
  getStructuredDataSummary: vi.fn(), runStructuredDataAnalysis: vi.fn(), listStructuredDataIssues: vi.fn(), listStructuredDataPages: vi.fn(),
  listStructuredDataEntities: vi.fn(), updateStructuredDataIssueStatus: vi.fn(), exportStructuredData: vi.fn(),
}));
vi.mock('./metadata/lib', async (original) => ({ ...(await original<typeof import('./metadata/lib')>()), saveBlob: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/structuredDataApi';
import { saveBlob } from './metadata/lib';

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(roles: string[] = ['Owner'], query = ctx) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/structured-data?${query}`]}>
        <Routes><Route path="/on-page-seo/structured-data" element={<StructuredDataPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('StructuredDataPage (FE-ON-009)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getStructuredDataSummary).mockReset().mockResolvedValue(fx.summary());
    vi.mocked(api.listStructuredDataIssues).mockReset().mockResolvedValue(fx.paged([fx.issue()], 406));
    vi.mocked(api.listStructuredDataPages).mockReset().mockResolvedValue(fx.paged([]));
    vi.mocked(api.listStructuredDataEntities).mockReset().mockResolvedValue(fx.paged([fx.entity()], 24891));
    vi.mocked(api.runStructuredDataAnalysis).mockReset();
    vi.mocked(api.updateStructuredDataIssueStatus).mockReset();
    vi.mocked(api.exportStructuredData).mockReset();
    vi.mocked(saveBlob).mockReset();
  });

  it('renders the cards, distributions, insights and tab counts from the API; only the Issues tab loads', async () => {
    renderPage();

    const stats = within(await screen.findByRole('list', { name: 'Structured data statistics' }));
    expect(stats.getByText('24,891')).toBeInTheDocument();
    expect(stats.getByText('Schema Types')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /Validation Status: Valid 21,963, Invalid 1,182, Warning 1,746/ })).toBeInTheDocument();
    expect(screen.getByText('7,362 pages contain valid structured data.')).toBeInTheDocument(); // backend-written insight
    expect(screen.getAllByText('v1.0.0').length).toBeGreaterThan(0); // validator version
    expect(screen.getByRole('tab', { name: 'Issues (406)' })).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByRole('link', { name: 'SD-002' })).toHaveAttribute('href', expect.stringContaining(`/on-page-seo/structured-data/issues/${fx.ISSUE}`));
    expect(api.listStructuredDataIssues).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ pageNumber: 1, pageSize: 10 }), expect.anything());
    expect(api.listStructuredDataEntities).not.toHaveBeenCalled();
  });

  it('shows the not-analyzed state before a first run and the error state when the summary fails', async () => {
    vi.mocked(api.getStructuredDataSummary).mockResolvedValue(fx.summary({ status: 'NotEvaluated' }));
    const first = renderPage();
    expect(await screen.findByText('This audit has not been analyzed yet')).toBeInTheDocument();
    first.unmount();

    vi.mocked(api.getStructuredDataSummary).mockReset().mockRejectedValue(new Error('boom'));
    renderPage();
    expect(await screen.findByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });

  it('filters and pages the Issues tab on the server, and opens the entity list from the Schema Entities tab', async () => {
    renderPage();
    await screen.findByRole('link', { name: 'SD-002' });

    fireEvent.change(screen.getByRole('combobox', { name: /Severity/ }), { target: { value: 'Error' } });
    await waitFor(() => expect(api.listStructuredDataIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', pageNumber: 1 }), expect.anything()));
    fireEvent.click(screen.getByRole('button', { name: 'Next page' }));
    await waitFor(() => expect(api.listStructuredDataIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', pageNumber: 2 }), expect.anything()));

    fireEvent.click(screen.getByRole('tab', { name: 'Schema Entities (24,891)' }));
    expect(await screen.findByRole('link', { name: 'Wireless Headphones' })).toBeInTheDocument();
    expect(api.listStructuredDataEntities).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ pageNumber: 1 }), expect.anything());
  });

  it('Run Analysis calls the run API once and reports the request', async () => {
    vi.mocked(api.runStructuredDataAnalysis).mockResolvedValue({ auditId: pf.AUDIT, runId: 'r1', status: 'Pending', message: '', alreadyInProgress: false });
    renderPage();

    const run = await screen.findByRole('button', { name: 'Run Analysis' });
    await waitFor(() => expect(run).toBeEnabled());
    fireEvent.click(run);
    fireEvent.click(run);

    await waitFor(() => expect(api.runStructuredDataAnalysis).toHaveBeenCalledTimes(1));
    expect(await screen.findByText(/Analysis requested\. Status: Queued\./)).toBeInTheDocument();
  });

  it('exports the Issues tab with its filters and saves the server file (GAP-07)', async () => {
    const blob = new Blob(['csv']);
    vi.mocked(api.exportStructuredData).mockResolvedValue({ blob, filename: 'structured-data-issues.csv' });
    renderPage(['Owner'], `${ctx}&tab=issues&severity=Error&rule=SD-002`);
    const button = await screen.findByRole('button', { name: 'Export CSV' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    await waitFor(() => expect(saveBlob).toHaveBeenCalledWith(blob, 'structured-data-issues.csv'));
    expect(api.exportStructuredData).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ scope: 'issues', severity: 'Error', ruleCode: 'SD-002' }));
    expect(await screen.findByText('Export ready: structured-data-issues.csv.')).toBeInTheDocument();
  });

  it('shows the mapped error when the export is refused, and saves nothing (GAP-07)', async () => {
    vi.mocked(api.exportStructuredData).mockRejectedValue({ response: { status: 409 } });
    renderPage(['Owner'], `${ctx}&tab=entities`);
    const button = await screen.findByRole('button', { name: 'Export CSV' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    expect(await screen.findByText('This audit has not been analyzed yet. Run the analysis, then export.')).toBeInTheDocument();
    expect(api.exportStructuredData).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ scope: 'entities' }));
    expect(saveBlob).not.toHaveBeenCalled();
  });

  it('keeps Export CSV disabled on a tab without an export (GAP-07)', async () => {
    renderPage(['Owner'], `${ctx}&tab=pages`);
    await screen.findByRole('tab', { name: /Affected Pages/, selected: true });
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeDisabled();
  });

  it('asks for confirmation before ignoring an issue, then reloads from the backend', async () => {
    vi.mocked(api.updateStructuredDataIssueStatus).mockResolvedValue({ issueId: fx.ISSUE, ruleCode: 'SD-002', status: 'Ignored', updatedFindings: 1 });
    renderPage();
    await screen.findByRole('link', { name: 'SD-002' });

    fireEvent.click(screen.getByRole('button', { name: 'More actions for SD-002' }));
    fireEvent.click(screen.getByRole('menuitem', { name: 'Ignore This Run' }));
    expect(api.updateStructuredDataIssueStatus).not.toHaveBeenCalled();
    fireEvent.click(await screen.findByRole('button', { name: 'Ignore issue' }));

    await waitFor(() => expect(api.updateStructuredDataIssueStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ISSUE, { status: 'IgnoredThisRun' }));
    await waitFor(() => expect(api.listStructuredDataIssues).toHaveBeenCalledTimes(2));
  });

  it('hides the issue actions from a user without a write role', async () => {
    renderPage([]);
    await screen.findByRole('link', { name: 'SD-002' });
    fireEvent.click(screen.getByRole('button', { name: 'More actions for SD-002' }));
    expect(screen.queryByRole('menuitem', { name: 'Ignore This Run' })).not.toBeInTheDocument();
    expect(screen.queryByRole('menuitem', { name: 'Create Fix Task' })).not.toBeInTheDocument();
    expect(screen.getByRole('menuitem', { name: 'View details' })).toBeInTheDocument();
  });
});
