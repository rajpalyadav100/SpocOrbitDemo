import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import organizationReducer from '../organization/organizationSlice';
import { GuidedFixPage } from './GuidedFixPage';
import { invalidateFixCache } from './hooks';
import { fixFixture, FINDING_ID, markFixture } from './testFixtures';
import type { ProblemDetail } from '../../types/problems';

vi.mock('../../api/fixesApi', () => ({
  getFixRecommendation: vi.fn(),
  listFixActivity: vi.fn().mockResolvedValue({ items: [], page: 1, pageSize: 25, totalCount: 0 }),
  recordFixCopy: vi.fn(),
  markForReview: vi.fn(),
  clearReviewMark: vi.fn(),
}));
vi.mock('../../api/problemsApi', () => ({ getProblemDetail: vi.fn() }));
vi.mock('../verification/VerifyFixPanel', () => ({ VerifyFixPanel: () => null }));

import { getFixRecommendation } from '../../api/fixesApi';
import { getProblemDetail } from '../../api/problemsApi';

const problem = {
  id: FINDING_ID, source: 'Accessibility', evidenceType: 'a11y.v1',
  evidenceJson: JSON.stringify({ elements: [{ target: ['img.hero'], html: '<img src=x>', failureSummary: null }] }),
} as unknown as ProblemDetail;

function renderAt(path: string) {
  const store = configureStore({ reducer: { auth: authReducer, organization: organizationReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes><Route path="/problems/:source/:id/fix" element={<GuidedFixPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}
const PATH = `/problems/Accessibility/${FINDING_ID}/fix`;

describe('GuidedFixPage', () => {
  beforeEach(() => {
    invalidateFixCache();
    vi.mocked(getFixRecommendation).mockReset();
    vi.mocked(getProblemDetail).mockReset().mockResolvedValue(problem);
  });

  it('shows Problem → Impact → Evidence → Fix with the server warning, and evidence from the problem data', async () => {
    vi.mocked(getFixRecommendation).mockResolvedValue(fixFixture());
    renderAt(PATH);

    await waitFor(() => expect(screen.getByRole('heading', { level: 1, name: 'Images have alternative text' })).toBeInTheDocument());
    expect(screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent)).toEqual(['1 Problem', '2 Impact', '3 Evidence', '4 Fix']);
    expect(screen.getByRole('navigation', { name: 'Fix sections' })).toBeInTheDocument();

    const note = screen.getByRole('note');
    expect(within(note).getByRole('heading', { level: 3, name: 'Check before using' })).toBeInTheDocument();
    expect(within(note).getByText('Check that the text describes the image.')).toBeInTheDocument();
    expect(within(note).getByText('Only a person can judge what the image shows')).toBeInTheDocument();
    expect(screen.getByText('Suggested fix · Check before using')).toBeInTheDocument();
    expect(screen.getByText('Medium confidence · 60/100')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Show evidence' }));
    await waitFor(() => expect(document.querySelector('.so-fix-evidence .so-a11y-selector')?.textContent).toBe('img.hero'));
    expect(getProblemDetail).toHaveBeenCalledWith('Accessibility', FINDING_ID);
  });

  it('shows no code area for guidance-only fixes', async () => {
    vi.mocked(getFixRecommendation).mockResolvedValue(fixFixture({ fixType: 'GuidanceOnly', codeExamples: [], reviewRequirement: 'None' }));
    renderAt(PATH);

    await waitFor(() => expect(screen.getByText("This fix needs changes that we can't show as code.")).toBeInTheDocument());
    expect(screen.queryByRole('button', { name: /Copy (code|example)/ })).toBeNull();
    expect(screen.getByText('Review the change in your codebase before deploying.')).toBeInTheDocument();
  });

  it('marks a marked fix with the review panel and only offers Clear when allowed', async () => {
    vi.mocked(getFixRecommendation).mockResolvedValue(fixFixture({ reviewMark: markFixture({ callerCanClear: false }) }));
    renderAt(PATH);

    await waitFor(() => expect(screen.getByTestId('review-mark-panel')).toBeInTheDocument());
    expect(screen.getByText('Check with design')).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: 'Edit review' }).length).toBeGreaterThan(0);
    expect(screen.queryByRole('button', { name: 'Clear review' })).toBeNull();
  });

  it('handles a missing template and a malformed id', async () => {
    vi.mocked(getFixRecommendation).mockRejectedValue({ response: { status: 422, data: { errors: { ruleCode: ['FIX.NO_TEMPLATE: no template.'] } } } });
    const first = renderAt(PATH);
    await waitFor(() => expect(screen.getByText("We don't have a suggested fix for this kind of problem yet.")).toBeInTheDocument());
    expect(screen.getByRole('link', { name: 'Back to problem details' })).toBeInTheDocument();
    first.unmount();

    vi.mocked(getFixRecommendation).mockClear();
    renderAt('/problems/Accessibility/not-a-guid/fix');
    expect(screen.getByText("This problem doesn't exist in this workspace.")).toBeInTheDocument();
    expect(getFixRecommendation).not.toHaveBeenCalled();
  });
});
