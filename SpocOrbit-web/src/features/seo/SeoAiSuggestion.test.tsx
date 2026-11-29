import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { generateSeoCopySuggestion } from '../../api/seoApi';
import { getUsage } from '../../api/plansApi';
import type { UsageSnapshot } from '../../types/billing';
import { freePlan, planStore } from '../billing/planFixtures';
import { PAID_FEATURE } from '../billing/usePlanFeature';
import { SeoAiSuggestion } from './SeoAiSuggestion';

vi.mock('../../api/seoApi', () => ({ generateSeoCopySuggestion: vi.fn() }));
vi.mock('../../api/plansApi', () => ({ getUsage: vi.fn(), listPlans: vi.fn(), currentPlan: vi.fn() }));

const paid = () => freePlan({ [PAID_FEATURE.ai]: true });
const usage = (remaining: number): UsageSnapshot => ({
  organizationId: 'o1',
  items: [{ featureCode: PAID_FEATURE.ai, limit: 500, used: 500 - remaining, remaining, enabled: true, limitReached: remaining <= 0 }],
});

function renderIt(ruleCode = 'META-010') {
  return render(
    <Provider store={planStore(paid())}>
      <MemoryRouter><SeoAiSuggestion websiteId="w1" findingId="f1" ruleCode={ruleCode} /></MemoryRouter>
    </Provider>,
  );
}

describe('SeoAiSuggestion', () => {
  beforeEach(() => vi.clearAllMocks());

  it('offers a suggestion for any SEO rule and shows how-to-fix steps and a snippet', async () => {
    vi.mocked(getUsage).mockResolvedValue(usage(120));
    vi.mocked(generateSeoCopySuggestion).mockResolvedValue({
      suggestedTitle: null, suggestedMetaDescription: null, suggestedH1: null, suggestedJsonLd: null, suggestedAltTexts: null,
      rationale: 'Twitter shares need a card.', howToFix: ['Add the twitter:card tag to <head>'], codeSnippet: '<meta name="twitter:card" content="summary">',
    });
    renderIt();

    expect(await screen.findByText(/120 left/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /show me how to fix this/i }));

    expect(await screen.findByText('Add the twitter:card tag to <head>')).toBeInTheDocument();
    expect(screen.getByText('<meta name="twitter:card" content="summary">')).toBeInTheDocument();
    expect(generateSeoCopySuggestion).toHaveBeenCalledWith('w1', 'f1');
  });

  it('removes the action when the AI credits are used up', async () => {
    vi.mocked(getUsage).mockResolvedValue(usage(5));
    renderIt();

    expect(await screen.findByRole('note')).toHaveTextContent(/used your plan's AI credits/);
    expect(screen.queryByRole('button', { name: /show me how to fix/i })).not.toBeInTheDocument();
  });

  it('removes the action when the backend refuses with 402', async () => {
    vi.mocked(getUsage).mockRejectedValue(new Error('offline'));
    vi.mocked(generateSeoCopySuggestion).mockRejectedValue({ isAxiosError: true, response: { status: 402, data: {} } });
    renderIt();

    fireEvent.click(screen.getByRole('button', { name: /show me how to fix this/i }));
    await waitFor(() => expect(screen.queryByRole('button', { name: /show me how to fix/i })).not.toBeInTheDocument());
    expect(screen.getByRole('note')).toHaveTextContent(/used your plan's AI credits/);
  });
});
