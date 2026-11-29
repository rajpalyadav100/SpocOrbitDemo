import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import type { Plan, PlanFeature } from '../../types/billing';
import { PricingPage } from './PricingPage';

vi.mock('../../api/plansApi', () => ({ listPlans: vi.fn() }));

import { listPlans } from '../../api/plansApi';

const plan = (code: string, name: string, monthlyPrice: number, features: PlanFeature[] = []): Plan =>
  ({ id: code, code, name, monthlyPrice, currency: 'USD', isActive: true, features });

const CATALOG: Plan[] = [
  plan('FREE', 'Free', 0),
  plan('STARTER', 'Starter', 25, [
    { featureCode: 'max_websites', numericLimit: 8, isEnabled: true },
    { featureCode: 'offpage_seo', isEnabled: false },
  ]),
  plan('PRO', 'Pro', 59),
  plan('AGENCY', 'Agency', 199),
];

function Search() {
  return <output data-testid="search">{useLocation().search}</output>;
}

function renderPage(signedIn = false) {
  const store = configureStore({
    reducer: { auth: authReducer },
    ...(signedIn ? { preloadedState: { auth: { user: null, status: 'authenticated' as const, error: null } } } : {}),
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/pricing']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/pricing" element={<><PricingPage /><Search /></>} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const card = (code: string) => screen.getByTestId(`pricing-plan-${code}`);

// FE-PRICE-001
describe('PricingPage', () => {
  beforeEach(() => vi.mocked(listPlans).mockReset());

  it('shows the four plans from the catalog with Monthly selected, Pro highlighted and Pricing active', async () => {
    vi.mocked(listPlans).mockResolvedValue(CATALOG);
    renderPage();

    await waitFor(() => expect(within(card('pro')).getByText('$59')).toBeInTheDocument());
    expect(screen.getAllByTestId(/^pricing-plan-/).map((el) => el.dataset.testid))
      .toEqual(['pricing-plan-free', 'pricing-plan-starter', 'pricing-plan-pro', 'pricing-plan-agency']);
    expect(within(card('starter')).getByText('$25')).toBeInTheDocument();
    expect(within(card('agency')).getByText('$199')).toBeInTheDocument();
    expect(within(card('pro')).getByText('Most Popular')).toBeInTheDocument();
    expect(within(card('free')).queryByText('Most Popular')).not.toBeInTheDocument();
    // Catalog limits replace the approved copy on the card and in the comparison table.
    expect(within(card('starter')).getByText('Up to 8 Websites')).toBeInTheDocument();
    const offPage = screen.getByRole('row', { name: /^Off-Page SEO/ });
    expect(within(offPage).getAllByRole('cell')[1]).toHaveTextContent('Not included');
    expect(within(screen.getByRole('row', { name: /^Websites/ })).getAllByRole('cell')[1]).toHaveTextContent('Up to 8');

    expect(screen.getByRole('radio', { name: 'Monthly' })).toHaveAttribute('aria-checked', 'true');
    expect(within(screen.getByRole('navigation', { name: 'Primary' })).getByRole('link', { name: 'Pricing' }))
      .toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('link', { name: 'Get Started: Free' })).toHaveAttribute('href', '/register');
    expect(screen.getByRole('link', { name: 'Choose Plan: Pro' })).toHaveAttribute('href', '/register?plan=PRO&interval=month');
    expect(screen.getByRole('link', { name: /View All FAQs/ })).toHaveAttribute('href', '/faqs');
    expect(screen.getAllByRole('link', { name: /Start Free Trial/ }).every((a) => a.getAttribute('href') === '/register')).toBe(true);
  });

  it('switches to Yearly without refetching, keeps monthly prices while yearly billing is not configured', async () => {
    vi.mocked(listPlans).mockResolvedValue(CATALOG);
    renderPage();
    await waitFor(() => expect(within(card('pro')).getByText('$59')).toBeInTheDocument());

    fireEvent.click(screen.getByRole('radio', { name: 'Yearly' }));

    expect(screen.getByRole('radio', { name: 'Yearly' })).toHaveAttribute('aria-checked', 'true');
    expect(screen.getByTestId('search')).toHaveTextContent('?interval=year');
    expect(screen.getByText(/Yearly billing is not available yet/)).toHaveAttribute('role', 'status');
    expect(screen.queryByText('Save 20%')).not.toBeInTheDocument();
    expect(within(card('pro')).getByText('$59')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Choose Plan: Pro' })).toHaveAttribute('href', '/register?plan=PRO&interval=month');
    expect(listPlans).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole('radio', { name: 'Monthly' }));
    expect(screen.getByRole('radio', { name: 'Monthly' })).toHaveAttribute('aria-checked', 'true');
    expect(screen.getByTestId('search').textContent).toBe('');
  });

  it('keeps the approved prices when the catalog fails', async () => {
    vi.mocked(listPlans).mockRejectedValue(new Error('offline'));
    renderPage();

    await waitFor(() => expect(listPlans).toHaveBeenCalled());
    expect(within(card('free')).getByText('$0')).toBeInTheDocument();
    expect(within(card('starter')).getByText('$19')).toBeInTheDocument();
    expect(within(card('pro')).getByText('$49')).toBeInTheDocument();
    expect(within(card('agency')).getByText('$149')).toBeInTheDocument();
  });

  it('sends signed-in visitors to Plans & billing with the chosen plan', async () => {
    vi.mocked(listPlans).mockResolvedValue(CATALOG);
    renderPage(true);

    await waitFor(() => expect(screen.getByRole('link', { name: 'Choose Plan: Agency' }))
      .toHaveAttribute('href', '/settings/billing?plan=AGENCY&interval=month'));
  });

  it('expands and collapses each FAQ answer', async () => {
    vi.mocked(listPlans).mockResolvedValue(CATALOG);
    renderPage();
    await waitFor(() => expect(listPlans).toHaveBeenCalled());

    const buttons = screen.getAllByRole('button', { expanded: false }).filter((b) => b.classList.contains('so-pricing-faq__toggle'));
    expect(buttons.map((b) => b.textContent)).toEqual([
      'Can I try SpocOrbit for free?',
      'Do I need a credit card for the free trial?',
      'Can I change my plan later?',
      'What happens if I exceed my plan limits?',
      'Do you offer discounts for annual plans?',
    ]);
    buttons.forEach((b) => {
      fireEvent.click(b);
      expect(b).toHaveAttribute('aria-expanded', 'true');
      expect(document.getElementById(b.getAttribute('aria-controls')!)).toBeVisible();
      fireEvent.click(b);
      expect(b).toHaveAttribute('aria-expanded', 'false');
      expect(document.getElementById(b.getAttribute('aria-controls')!)).not.toBeVisible();
    });
  });
});
