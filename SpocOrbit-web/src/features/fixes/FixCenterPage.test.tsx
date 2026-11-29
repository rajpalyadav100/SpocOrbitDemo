import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { FixCenterPage } from './FixCenterPage';
import { invalidateFixCache } from './hooks';

vi.mock('../../api/fixesApi', () => ({
  getFixCenterSummary: vi.fn(),
  listFixGroups: vi.fn(),
  listReviewMarks: vi.fn(),
}));
vi.mock('../../api/problemsApi', () => ({
  getProblemFilterOptions: vi.fn().mockResolvedValue({ websites: [], categories: [], severities: [], changeStatuses: [], statuses: [], rules: [] }),
}));

import { getFixCenterSummary, listFixGroups, listReviewMarks } from '../../api/fixesApi';

const summary = {
  problemsWithFixes: 7, fixGroups: 2, byConfidenceBand: { High: 3, Medium: 2, Low: 2 }, byFixType: { CodeChange: 5 },
  byCategory: {}, manualReviewRequired: 2, markedForReview: 1, assignedToMe: 1,
};
const group = {
  ruleCode: 'A11Y_IMAGE_ALT', ruleTitle: 'Images have alternative text', category: 'Accessibility', templateKey: 't', fixType: 'CodeChange',
  baseConfidenceBand: 'Medium', defaultReviewRequirement: 'Recommended', highestSeverity: 'Error', problemCount: 4, affectedElements: 9,
  websiteCount: 1, markedForReviewCount: 0, impactSummary: 'Screen reader users miss images.',
};
const page = (items: unknown[]) => ({ items, page: 1, pageSize: 25, totalCount: items.length });

function renderAt(path: string) {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}><FixCenterPage /></MemoryRouter>
    </Provider>,
  );
}

describe('FixCenterPage', () => {
  beforeEach(() => {
    invalidateFixCache();
    vi.mocked(getFixCenterSummary).mockReset().mockResolvedValue(summary);
    vi.mocked(listFixGroups).mockReset().mockResolvedValue(page([group]) as never);
    vi.mocked(listReviewMarks).mockReset().mockResolvedValue(page([]) as never);
  });

  it('lists groups and a summary count applies its filter', async () => {
    renderAt('/fix-center');
    await waitFor(() => expect(screen.getByRole('link', { name: 'Images have alternative text' })).toBeInTheDocument());
    expect(screen.getByText('4 problems')).toBeInTheDocument();
    expect(screen.getByText('9 elements · 1 website')).toBeInTheDocument();

    fireEvent.click(await screen.findByRole('button', { name: /Manual review required/ }));
    await waitFor(() => expect(listFixGroups).toHaveBeenLastCalledWith(expect.objectContaining({ review: 'Required' }), expect.anything()));
  });

  it('shows the filtered empty state with Clear filters, and the empty review tab', async () => {
    vi.mocked(listFixGroups).mockResolvedValue(page([]) as never);
    renderAt('/fix-center?category=Seo');
    await waitFor(() => expect(screen.getByText('No fixes match these filters.')).toBeInTheDocument());
    expect(screen.getAllByRole('button', { name: 'Clear filters' }).length).toBeGreaterThan(0);
  });

  it('links each row to its rule detail and shows tab counts from loaded data', async () => {
    renderAt('/fix-center');
    const eye = await screen.findByRole('link', { name: 'View details: Images have alternative text' });
    expect(eye).toHaveAttribute('href', expect.stringContaining('/fix-center/rules/A11Y_IMAGE_ALT'));
    expect(await screen.findByRole('link', { name: 'Fix Groups (1)' })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('link', { name: 'Marked for Review (1)' })).toBeInTheDocument();
  });

  it('Clear filters resets the filters and reloads the groups', async () => {
    renderAt('/fix-center?category=Seo');
    await waitFor(() => expect(listFixGroups).toHaveBeenLastCalledWith(expect.objectContaining({ category: 'Seo' }), expect.anything()));
    fireEvent.click(screen.getByRole('button', { name: 'Clear All' }));
    await waitFor(() => expect(listFixGroups).toHaveBeenLastCalledWith(expect.objectContaining({ category: '' }), expect.anything()));
  });

  it('GAP-09: drops a websiteId that is not one of the user\'s websites and falls back to All websites', async () => {
    renderAt('/fix-center?websiteId=00000000-0000-0000-0000-0000000000aa&category=Seo');
    await waitFor(() => expect(screen.getByLabelText('Website')).toHaveValue(''));
    await waitFor(() => expect(listFixGroups).toHaveBeenLastCalledWith(expect.objectContaining({ websiteId: '', category: 'Seo' }), expect.anything()));
  });

  it('shows the empty review tab', async () => {
    renderAt('/fix-center?tab=review');
    await waitFor(() => expect(screen.getByText('Nothing is marked for review.')).toBeInTheDocument());
  });
});
