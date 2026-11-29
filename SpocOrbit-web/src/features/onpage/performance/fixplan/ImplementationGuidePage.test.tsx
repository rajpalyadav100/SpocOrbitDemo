import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../../../websites/websitesSlice';
import authReducer from '../../../auth/authSlice';
import { WID, website } from '../../crawlDiscovery.fixtures';
import { ImplementationGuidePage } from './ImplementationGuidePage';
import type { FixGuide } from '../../../../types/performanceFix';

vi.mock('../../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../../api/performanceFixApi', () => ({ getFixPlanItemGuide: vi.fn(), updateFixPlanItemStatus: vi.fn() }));

import { listWebsites } from '../../../../api/websitesApi';
import { getFixPlanItemGuide } from '../../../../api/performanceFixApi';

const CODE = '<img src="/hero.webp" loading="lazy">';

const guide: FixGuide = {
  itemId: 'i1', planId: 'plan-1', pageId: 'p1', pageUrl: 'https://demo.spocorbit.com/pricing', title: 'Optimize images', metric: 'LCP', priority: 'High', effort: 'Low',
  expectedImpact: null, status: 'Pending', notes: null, whatToDo: 'Convert large images to WebP.', whyItMatters: null, steps: ['Convert', 'Add lazy loading'], validation: ['Re-run the audit'],
  codeExamples: [{ title: 'Lazy image', language: 'html', code: CODE, fileContext: 'templates/hero.html' }], resources: [],
  beforeAfter: [{ title: 'Image size', before: '1.2 MB', after: '300 KB', kind: 'Illustrative' }], canEdit: true, eTag: 'etag-1',
};

function renderPage(tab: string) {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: authReducer },
    preloadedState: { auth: { user: { roles: ['Owner'] } as never, status: 'authenticated' as const, error: null } },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/performance/fix-plans/plan-1/items/i1?websiteId=${WID}&tab=${tab}`]}>
        <Routes><Route path="/on-page-seo/performance/fix-plans/:planId/items/:itemId" element={<ImplementationGuidePage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('Implementation guide (FE-ON-012-F2.5)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(getFixPlanItemGuide).mockReset().mockResolvedValue(guide);
  });

  it('shows the code with its language and context, and Copy Code copies the exact text', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });

    renderPage('code');

    expect(await screen.findByText('templates/hero.html', { exact: false })).toBeInTheDocument();
    expect(screen.getByText('html')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Copy code/ }));

    await waitFor(() => expect(writeText).toHaveBeenCalledWith(CODE));
  });

  it('labels an illustrative before/after example as not a measurement of the page', async () => {
    renderPage('before-after');

    expect(await screen.findByText('Illustrative example')).toBeInTheDocument();
    expect(screen.getByText(/not a measurement of this page/)).toBeInTheDocument();
  });
});
