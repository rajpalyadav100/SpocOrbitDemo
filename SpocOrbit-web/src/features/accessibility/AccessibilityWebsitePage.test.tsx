import { describe, it, expect, vi, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import { AccessibilityWebsitePage } from './AccessibilityWebsitePage';
import type { A11ySummary } from '../../types/a11y';

vi.mock('../../api/a11yApi', () => ({
  getA11ySummary: vi.fn(),
  getA11yFindings: vi.fn(),
  listA11yRules: vi.fn().mockResolvedValue([]),
}));
vi.mock('../../api/plansApi', () => ({
  listPlans: vi.fn().mockResolvedValue([
    { id: 'p', code: 'Starter', name: 'Starter', monthlyPrice: 1, currency: 'USD', isActive: true, features: [{ featureCode: 'accessibility_scan', isEnabled: true }] },
  ]),
}));
vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn().mockResolvedValue([]) }));

import { getA11yFindings, getA11ySummary } from '../../api/a11yApi';

const WID = '11111111-1111-1111-1111-111111111111';
const BANNED = /\b(compliant|compliance|certified|certification|conformant|passed|pass|score|grade)\b/i;

function summary(over: Partial<A11ySummary> = {}): A11ySummary {
  return {
    websiteId: WID, crawlJobId: '33333333-3333-3333-3333-333333333333', scannedAtUtc: '2026-08-01T00:00:00Z', axeVersion: '4.10.2',
    entitlement: { enabled: true, upgradeFeatureCode: null },
    pagesScanned: 10, pagesFailed: 2, pagesSkipped: 0,
    automatedIssueCount: 12, needsReviewCount: 7, affectedElementCount: 30,
    bySeverity: { Error: 9, Warning: 3 }, byPrinciple: { Perceivable: 12 }, byWcagLevel: { A: 12 },
    topRules: [{ ruleCode: 'A11Y_IMG_ALT', title: 'Images have alternative text', findingCount: 4, elementCount: 9 }],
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
      <MemoryRouter initialEntries={[`/websites/${WID}/accessibility`]}>
        <Routes>
          <Route path="/websites/:websiteId/accessibility" element={<AccessibilityWebsitePage />} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const emptyList = { summary: { total: 0, errors: 0, warnings: 0, infos: 0, needsManualReview: 0 }, findings: [], page: 1, pageSize: 25, totalCount: 0 };

function bodyTextWithoutDisclaimer(container: HTMLElement): string {
  container.querySelectorAll('[data-testid="a11y-disclaimer"]').forEach((n) => n.remove());
  return container.textContent ?? '';
}

describe('AccessibilityWebsitePage', () => {
  beforeEach(() => {
    vi.mocked(getA11ySummary).mockReset();
    vi.mocked(getA11yFindings).mockReset();
    vi.mocked(getA11yFindings).mockResolvedValue(emptyList);
  });

  it('keeps needs-review separate from the automated total and avoids banned wording', async () => {
    vi.mocked(getA11ySummary).mockResolvedValue(summary());
    const { container } = renderPage();

    await waitFor(() => expect(screen.getByText('Automated issues found')).toBeInTheDocument());
    expect(screen.getByText('Automated issues found').previousSibling).toHaveTextContent('12');
    expect(screen.getByText('Needs manual review').previousSibling).toHaveTextContent('7');
    expect(screen.getByRole('link', { name: 'View' })).toHaveAttribute('href', expect.stringContaining('status=Failed'));
    expect(bodyTextWithoutDisclaimer(container)).not.toMatch(BANNED);
  });

  it('shows the zero-issue message without any pass wording', async () => {
    vi.mocked(getA11ySummary).mockResolvedValue(summary({ automatedIssueCount: 0, needsReviewCount: 0, affectedElementCount: 0, pagesFailed: 0, bySeverity: {}, byPrinciple: {}, byWcagLevel: {}, topRules: [] }));
    const { container } = renderPage();

    await waitFor(() => expect(screen.getByText(/Automated checks didn't find issues/)).toBeInTheDocument());
    expect(bodyTextWithoutDisclaimer(container)).not.toMatch(BANNED);
  });

  it('shows the upgrade prompt and requests no findings when not entitled', async () => {
    vi.mocked(getA11ySummary).mockResolvedValue(summary({ entitlement: { enabled: false, upgradeFeatureCode: 'accessibility_scan' }, crawlJobId: null }));
    renderPage();

    await waitFor(() => expect(screen.getByText(/included in Starter/)).toBeInTheDocument());
    expect(getA11yFindings).not.toHaveBeenCalled();
  });

  it('shows the no-scan state', async () => {
    vi.mocked(getA11ySummary).mockResolvedValue(summary({ crawlJobId: null, scannedAtUtc: null }));
    renderPage();

    await waitFor(() => expect(screen.getByText(/No accessibility results yet/)).toBeInTheDocument());
    expect(getA11yFindings).not.toHaveBeenCalled();
  });
});
