import { describe, it, expect, vi, beforeEach } from 'vitest';
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { MetadataHeadingPage } from './MetadataHeadingPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './metadata/metadata.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/metadataAnalysisApi', () => ({
  getMetadataSummary: vi.fn(), runMetadataAnalysis: vi.fn(), listMetadataPages: vi.fn(), listMetadataIssues: vi.fn(),
  listMetadataRecommendations: vi.fn(), exportMetadataAnalysis: vi.fn(),
}));
vi.mock('./metadata/lib', async (original) => ({ ...(await original<typeof import('./metadata/lib')>()), saveBlob: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/metadataAnalysisApi';
import { saveBlob } from './metadata/lib';

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;
const statsList = () => screen.findByRole('list', { name: 'Metadata and heading statistics' });

function renderPage(search = ctx) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles: ['Owner'] } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/metadata-headings?${search}`]}>
        <Routes><Route path="/on-page-seo/metadata-headings" element={<MetadataHeadingPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('MetadataHeadingPage (DG-ON-005)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getMetadataSummary).mockReset().mockResolvedValue(fx.summary());
    vi.mocked(api.listMetadataPages).mockReset().mockResolvedValue(fx.paged([fx.pageRow()], 2348));
    vi.mocked(api.listMetadataIssues).mockReset().mockResolvedValue(fx.paged([fx.issue()]));
    vi.mocked(api.listMetadataRecommendations).mockReset().mockResolvedValue([fx.recommendation()]);
    vi.mocked(api.runMetadataAnalysis).mockReset();
    vi.mocked(api.exportMetadataAnalysis).mockReset();
    vi.mocked(saveBlob).mockReset();
  });

  it('highlights the tab and renders the cards, panels and tab counts from the API; only the Pages tab loads', async () => {
    renderPage();

    expect(screen.getByRole('link', { name: /Metadata & Headings/ })).toHaveAttribute('aria-current', 'page');
    const stats = within(await statsList());
    expect(stats.getByText('2,274')).toBeInTheDocument();
    expect(stats.getByText('96.9%')).toBeInTheDocument();
    expect(stats.getByText('182')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /Proper \(Single H1\) 2,282 \(97\.2%\), Multiple H1 26 \(1\.1%\), Missing H1 64 \(2\.7%\)/ })).toBeInTheDocument();
    expect(screen.getByText('64 pages are missing an H1')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Pages (2,348)' })).toHaveAttribute('aria-selected', 'true');
    expect(screen.getByRole('tab', { name: 'Metadata Issues (182)' })).toBeInTheDocument();
    expect(await screen.findByText('/products')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Heading Issues (64)' })).toBeInTheDocument();
    expect(api.listMetadataIssues).not.toHaveBeenCalled();
    expect(api.listMetadataRecommendations).not.toHaveBeenCalled();
  });

  it('filters the Pages table server-side and opens a filtered Metadata Issues tab from a type bar', async () => {
    renderPage();
    await screen.findByText('/products');

    fireEvent.change(screen.getByRole('combobox', { name: /Indexability/ }), { target: { value: 'Noindex' } });
    await waitFor(() => expect(api.listMetadataPages).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ indexability: 'Noindex', pageNumber: 1 })));

    fireEvent.click(screen.getByRole('button', { name: /Show Missing Title issues, 92 pages affected/ }));
    await waitFor(() => expect(api.listMetadataIssues).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ issueType: 'Metadata', ruleCode: 'META-001' })));
    expect(screen.getByRole('tab', { name: 'Metadata Issues (182)' })).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByRole('link', { name: 'Missing Meta Description' })).toHaveAttribute('href', expect.stringContaining('/on-page-seo/metadata-headings/issues/'));
  });

  it('shows recommendations from the backend and links each one to its issue by rule code', async () => {
    renderPage(`${ctx}&tab=recommendations`);

    const link = await screen.findByRole('link', { name: 'Missing Meta Description' });
    expect(link).toHaveAttribute('href', expect.stringContaining(`/issues/${fx.ISSUE}`));
    expect(api.listMetadataRecommendations).toHaveBeenCalledWith(WID, pf.AUDIT);
    expect(screen.getByText('Write a unique summary for each page.')).toBeInTheDocument();
  });

  it('runs the analysis once on a double click and shows the status returned', async () => {
    vi.mocked(api.runMetadataAnalysis).mockImplementation(() => new Promise((r) => setTimeout(() => r({ auditId: pf.AUDIT, evaluationId: 'e1', status: 'Pending', message: 'queued', alreadyInProgress: false }), 20)));
    renderPage();
    const button = await screen.findByRole('button', { name: 'Run Analysis' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);
    fireEvent.click(button);

    expect(await screen.findByText(/Status: Queued/)).toBeInTheDocument();
    expect(api.runMetadataAnalysis).toHaveBeenCalledTimes(1);
    expect(api.runMetadataAnalysis).toHaveBeenCalledWith(WID, pf.AUDIT);
  });

  it('exports with the selected website, audit and active filters and saves the server file', async () => {
    const blob = new Blob(['csv']);
    vi.mocked(api.exportMetadataAnalysis).mockResolvedValue({ blob, filename: 'metadata-pages.csv' });
    renderPage(`${ctx}&tab=pages&indexability=Noindex&q=blog`);
    const button = await screen.findByRole('button', { name: 'Export CSV' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    await waitFor(() => expect(saveBlob).toHaveBeenCalledWith(blob, 'metadata-pages.csv'));
    expect(api.exportMetadataAnalysis).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ scope: 'pages', indexability: 'Noindex', search: 'blog' }));
  });

  it('never shows a slower response from the previously selected audit', async () => {
    let resolveFirst: (v: ReturnType<typeof fx.summary>) => void = () => {};
    vi.mocked(api.getMetadataSummary).mockImplementation((_w, a) => (
      a === pf.AUDIT ? new Promise((r) => { resolveFirst = r; }) : Promise.resolve(fx.summary({ auditId: a, totalPagesAnalyzed: 100 }))
    ));
    renderPage();

    fireEvent.change(await screen.findByLabelText('Audit Run'), { target: { value: pf.OLDER_AUDIT } });
    expect(await within(await statsList()).findByText('100')).toBeInTheDocument();

    await act(async () => resolveFirst(fx.summary({ totalPagesAnalyzed: 9999 })));

    expect(within(await statsList()).queryByText('9,999')).not.toBeInTheDocument();
    expect(within(await statsList()).getByText('100')).toBeInTheDocument();
  });

  it('shows an error with a retry instead of loading forever when the summary fails', async () => {
    vi.mocked(api.getMetadataSummary).mockRejectedValue({ response: { status: 500 }, message: 'boom' });
    renderPage();

    expect(await screen.findByRole('button', { name: 'Retry' })).toBeInTheDocument();
    expect(screen.queryByRole('status', { name: 'Loading metadata analysis' })).not.toBeInTheDocument();
  });
});
