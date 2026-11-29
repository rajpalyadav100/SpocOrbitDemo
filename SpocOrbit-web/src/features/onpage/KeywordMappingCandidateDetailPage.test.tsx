import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { KeywordMappingCandidateDetailPage } from './KeywordMappingCandidateDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './keywordMapping/keywordMapping.fixtures';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/keywordMappingApi', () => ({ getKeywordCandidate: vi.fn(), getKeywordCandidateEvidence: vi.fn(), updateKeywordCandidateStatus: vi.fn() }));

import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/keywordMappingApi';

function renderPage(roles: string[] = ['Owner']) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/keyword-mapping/candidates/${fx.CANDIDATE}?websiteId=${WID}&auditId=${pf.AUDIT}&from=tab%3Dcannibalization`]}>
        <Routes><Route path="/on-page-seo/keyword-mapping/candidates/:candidateId" element={<KeywordMappingCandidateDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('KeywordMappingCandidateDetailPage (FE-ON-010)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getKeywordCandidate).mockReset().mockResolvedValue(fx.candidateDetail());
    vi.mocked(api.getKeywordCandidateEvidence).mockReset().mockResolvedValue(fx.evidence());
    vi.mocked(api.updateKeywordCandidateStatus).mockReset();
  });

  it('shows the candidate, competing pages, evidence and recommendations from the API, and tells missing values from unavailable ones', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'seo audit — Cannibalization Candidate' })).toBeInTheDocument();
    expect(screen.getAllByText(/not a confirmed ranking penalty/).length).toBeGreaterThan(0);
    const summary = within(screen.getByRole('list', { name: 'Candidate summary' }));
    expect(summary.getByText('92%')).toBeInTheDocument();
    expect(summary.getByText('High')).toBeInTheDocument();

    const pages = within(screen.getByRole('table', { name: 'Competing pages' }));
    expect(pages.getByText('2,160 words · 92% similar')).toBeInTheDocument();
    expect(pages.getByText('#8')).toBeInTheDocument();
    expect(pages.getAllByText('Unavailable').length).toBeGreaterThan(0); // the page without a ranking position

    expect(await screen.findByText('Both pages are mapped to the same primary keyword.')).toBeInTheDocument();
    expect(screen.getByText(/Not available:/)).toBeInTheDocument(); // a signal the backend could not evaluate
    const comparison = within(screen.getByRole('table', { name: 'Content comparison' }));
    expect(comparison.getByText('SEO Audit Guide')).toBeInTheDocument();
    expect(comparison.getByText('Not available')).toBeInTheDocument(); // a missing meta title value
    expect(screen.getByText('Differentiate the other page with a related keyword.')).toBeInTheDocument();
  });

  it('Mark as Reviewed calls the status API once and reloads the candidate from the backend', async () => {
    vi.mocked(api.updateKeywordCandidateStatus).mockResolvedValue({ candidateId: fx.CANDIDATE, status: 'InReview' });
    renderPage();

    const review = await screen.findByRole('button', { name: 'Mark as Reviewed' });
    fireEvent.click(review);
    fireEvent.click(review);

    await waitFor(() => expect(api.updateKeywordCandidateStatus).toHaveBeenCalledTimes(1));
    expect(api.updateKeywordCandidateStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.CANDIDATE, { status: 'InReview' });
    await waitFor(() => expect(api.getKeywordCandidate).toHaveBeenCalledTimes(2));
  });

  it('asks for confirmation before ignoring the candidate for this run', async () => {
    vi.mocked(api.updateKeywordCandidateStatus).mockResolvedValue({ candidateId: fx.CANDIDATE, status: 'Dismissed' });
    renderPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Ignore This Run' }));
    expect(api.updateKeywordCandidateStatus).not.toHaveBeenCalled();
    fireEvent.click(await screen.findByRole('button', { name: 'Ignore candidate' }));
    await waitFor(() => expect(api.updateKeywordCandidateStatus).toHaveBeenCalledWith(WID, pf.AUDIT, fx.CANDIDATE, { status: 'Dismissed' }));
  });

  it('opens the existing Fix Center for Create Fix Task and hides the actions from a user without a write role', async () => {
    const first = renderPage();
    expect(await screen.findByRole('link', { name: /Create Fix Task/ })).toHaveAttribute('href', expect.stringContaining('/fix-center'));
    first.unmount();

    renderPage([]);
    await screen.findByRole('heading', { name: 'seo audit — Cannibalization Candidate' });
    expect(screen.queryByRole('button', { name: 'Mark as Reviewed' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Create Fix Task/ })).not.toBeInTheDocument();
    expect(screen.getByText('You do not have permission to change this candidate.')).toBeInTheDocument();
  });
});
