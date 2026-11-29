import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { KeywordMappingPage } from './KeywordMappingPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './keywordMapping/keywordMapping.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/keywordMappingApi', () => ({
  getKeywordMappingSummary: vi.fn(), listKeywordMappings: vi.fn(), getKeywordMapping: vi.fn(), createKeywordMapping: vi.fn(), updateKeywordMapping: vi.fn(),
  deleteKeywordMapping: vi.fn(), searchKeywords: vi.fn(), listKeywordCandidates: vi.fn(), listKeywordMappingHistory: vi.fn(),
}));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/keywordMappingApi';

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(tab = 'overview', roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/keyword-mapping?${ctx}&tab=${tab}`]}>
        <Routes><Route path="/on-page-seo/keyword-mapping" element={<KeywordMappingPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

/** Opens Add Mapping and fills a valid form: a page URL, one primary and two secondary keywords. */
async function fillAddForm() {
  fireEvent.click(await screen.findByRole('button', { name: 'Add Mapping' }));
  const dialog = await screen.findByRole('dialog', { name: 'Add keyword mapping' });
  fireEvent.change(within(dialog).getByLabelText('Page URL'), { target: { value: 'https://demo.spocorbit.com/new-page' } });
  fireEvent.change(within(dialog).getByRole('combobox', { name: 'Primary keyword' }), { target: { value: 'seo audit' } });
  fireEvent.click(await within(dialog).findByRole('option', { name: /^seo audit/ }));
  for (const kw of ['seo tool', 'seo guide']) {
    fireEvent.change(within(dialog).getByRole('combobox', { name: 'Secondary keywords' }), { target: { value: kw } });
    fireEvent.click(await within(dialog).findByRole('option', { name: `Use “${kw}”` }));
  }
  return dialog;
}

describe('KeywordMappingPage (FE-ON-010)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getKeywordMappingSummary).mockReset().mockResolvedValue(fx.summary());
    vi.mocked(api.listKeywordMappings).mockReset().mockResolvedValue(fx.paged([fx.mapping()], 1842));
    vi.mocked(api.listKeywordCandidates).mockReset().mockResolvedValue(fx.paged([fx.candidate()], 28));
    vi.mocked(api.listKeywordMappingHistory).mockReset().mockResolvedValue(fx.paged([fx.historyEntry()]));
    vi.mocked(api.searchKeywords).mockReset().mockImplementation(async (_w, _a, q) => (q === 'seo audit' ? [{ keyword: 'seo audit', searchVolume: 1000, difficulty: null, rankingPosition: null, rankingUrl: null }] : []));
    vi.mocked(api.createKeywordMapping).mockReset();
    vi.mocked(api.deleteKeywordMapping).mockReset();
    vi.mocked(api.getKeywordMapping).mockReset().mockResolvedValue({ ...fx.mapping(), notes: null, primaryMetrics: null });
  });

  it('renders the dashboard metrics, charts and insights from the API; only the summary loads', async () => {
    renderPage();

    const stats = within(await screen.findByRole('list', { name: 'Keyword mapping statistics' }));
    expect(stats.getByText('10,248')).toBeInTheDocument();
    expect(stats.getByText('Cannibalization Candidates')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /Keyword Mapping Status \(Pages\): Mapped 1,842, Not Mapped 8,406/ })).toBeInTheDocument();
    expect(within(screen.getByRole('list', { name: 'Cannibalization candidates by intent' })).getByText('12 (63.2%)')).toBeInTheDocument();
    expect(screen.getByText('1,842 pages have target keyword mappings.')).toBeInTheDocument(); // backend-written insight
    expect(api.getKeywordMappingSummary).toHaveBeenCalledWith(WID, pf.AUDIT, expect.anything());
    expect(api.listKeywordMappings).not.toHaveBeenCalled();
  });

  it('shows the empty state when no mappings exist', async () => {
    vi.mocked(api.getKeywordMappingSummary).mockResolvedValue(fx.summary({ pagesMapped: 0, cannibalizationCandidates: 0 }));
    renderPage();
    expect(await screen.findByText('No keyword mappings yet')).toBeInTheDocument();
  });

  it('lists mappings with secondary keyword tags and filters on the server', async () => {
    renderPage('mapping');

    const secondary = within(await screen.findByRole('list', { name: /Secondary keywords of/ }));
    expect(secondary.getByText('seo platform')).toBeInTheDocument();
    expect(api.listKeywordMappings).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ pageNumber: 1, pageSize: 10 }), expect.anything());

    fireEvent.change(screen.getByRole('combobox', { name: /Mapping/ }), { target: { value: 'NotMapped' } });
    await waitFor(() => expect(api.listKeywordMappings).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ status: 'NotMapped', pageNumber: 1 }), expect.anything()));
    fireEvent.click(screen.getByRole('button', { name: 'Next page' }));
    await waitFor(() => expect(api.listKeywordMappings).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ status: 'NotMapped', pageNumber: 2 }), expect.anything()));
  });

  it('adds a mapping with one primary and several secondary keywords, then reloads from the backend', async () => {
    vi.mocked(api.createKeywordMapping).mockResolvedValue({ ...fx.mapping(), notes: null, primaryMetrics: null });
    renderPage('mapping');
    const dialog = await fillAddForm();

    const save = within(dialog).getByRole('button', { name: 'Save Mapping' });
    fireEvent.click(save);
    fireEvent.click(save);

    await waitFor(() => expect(api.createKeywordMapping).toHaveBeenCalledTimes(1));
    expect(api.createKeywordMapping).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({
      pageUrl: 'https://demo.spocorbit.com/new-page', primaryKeyword: 'seo audit', secondaryKeywords: ['seo tool', 'seo guide'],
    }));
    await waitFor(() => expect(api.listKeywordMappings).toHaveBeenCalledTimes(2));
    expect(api.getKeywordMappingSummary).toHaveBeenCalledTimes(2);
  });

  it('validates locally, shows backend field errors next to the field and a duplicate conflict in the form', async () => {
    renderPage('mapping');
    fireEvent.click(await screen.findByRole('button', { name: 'Add Mapping' }));
    const empty = await screen.findByRole('dialog', { name: 'Add keyword mapping' });
    fireEvent.change(within(empty).getByLabelText('Page URL'), { target: { value: 'https://other-site.com/page' } });
    fireEvent.click(within(empty).getByRole('button', { name: 'Save Mapping' }));
    expect(await within(empty).findByText('The page URL must belong to the selected website.')).toBeInTheDocument();
    expect(within(empty).getByText('Select a primary keyword.')).toBeInTheDocument();
    expect(api.createKeywordMapping).not.toHaveBeenCalled();
    fireEvent.click(within(empty).getByRole('button', { name: 'Cancel' }));

    vi.mocked(api.createKeywordMapping)
      .mockRejectedValueOnce({ response: { status: 422, data: { errors: { primaryKeyword: ['Primary keyword is too long.'] } } } })
      .mockRejectedValueOnce({ response: { status: 409, data: { errors: { keyword: ['"seo audit" is already the active primary keyword of /products/.'] } } } });
    const dialog = await fillAddForm();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save Mapping' }));
    expect(await within(dialog).findByText('Primary keyword is too long.')).toBeInTheDocument();

    fireEvent.click(within(dialog).getByRole('button', { name: 'Save Mapping' }));
    expect(await within(dialog).findByText(/conflicts with an existing keyword assignment/)).toBeInTheDocument();
    expect(screen.getByRole('dialog', { name: 'Add keyword mapping' })).toBeInTheDocument();
  });

  it('asks for confirmation before removing a mapping', async () => {
    vi.mocked(api.deleteKeywordMapping).mockResolvedValue(undefined);
    renderPage('mapping');
    fireEvent.click(await screen.findByRole('button', { name: 'More actions for /products/' }));
    fireEvent.click(screen.getByRole('menuitem', { name: 'Remove mapping' }));
    expect(api.deleteKeywordMapping).not.toHaveBeenCalled();

    fireEvent.click(await screen.findByRole('button', { name: 'Remove mapping' }));
    await waitFor(() => expect(api.deleteKeywordMapping).toHaveBeenCalledWith(WID, pf.AUDIT, 'm1'));
    await waitFor(() => expect(api.listKeywordMappings).toHaveBeenCalledTimes(2));
  });

  it('keeps editing from a user without a write role', async () => {
    renderPage('mapping', []);
    await screen.findByRole('list', { name: /Secondary keywords of/ });
    expect(screen.getByRole('button', { name: 'Add Mapping' })).toBeDisabled();
    expect(screen.queryByRole('button', { name: /Edit mapping of/ })).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /View mapping of/ })).toBeInTheDocument();
  });

  it('lists cannibalization candidates as potential issues and filters on the server', async () => {
    renderPage('cannibalization');

    const link = await screen.findByRole('link', { name: 'seo audit' });
    expect(link).toHaveAttribute('href', expect.stringContaining(`/on-page-seo/keyword-mapping/candidates/${fx.CANDIDATE}`));
    expect(screen.getByText(/not a confirmed diagnosis or ranking penalty/)).toBeInTheDocument();
    expect(screen.getByText('92%')).toBeInTheDocument();

    fireEvent.change(screen.getByRole('combobox', { name: /Impact/ }), { target: { value: 'High' } });
    await waitFor(() => expect(api.listKeywordCandidates).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ impact: 'High', pageNumber: 1 }), expect.anything()));
    fireEvent.change(screen.getByRole('combobox', { name: /Similarity/ }), { target: { value: 'high' } });
    await waitFor(() => expect(api.listKeywordCandidates).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ impact: 'High', minSimilarity: 80 }), expect.anything()));
  });

  it('shows mapping history with previous and new keywords, newest first, without filters the backend cannot honour', async () => {
    renderPage('history');

    const table = within(await screen.findByRole('table', { name: 'Mapping history' }));
    expect(table.getByText('seo tools')).toBeInTheDocument();
    expect(table.getByText('seo software')).toBeInTheDocument();
    expect(table.getByRole('columnheader', { name: 'Previous Primary Keyword' })).toBeInTheDocument();
    expect(table.getByRole('columnheader', { name: 'New Primary Keyword' })).toBeInTheDocument();
    expect(screen.queryByRole('combobox', { name: /Change type/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('searchbox')).not.toBeInTheDocument();
  });

  it('shows an error state with Retry when the summary fails', async () => {
    vi.mocked(api.getKeywordMappingSummary).mockReset().mockRejectedValue(new Error('boom'));
    renderPage();
    expect(await screen.findByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });
});
