import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { RecommendationsPage } from './RecommendationsPage';
import { RecommendationFormPage } from './RecommendationFormPage';
import { WID, website } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import type { RecListItem, RecOverview, RecSettings } from '../../types/recommendations';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/recommendationsApi', () => ({
  getRecommendationsOverview: vi.fn(), listRecommendations: vi.fn(), bulkRecommendationAction: vi.fn(), exportRecommendations: vi.fn(),
  generateRuleRecommendations: vi.fn(), approveRecommendation: vi.fn(), dismissRecommendation: vi.fn(), copyRecommendationSuggestion: vi.fn(),
  getRecommendationSettings: vi.fn(), createRecommendation: vi.fn(), updateRecommendation: vi.fn(), getRecommendation: vi.fn(), getPageEvidence: vi.fn(),
  getRecommendationEvidence: vi.fn(), listRecommendationIssues: vi.fn(), getAiUsage: vi.fn(), generateAiSuggestion: vi.fn(),
}));

import { listWebsites } from '../../api/websitesApi';
import { getCrawlHistory } from '../../api/crawlApi';
import * as api from '../../api/recommendationsApi';

const item = (over: Partial<RecListItem>): RecListItem => ({
  id: '1', pageUrl: 'https://demo.spocorbit.com/pricing', title: 'Improve title', type: 'TitleMeta', priority: 'High', status: 'Pending', source: 'Rule',
  updatedAt: '2026-11-12T09:24:00Z', hasSuggestion: true, allowedActions: ['edit', 'approve', 'dismiss', 'copy'], ...over,
});

const overview: RecOverview = {
  total: 5, approved: 1, inReview: 1, pending: 2, dismissed: 1,
  byType: [{ key: 'TitleMeta', label: 'TitleMeta', count: 3 }, { key: 'Other', label: 'Other', count: 2 }],
  byPriority: [{ key: 'High', label: 'High', count: 2 }, { key: 'Low', label: 'Low', count: 3 }],
  insights: [], aiUsage: null, canCreate: true, canGenerate: true,
};

const settings: RecSettings = {
  enableRules: true, enableAi: true, defaultStatus: 'Pending', defaultPriority: 'Medium', defaultAssigneeId: null, createFixTaskByDefault: false, showAiUsage: true,
  maxAiPerDay: 50, maxAiPerDayLimit: 100, allowedModels: ['gpt-4o'], availableModels: ['gpt-4o'], temperature: 0.7, includePageFacts: true,
  supportsAssignee: false, supportsFixTask: false, canEdit: true,
};

function renderAt(url: string, element: JSX.Element, path: string) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles: ['Owner'] } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[url]}>
        <Routes><Route path={path} element={element} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const ctx = `websiteId=${WID}&auditId=${pf.AUDIT}`;
const renderPage = (tab = 'overview') => renderAt(`/on-page-seo/recommendations?${ctx}&tab=${tab}`, <RecommendationsPage />, '/on-page-seo/recommendations');

describe('Recommendations (FE-ON-011)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(api.getRecommendationsOverview).mockReset().mockResolvedValue(overview);
    vi.mocked(api.listRecommendations).mockReset().mockResolvedValue({
      items: [item({}), item({ id: '2', title: 'Add FAQs', allowedActions: [] })], page: 1, pageSize: 10, totalCount: 2, totalPages: 1,
    });
    vi.mocked(api.bulkRecommendationAction).mockReset();
    vi.mocked(api.getRecommendationSettings).mockReset().mockResolvedValue(settings);
    vi.mocked(api.createRecommendation).mockReset();
  });

  it('overview shows the backend counts and an explicit unavailable state for missing AI usage', async () => {
    renderPage();

    const stats = await screen.findByRole('list', { name: 'Recommendation statistics' });
    expect(within(stats).getByText('Total Recommendations')).toBeTruthy();
    expect(within(stats).getByText('5')).toBeTruthy();
    expect(screen.getByText('AI usage is unavailable right now.')).toBeTruthy();
    expect(api.listRecommendations).not.toHaveBeenCalled();
  });

  it('list shows only the row actions the server allows', async () => {
    renderPage('list');

    expect(await screen.findByRole('link', { name: 'Edit Improve title' })).toBeTruthy();
    expect(screen.queryByRole('link', { name: 'Edit Add FAQs' })).toBeNull();
  });

  it('bulk approve reports the failed record instead of calling every record a success', async () => {
    vi.mocked(api.bulkRecommendationAction).mockResolvedValue({ results: [{ id: '1', success: true, error: null }, { id: '2', success: false, error: 'Not allowed' }] });
    renderPage('list');

    fireEvent.click(await screen.findByRole('checkbox', { name: 'Select all recommendations on this page' }));
    fireEvent.click(screen.getByRole('button', { name: 'Approve Selected' }));
    const dialog = await screen.findByRole('dialog');
    fireEvent.click(within(dialog).getByRole('button', { name: 'Apply' }));

    await waitFor(() => expect(within(dialog).getByRole('status').textContent).toMatch(/1 of 2 recommendations updated, 1 failed/));
    expect(within(dialog).getByText(/Not allowed/)).toBeTruthy();
    expect(api.bulkRecommendationAction).toHaveBeenCalledWith(WID, { ids: ['1', '2'], action: 'approve' }, expect.any(String));
  });

  it('create form shows field-level validation and does not submit an invalid form', async () => {
    renderAt(`/on-page-seo/recommendations/new?websiteId=${WID}`, <RecommendationFormPage />, '/on-page-seo/recommendations/new');

    fireEvent.click(await screen.findByRole('button', { name: 'Save Recommendation' }));

    expect(await screen.findByText('Enter the page URL.')).toBeTruthy();
    expect(screen.getByText('Enter the recommendation.')).toBeTruthy();
    expect(api.createRecommendation).not.toHaveBeenCalled();
  });
});
