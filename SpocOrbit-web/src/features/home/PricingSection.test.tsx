import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import type { Plan } from '../../types/billing';
import { PricingSection } from './PricingSection';

vi.mock('../../api/plansApi', () => ({ listPlans: vi.fn() }));

import { listPlans } from '../../api/plansApi';

const plan = (code: string, name: string, monthlyPrice: number): Plan => ({ id: code, code, name, monthlyPrice, currency: 'USD', isActive: true, features: [] });

function renderPricing() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter>
        <PricingSection />
      </MemoryRouter>
    </Provider>,
  );
}

// FE-HOME-001 §7
describe('PricingSection', () => {
  beforeEach(() => vi.mocked(listPlans).mockReset());

  it('shows API prices on the four cards, marks Pro as Popular and links to registration', async () => {
    vi.mocked(listPlans).mockResolvedValue([plan('FREE', 'Free', 0), plan('STARTER', 'Starter', 25), plan('PRO', 'Pro', 59), plan('AGENCY', 'Agency', 199)]);
    renderPricing();

    await waitFor(() => expect(within(screen.getByTestId('plan-pro')).getByText('$59')).toBeInTheDocument());
    expect(within(screen.getByTestId('plan-starter')).getByText('$25')).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-agency')).getByText('$199')).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-pro')).getByText('Popular')).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-free')).queryByText('Popular')).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Get Started: Free' })).toHaveAttribute('href', '/register');
    expect(screen.getByRole('link', { name: 'Choose Plan: Pro' })).toHaveAttribute('href', '/register?plan=PRO');
  });

  it('keeps the approved prices when the plan API fails', async () => {
    vi.mocked(listPlans).mockRejectedValue(new Error('offline'));
    renderPricing();

    await waitFor(() => expect(listPlans).toHaveBeenCalled());
    expect(within(screen.getByTestId('plan-free')).getByText('$0')).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-starter')).getByText('$19')).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-pro')).getByText('$49')).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-agency')).getByText('$149')).toBeInTheDocument();
  });
});
