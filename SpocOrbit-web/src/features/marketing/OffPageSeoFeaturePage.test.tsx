import { describe, expect, it } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { OffPageSeoFeaturePage } from './OffPageSeoFeaturePage';

function renderPage(signedIn = false) {
  const store = configureStore({
    reducer: { auth: authReducer },
    ...(signedIn ? { preloadedState: { auth: { user: null, status: 'authenticated' as const, error: null } } } : {}),
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/features/off-page-seo']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/features/off-page-seo" element={<OffPageSeoFeaturePage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-MKT-002
describe('OffPageSeoFeaturePage', () => {
  it('renders every section of the reference in order', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Build Authority, Earn Quality Backlinks & Grow Rankings');
    const h2 = screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent);
    expect(h2.slice(0, 5)).toEqual([
      'Complete Off-Page SEO Toolkit',
      'Why Focus on Off-Page SEO?',
      'How It Works',
      'Ideal For',
      'Grow Your Authority with Off-Page SEO',
    ]);
    const h3 = screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent);
    expect(h3).toEqual([
      'Backlink Analysis', 'Referring Domains', 'Link Quality & Toxicity', 'Competitor Backlinks',
      'Link Monitoring', 'Link Building Opportunities', 'Anchor Text Analysis', 'Off-Page SEO Reports',
      'Step 1: Analyze', 'Step 2: Discover', 'Step 3: Grow',
      'Businesses', 'Agencies', 'Marketers', 'Startups',
    ]);
    // Illustrative preview figures.
    ['1,254', '342', '78', '+36%', 'Referring Domains Growth'].forEach((t) => expect(screen.getByText(t)).toBeInTheDocument());
  });

  it('highlights Features, shows the breadcrumb and wires navigation and CTAs when signed out', () => {
    renderPage();
    const primary = screen.getByRole('navigation', { name: 'Primary' });
    expect(within(primary).getByRole('button', { name: /Features/ })).toHaveClass('is-active');
    expect(within(primary).getByRole('link', { name: 'Off-Page SEO', hidden: true })).toHaveAttribute('href', '/features/off-page-seo');
    const crumbs = screen.getByRole('navigation', { name: 'Breadcrumb' });
    expect(within(crumbs).getByRole('link', { name: 'Features' })).toHaveAttribute('href', '/features');
    expect(within(crumbs).getByText('Off-Page SEO')).toHaveAttribute('aria-current', 'page');
    const trials = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trials).toHaveLength(3); // header, hero, final CTA
    trials.forEach((a) => expect(a).toHaveAttribute('href', '/register'));
    expect(screen.getByRole('link', { name: /Watch Demo/ })).toBeInTheDocument();
    // The preview's date range is illustrative only.
    expect(screen.queryByRole('button', { name: /Last 30 Days/ })).not.toBeInTheDocument();
    expect(within(screen.getByRole('navigation', { name: 'Product' })).getByRole('link', { name: 'Off-Page SEO' }))
      .toHaveAttribute('href', '/features/off-page-seo');
  });

  it('sends Start Free Trial to the app when signed in', () => {
    renderPage(true);
    screen.getAllByRole('link', { name: /Start Free Trial/ }).forEach((a) => expect(a).toHaveAttribute('href', '/dashboard'));
  });
});
