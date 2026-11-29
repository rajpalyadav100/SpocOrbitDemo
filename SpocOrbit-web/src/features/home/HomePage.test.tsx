import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { HomePage } from './HomePage';

vi.mock('../../api/plansApi', () => ({ listPlans: vi.fn(), currentPlan: vi.fn() }));

import { listPlans, currentPlan } from '../../api/plansApi';

function renderHome() {
  // Signed out: the auth slice starts in 'checking' and the page must not wait for it.
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/" element={<HomePage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-HOME-001
describe('HomePage', () => {
  beforeEach(() => {
    vi.mocked(listPlans).mockReset().mockResolvedValue([]);
    vi.mocked(currentPlan).mockReset();
  });

  it('renders every section of the reference in order, signed out', async () => {
    renderHome();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Audit. Optimize. Grow.Your Website with AI');
    const h2 = screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent);
    expect(h2.slice(0, 6)).toEqual([
      'Trusted by growing businesses and marketing teams',
      'Everything You Need to Grow Organically',
      'Get SEO Resultsin 3 Simple Steps',
      'Simple & Flexible Pricing',
      'What Our Users Say',
      'Ready to Grow Your Website?',
    ]);
    expect(screen.getAllByRole('heading', { level: 3 })).toHaveLength(6 + 3 + 4); // feature cards, steps, plans
    await waitFor(() => expect(listPlans).toHaveBeenCalledTimes(1));
    expect(currentPlan).not.toHaveBeenCalled();
  });

  it('links the header, feature cards and CTAs to the public flows', () => {
    renderHome();
    const primary = screen.getByRole('navigation', { name: 'Primary' });
    expect(within(primary).getByRole('link', { name: 'Home' })).toHaveAttribute('aria-current', 'page');
    expect(within(primary).getByRole('link', { name: 'Pricing' })).toHaveAttribute('href', '/pricing'); // FE-PRICE-001
    expect(within(primary).getByRole('link', { name: 'Login' })).toHaveAttribute('href', '/login');
    expect(within(primary).getByRole('link', { name: 'Start Free Trial' })).toHaveAttribute('href', '/register');
    expect(screen.getByRole('link', { name: /Find and fix on-page/ })).toHaveAttribute('href', '/register');
    expect(screen.getAllByRole('link', { name: /Start Free Trial/ })).toHaveLength(3); // header, hero, final CTA
  });

  it('renders the footer columns with their routes', () => {
    renderHome();
    expect(within(screen.getByRole('navigation', { name: 'Legal' })).getByRole('link', { name: 'Privacy Policy' })).toHaveAttribute('href', '/privacy-policy');
    expect(within(screen.getByRole('navigation', { name: 'Company' })).getByRole('link', { name: 'About Us' })).toHaveAttribute('href', '/about');
    expect(within(screen.getByRole('navigation', { name: 'Resources' })).getByRole('link', { name: 'Blog' })).toHaveAttribute('href', '/blog');
  });
});
