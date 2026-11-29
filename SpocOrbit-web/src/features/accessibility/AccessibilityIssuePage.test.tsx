import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import { AccessibilityIssuePage } from './AccessibilityIssuePage';
import type { A11yFindingDetail } from '../../types/a11y';

vi.mock('../../api/a11yApi', () => ({
  getA11yFinding: vi.fn(),
  updateA11yFindingStatus: vi.fn(),
}));
vi.mock('../verification/VerifyFixPanel', () => ({ VerifyFixPanel: () => null }));
vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn().mockResolvedValue([]) }));

import { getA11yFinding } from '../../api/a11yApi';

const WID = '11111111-1111-1111-1111-111111111111';
const FID = '22222222-2222-2222-2222-222222222222';
const BANNED = /\b(compliant|compliance|certified|certification|conformant|passed|pass|score|grade)\b/i;
const XSS = '<img src=x onerror=alert(1)><script>alert(2)</script>';

function detail(over: Partial<A11yFindingDetail> = {}): A11yFindingDetail {
  return {
    findingId: FID, websiteId: WID, crawlJobId: null, url: 'https://example.com/shop',
    severity: 'Error', reviewType: 'Automated', status: 'Open',
    rule: { ruleCode: 'A11Y_IMG_ALT', axeRuleId: 'image-alt', title: 'Images have alternative text', description: 'Images need text alternatives.', wcagCriteria: ['1.1.1'], wcagLevel: 'A', principle: 'Perceivable', isBestPractice: false },
    elementCount: 37, elementsTruncated: true,
    elements: [{ target: ['iframe#x', '.hero img'], html: XSS, failureSummary: 'Fix any of the following:\n  Element does not have an alt attribute' }],
    axeVersion: '4.10.2', detectedAtUtc: '2026-08-01T00:00:00Z',
    guidance: {
      helpUrl: 'https://evil.example/rules/image-alt',
      wcagLinks: [{ criterion: '1.1.1', title: 'Non-text Content', url: 'https://www.w3.org/WAI/WCAG22/Understanding/non-text-content' }],
      fixGuidanceKey: null, fixCenterAvailable: false,
    },
    disclaimer: 'Automated testing finds only some accessibility issues. These results are not a legal compliance certification.',
    ...over,
  };
}

function renderPage() {
  const store = configureStore({
    reducer: { websites: websitesReducer, auth: () => ({ user: { organizationId: 'o1' } }) },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/websites/${WID}/accessibility/issues/${FID}`]}>
        <Routes>
          <Route path="/websites/:websiteId/accessibility/issues/:findingId" element={<AccessibilityIssuePage />} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

describe('AccessibilityIssuePage', () => {
  beforeEach(() => {
    vi.mocked(getA11yFinding).mockReset();
  });

  it('renders customer HTML as text only, shows truncation and hides unsafe links', async () => {
    vi.mocked(getA11yFinding).mockResolvedValue(detail({ url: 'javascript:alert(1)' }));
    const { container } = renderPage();

    await waitFor(() => expect(screen.getByRole('heading', { name: 'Images have alternative text' })).toBeInTheDocument());
    expect(container.textContent).toContain(XSS);
    expect(container.querySelector('img')).toBeNull();
    expect(container.querySelector('script')).toBeNull();
    expect(container.querySelector('a[href^="javascript"]')).toBeNull();
    expect(screen.getByText('iframe#x › .hero img')).toBeInTheDocument();
    expect(screen.getByText(/Showing 1 of 37 affected elements/)).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /How to fix this/ })).toBeNull();
    expect(screen.getByRole('link', { name: /Understanding 1\.1\.1 Non-text Content/ })).toHaveAttribute('rel', 'noopener noreferrer');
    expect(screen.queryByText('Open in Fix Center')).toBeNull();
  });

  it('shows the Fix Center link only when available, and uses no banned wording outside the disclaimer', async () => {
    vi.mocked(getA11yFinding).mockResolvedValue(
      detail({
        reviewType: 'NeedsReview',
        guidance: { helpUrl: 'https://dequeuniversity.com/rules/axe/4.10/image-alt', wcagLinks: [], fixGuidanceKey: 'k', fixCenterAvailable: true },
      }),
    );
    const { container } = renderPage();

    await waitFor(() => expect(screen.getByRole('link', { name: /How to fix this/ })).toBeInTheDocument());
    expect(screen.getByText('Open in Fix Center')).toBeInTheDocument();
    expect(screen.getByText(/axe couldn't confirm this automatically/)).toBeInTheDocument();

    container.querySelectorAll('[data-testid="a11y-disclaimer"]').forEach((n) => n.remove());
    expect(container.textContent).not.toMatch(BANNED);
  });
});
