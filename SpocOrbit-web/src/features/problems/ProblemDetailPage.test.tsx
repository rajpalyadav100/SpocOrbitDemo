import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { ProblemDetailPage } from './ProblemDetailPage';
import type { ProblemDetail } from '../../types/problems';

vi.mock('../../api/problemsApi', () => ({ getProblemDetail: vi.fn() }));
vi.mock('../../api/fixesApi', () => ({
  getFixRecommendation: vi.fn().mockRejectedValue(new Error('no fix')),
  recordFixAction: vi.fn(),
}));
vi.mock('../verification/VerifyFixPanel', () => ({ VerifyFixPanel: () => null }));

import { getProblemDetail } from '../../api/problemsApi';

const ID = '22222222-2222-2222-2222-222222222222';

function renderAt(path: string) {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes><Route path="/problems/:source/:id" element={<ProblemDetailPage />} /></Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const base: ProblemDetail = {
  id: ID, source: 'Accessibility', websiteId: 'w1', websiteName: 'Example Store', ruleCode: 'A11Y_IMAGE_ALT', category: 'Accessibility',
  severity: 'Error', url: 'javascript:alert(1)', description: 'Images need alt text', status: 'Open', problemStatus: 'New',
  firstSeenAt: '2026-10-01T00:00:00Z', lastSeenAt: '2026-11-01T00:00:00Z', changeStatus: 'New', reviewType: 'Automated',
  evidence: null, selector: null, helpUrl: null, impact: null, needsManualReview: false,
  changeExplanation: 'First found in the scan on 1 Nov 2026.', isCurrent: true,
  rule: { ruleCode: 'A11Y_IMAGE_ALT', title: 'Images have alternative text', description: 'Why it matters', tags: ['wcag:1.1.1', 'level:A'] },
  evidenceType: 'a11y.v1',
  evidenceJson: JSON.stringify({ elements: [{ target: ['img'], html: '<img src=x onerror=alert(1)><script>boom()</script>', failureSummary: null }] }),
  history: [{ crawlJobId: 'c1', completedAt: '2026-11-01T00:00:00Z', detected: 'Detected' }],
  guidance: {
    links: [
      { title: 'How to fix this', url: 'https://dequeuniversity.com/rules/axe/image-alt' },
      { title: 'Evil', url: 'https://evil.example.com/x' },
    ],
    fixGuidanceKey: null, fixCenterAvailable: false,
  },
  disclaimer: 'Automated testing finds only some issues.',
};

describe('ProblemDetailPage', () => {
  beforeEach(() => vi.mocked(getProblemDetail).mockReset());

  it('renders the sections, with evidence as text and only safe links', async () => {
    vi.mocked(getProblemDetail).mockResolvedValue(base);
    const { container } = renderAt(`/problems/Accessibility/${ID}`);

    await waitFor(() => expect(screen.getByText('First found in the scan on 1 Nov 2026.')).toBeInTheDocument());
    expect(screen.getByRole('heading', { name: 'Why it matters' })).toBeInTheDocument();
    expect(screen.getByText('WCAG 1.1.1')).toBeInTheDocument();
    expect(screen.getByText('Automated testing finds only some issues.')).toBeInTheDocument();

    // Evidence HTML is text: no element was created from it.
    expect(container.querySelector('img[onerror], script')).toBeNull();
    expect(screen.getByText(/onerror=alert\(1\)/)).toBeInTheDocument();

    // A javascript: page URL is not a link; a non-allowlisted guidance host is dropped.
    expect(container.querySelector('a[href^="javascript:"]')).toBeNull();
    expect(screen.getByRole('link', { name: /How to fix this/ })).toHaveAttribute('rel', 'noopener noreferrer');
    expect(screen.queryByText('Evil')).toBeNull();

    // Fix Center is hidden when the API says it is not available.
    expect(screen.queryByRole('heading', { name: 'Fix Center' })).toBeNull();
  });

  it('shows not found without calling the API for a malformed id', () => {
    renderAt('/problems/Accessibility/not-a-guid');
    expect(screen.getByText("This problem doesn't exist in this workspace.")).toBeInTheDocument();
    expect(getProblemDetail).not.toHaveBeenCalled();
  });

  it('shows the not-current notice and the unknown-evidence fallback', async () => {
    vi.mocked(getProblemDetail).mockResolvedValue({ ...base, isCurrent: false, evidenceType: 'mystery.v9' as never });
    renderAt(`/problems/Accessibility/${ID}`);
    await waitFor(() => expect(screen.getByText("This problem isn't in the latest scan.")).toBeInTheDocument());
    expect(screen.getByText("Evidence for this kind of problem can't be shown yet.")).toBeInTheDocument();
  });
});
