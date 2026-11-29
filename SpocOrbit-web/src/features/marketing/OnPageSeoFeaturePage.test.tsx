import { describe, expect, it } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { OnPageSeoFeaturePage } from './OnPageSeoFeaturePage';

function renderPage(signedIn = false) {
  const store = configureStore({
    reducer: { auth: authReducer },
    ...(signedIn ? { preloadedState: { auth: { user: null, status: 'authenticated' as const, error: null } } } : {}),
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/features/on-page-seo']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/features/on-page-seo" element={<OnPageSeoFeaturePage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-MKT-001
describe('OnPageSeoFeaturePage', () => {
  it('renders every section of the reference in order', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Audit & Optimize Your Website for Higher Search Rankings');
    const h2 = screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent);
    expect(h2.slice(0, 4)).toEqual([
      'Complete On-Page SEO Analysis',
      'Why Use SpocOrbit On-Page SEO?',
      'How It Works',
      "Improve Your Website's SEO Today",
    ]);
    const h3 = screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent);
    expect(h3).toEqual([
      'Website Crawling', 'Technical SEO', 'Page Facts & Metadata', 'Content Quality',
      'Links & Images', 'Sitemaps', 'Recommendations', 'Page Performance',
      'Step 1: Add Your Website', 'Step 2: Run an Audit', 'Step 3: Get Actionable Results',
    ]);
  });

  it('highlights Features, shows the breadcrumb and links CTAs to registration when signed out', () => {
    renderPage();
    const primary = screen.getByRole('navigation', { name: 'Primary' });
    expect(within(primary).getByRole('button', { name: /Features/ })).toHaveClass('is-active');
    const crumbs = screen.getByRole('navigation', { name: 'Breadcrumb' });
    expect(within(crumbs).getByRole('link', { name: 'Features' })).toHaveAttribute('href', '/features');
    expect(within(crumbs).getByText('On-Page SEO')).toHaveAttribute('aria-current', 'page');
    const audits = screen.getAllByRole('link', { name: /Start Free Audit/ });
    expect(audits).toHaveLength(2); // hero, final CTA
    audits.forEach((a) => expect(a).toHaveAttribute('href', '/register'));
    expect(screen.getByRole('link', { name: /Watch Demo/ })).toBeInTheDocument();
    // The preview's "Run New Audit" is illustrative only.
    expect(screen.queryByRole('button', { name: /Run New Audit/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Run New Audit/ })).not.toBeInTheDocument();
    expect(within(screen.getByRole('navigation', { name: 'Product' })).getByRole('link', { name: 'On-Page SEO' }))
      .toHaveAttribute('href', '/features/on-page-seo');
  });

  it('sends Start Free Audit to the app when signed in', () => {
    renderPage(true);
    screen.getAllByRole('link', { name: /Start Free Audit/ }).forEach((a) => expect(a).toHaveAttribute('href', '/dashboard'));
  });
});
