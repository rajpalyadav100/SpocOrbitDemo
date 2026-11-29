import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { TechnicalSeoPage } from './TechnicalSeoPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './technical/technical.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));
vi.mock('../../api/technicalSeoApi', () => ({
  getTechnicalSummary: vi.fn(), runRuleEngine: vi.fn(), listTechnicalFindings: vi.fn(), listIndexability: vi.fn(), listCanonicals: vi.fn(),
  listRedirects: vi.fn(), listRobots: vi.fn(), listResponseHeaders: vi.fn(), listTechnicalRuns: vi.fn(), getTechnicalTrends: vi.fn(),
  listTechnicalRules: vi.fn(), updateTechnicalRule: vi.fn(), exportTechnicalSeo: vi.fn(), updateTechnicalFindingStatus: vi.fn(),
}));
vi.mock('./metadata/lib', async (original) => ({ ...(await original<typeof import('./metadata/lib')>()), saveBlob: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/technicalSeoApi';
import { saveBlob } from './metadata/lib';

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(search = ctx, roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/technical-seo?${search}`]}>
        <Routes><Route path="/on-page-seo/technical-seo" element={<TechnicalSeoPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('TechnicalSeoPage (DG-ON-004)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getTechnicalSummary).mockReset().mockResolvedValue(fx.summary());
    vi.mocked(api.listTechnicalFindings).mockReset().mockResolvedValue(fx.paged([fx.finding()]));
    vi.mocked(api.listTechnicalRuns).mockReset().mockResolvedValue(fx.runs);
    vi.mocked(api.getTechnicalTrends).mockReset().mockResolvedValue(fx.trends);
    vi.mocked(api.runRuleEngine).mockReset();
    vi.mocked(api.listTechnicalRules).mockReset().mockResolvedValue([fx.rule()]);
    vi.mocked(api.exportTechnicalSeo).mockReset();
    vi.mocked(saveBlob).mockReset();
    vi.mocked(api.updateTechnicalFindingStatus).mockReset().mockResolvedValue({ issueId: fx.FINDING, ruleCode: 'TECH-001', status: 'Fixed', updatedFindings: 92 });
  });

  it('GAP-24: offers the shared status actions in the rule row menu, sends the change and reloads the rule results', async () => {
    renderPage(`${ctx}&tab=rules`);
    fireEvent.click(await screen.findByRole('button', { name: 'More actions for TECH-001' }));
    const loads = vi.mocked(api.listTechnicalFindings).mock.calls.length;

    fireEvent.click(screen.getByRole('menuitem', { name: 'Mark as Fixed' }));

    await waitFor(() => expect(api.updateTechnicalFindingStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.FINDING, { status: 'Fixed' }));
    await waitFor(() => expect(vi.mocked(api.listTechnicalFindings).mock.calls.length).toBeGreaterThan(loads));
  });

  it('exports the active tab with its filters and saves the server file (GAP-05)', async () => {
    const blob = new Blob(['csv']);
    vi.mocked(api.exportTechnicalSeo).mockResolvedValue({ blob, filename: 'technical-seo-findings.csv' });
    renderPage(`${ctx}&tab=rules&severity=Error&category=Page%20Structure&q=title`);
    const button = await screen.findByRole('button', { name: 'Export CSV' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    await waitFor(() => expect(saveBlob).toHaveBeenCalledWith(blob, 'technical-seo-findings.csv'));
    expect(api.exportTechnicalSeo).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ scope: 'findings', severity: 'Error', category: 'Page Structure', search: 'title' }));
    expect(await screen.findByText('Export ready: technical-seo-findings.csv.')).toBeInTheDocument();
  });

  it('disables export on a tab without an export (GAP-05)', async () => {
    vi.mocked(api.listRobots).mockResolvedValue(fx.paged([]));
    renderPage(`${ctx}&tab=robots`);
    await screen.findByText('2,348');

    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeDisabled();
  });

  it('shows a mapped message when the export fails (GAP-05)', async () => {
    vi.mocked(api.exportTechnicalSeo).mockRejectedValue({ response: { status: 429, headers: {} } });
    renderPage();
    const button = await screen.findByRole('button', { name: 'Export CSV' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);

    expect(await screen.findByText(/Too many export requests/)).toBeInTheDocument();
  });

  it('highlights the tab and renders cards, analytics, rule results, audit runs and trend from the API', async () => {
    renderPage();

    expect(screen.getByRole('link', { name: /Technical SEO & Indexability/ })).toHaveAttribute('aria-current', 'page');
    expect(await screen.findByText('2,348')).toBeInTheDocument();
    expect(screen.getByText('83%')).toBeInTheDocument();
    expect(screen.getByText('SpocOrbit heuristic, not a Google ranking score')).toBeInTheDocument();
    expect(screen.queryByText(/compared with the previous audit/)).not.toBeInTheDocument();
    expect(screen.getByRole('img', { name: /Issues by severity: 286 Errors \(25\.0%\).*Total 1143/ })).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Indexability summary' })).toHaveTextContent('2,436');
    expect(await screen.findByText('TECH-001')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: 'Rule Results (15)' })).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByRole('table', { name: 'Recent audit runs' })).toHaveTextContent('AUD-20261112-001');
    expect(screen.getByRole('img', { name: /Rule trend: .*1,143 total issues, 286 errors/ })).toBeInTheDocument();
  });

  it('filters rule results by chart category and severity, server-side', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('button', { name: /Show Indexability rules/ }));
    await waitFor(() => expect(api.listTechnicalFindings).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ category: 'Indexability', pageNumber: 1 })));

    fireEvent.change(screen.getByRole('combobox', { name: /Severity/ }), { target: { value: 'Error' } });
    await waitFor(() => expect(api.listTechnicalFindings).toHaveBeenLastCalledWith(WID, pf.AUDIT, expect.objectContaining({ severity: 'Error', category: 'Indexability' })));
  });

  it('shows a no-match state that keeps the filters', async () => {
    vi.mocked(api.listTechnicalFindings).mockResolvedValue(fx.paged([]));
    renderPage(`${ctx}&q=zzz`);

    expect(await screen.findByText('No records match your filters')).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Search rules' })).toHaveValue('zzz');
  });

  it.each([
    ['Indexability', 'listIndexability', { crawlPageId: 'p1', url: 'https://demo.spocorbit.com/services', indexability: 'Noindex', robots: 'noindex,follow', canonical: null, statusCode: 200 }, 'noindex,follow'],
    ['Canonicals', 'listCanonicals', { crawlPageId: 'p1', url: 'https://demo.spocorbit.com/blog', canonicalUrl: null, status: 'Missing', issue: 'Canonical tag not found' }, 'Canonical tag not found'],
    ['Redirects', 'listRedirects', { sourceUrl: 'https://demo.spocorbit.com/temp', targetUrl: 'https://demo.spocorbit.com/new-page', redirectType: 302, status: 'Warning' }, '302'],
    ['Robots', 'listRobots', { crawlPageId: 'p1', url: 'https://demo.spocorbit.com/assets/', robotsMeta: null, xRobotsTag: 'noindex', status: 'Blocked' }, 'noindex'],
    ['Response & Headers', 'listResponseHeaders', { crawlPageId: 'p1', url: 'https://demo.spocorbit.com/', statusCode: 200, contentType: 'text/html', contentLength: 57549, cacheControl: 'public, max-age=3600' }, '56.2 KB'],
  ] as const)('%s tab loads its own table', async (tabName, fn, row, text) => {
    vi.mocked(api[fn] as unknown as ReturnType<typeof vi.fn>).mockResolvedValue(fx.paged([row]));
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: tabName }));

    expect(await screen.findByText(text)).toBeInTheDocument();
    expect(api[fn]).toHaveBeenCalledWith(WID, pf.AUDIT, expect.objectContaining({ pageNumber: 1, pageSize: 10 }));
    expect(screen.getByRole('tab', { name: tabName })).toHaveAttribute('aria-selected', 'true');
  });

  it('does not draw one tab\'s rows with another tab\'s columns when switching tabs', async () => {
    vi.mocked(api.listIndexability).mockResolvedValue(fx.paged([{ crawlPageId: 'p1', url: 'https://demo.spocorbit.com/services', indexability: 'Noindex', robots: 'noindex,follow', canonical: null, statusCode: 200 }]));
    vi.mocked(api.listCanonicals).mockReturnValue(new Promise(() => {}));
    renderPage(`${ctx}&tab=indexability`);
    expect(await screen.findByText('noindex,follow')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('tab', { name: 'Canonicals' }));

    expect(screen.getByRole('tab', { name: 'Canonicals' })).toHaveAttribute('aria-selected', 'true');
    expect(screen.queryByText('noindex,follow')).not.toBeInTheDocument();
    expect(screen.queryByText(/Something went wrong/)).not.toBeInTheDocument();
  });

  it('explains that the Robots tab shows page-level directives, not robots.txt', async () => {
    vi.mocked(api.listRobots).mockResolvedValue(fx.paged([]));
    renderPage(`${ctx}&tab=robots`);

    expect(await screen.findByText(/Page-level directives only/)).toHaveTextContent(/robots\.txt/);
  });

  it('runs the rule engine once on a double click and shows the status returned', async () => {
    vi.mocked(api.runRuleEngine).mockImplementation(() => new Promise((r) => setTimeout(() => r({ auditId: pf.AUDIT, status: 'Queued', message: 'queued' }), 20)));
    renderPage();
    const button = await screen.findByRole('button', { name: 'Run Rule Engine' });
    await waitFor(() => expect(button).toBeEnabled());

    fireEvent.click(button);
    fireEvent.click(button);

    expect(await screen.findByText(/Status: Queued/)).toBeInTheDocument();
    expect(api.runRuleEngine).toHaveBeenCalledTimes(1);
    expect(api.runRuleEngine).toHaveBeenCalledWith(WID, pf.AUDIT, 'test-key');
  });

  it('shows a mapped message when running the rule engine fails', async () => {
    vi.mocked(api.runRuleEngine).mockRejectedValue({ response: { status: 402 } });
    renderPage();
    const button = await screen.findByRole('button', { name: 'Run Rule Engine' });
    await waitFor(() => expect(button).toBeEnabled());
    fireEvent.click(button);

    expect(await screen.findByText(/does not allow another rule evaluation/)).toBeInTheDocument();
  });

  it('shows a safe message for a failed evaluation and a start prompt for a not-evaluated audit', async () => {
    vi.mocked(api.getTechnicalSummary).mockResolvedValue(fx.summary({ status: 'Failed' }));
    const { unmount } = renderPage();
    expect(await screen.findByText(/rule evaluation could not be completed/)).toBeInTheDocument();
    unmount();

    vi.mocked(api.getTechnicalSummary).mockResolvedValue(fx.summary({ status: 'NotEvaluated' }));
    renderPage();
    expect(await screen.findByText('Rules have not been evaluated for this audit')).toBeInTheDocument();
  });

  it('disables Run Rule Engine for an unverified website', async () => {
    vi.mocked(listWebsites).mockResolvedValue([website({ verificationStatus: 'Pending' })]);
    renderPage();

    expect(await screen.findByText(/Verify ownership of this website/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Run Rule Engine' })).toBeDisabled();
  });

  it('lets an Owner change a rule and keeps the rules read-only for a Member', async () => {
    vi.mocked(api.updateTechnicalRule).mockResolvedValue(fx.rule({ currentSeverity: 'Warning' }));
    const { unmount } = renderPage(ctx, ['Owner']);
    fireEvent.click(await screen.findByRole('button', { name: 'Rules' }));
    fireEvent.change(await screen.findByLabelText('Current severity for TECH-001'), { target: { value: 'Warning' } });
    await waitFor(() => expect(api.updateTechnicalRule).toHaveBeenCalledWith(WID, 'TECH-001', { severity: 'Warning', enabled: true }));
    unmount();

    renderPage(ctx, ['Member']);
    fireEvent.click(await screen.findByRole('button', { name: 'Rules' }));
    expect(await screen.findByText(/Only Owners and Admins can change them/)).toBeInTheDocument();
    expect(screen.queryByLabelText('Current severity for TECH-001')).not.toBeInTheDocument();
  });
});
