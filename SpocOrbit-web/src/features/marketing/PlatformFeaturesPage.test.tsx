import { describe, expect, it } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { PlatformFeaturesPage } from './PlatformFeaturesPage';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/features']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/features" element={<PlatformFeaturesPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-MKT-004
describe('PlatformFeaturesPage', () => {
  it('renders every section of the reference in order', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('All-in-One SEO & Marketing Platform');
    const h2 = screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent);
    expect(h2.slice(0, 4)).toEqual([
      'Powerful Features for End-to-End Growth',
      'Why Choose SpocOrbit?',
      'Seamless Integrations',
      'Start Growing with SpocOrbit Today',
    ]);
    expect(screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent)).toEqual([
      'Website Audit', 'On-Page SEO', 'Off-Page SEO', 'AI Growth Manager',
      'Scheduled Reports', 'Team Collaboration', 'Monitoring & Alerts', 'Integrations',
    ]);
    expect(screen.getAllByRole('listitem').filter((li) => li.closest('.so-mkt-why__list'))).toHaveLength(5);
    const integrations = screen.getByRole('region', { name: 'Seamless Integrations' });
    expect(within(integrations).getAllByRole('listitem').map((li) => li.textContent)).toEqual([
      'Google Search Console', 'Google Analytics', 'Google Ads', 'WordPress', 'Shopify', 'Meta Ads', 'Bing Webmaster', 'More Integrations',
    ]);
  });

  it('links Learn More only to existing feature pages', () => {
    renderPage();
    const expected: [string, string][] = [
      ['Website Audit', '/features/on-page-seo'],
      ['On-Page SEO', '/features/on-page-seo'],
      ['Off-Page SEO', '/features/off-page-seo'],
      ['AI Growth Manager', '/features/ai-growth-manager'],
      ['Scheduled Reports', '/features/seo-reporting'], // FE-MKT-005
    ];
    expected.forEach(([title, href]) =>
      expect(screen.getByRole('link', { name: `Learn More about ${title}` })).toHaveAttribute('href', href));
    ['Team Collaboration', 'Monitoring & Alerts', 'Integrations'].forEach((title) =>
      expect(screen.queryByRole('link', { name: `Learn More about ${title}` })).not.toBeInTheDocument());
    expect(screen.getAllByText('Learn More')).toHaveLength(8);
  });

  it('wires CTAs, integrations and shared navigation to existing routes', () => {
    renderPage();
    const trials = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trials).toHaveLength(3); // header, hero, final CTA
    trials.forEach((a) => expect(a).toHaveAttribute('href', '/register'));
    expect(screen.getByRole('link', { name: /Book a Demo/ })).toHaveAttribute('href', '/contact');

    const integrations = screen.getByRole('region', { name: 'Seamless Integrations' });
    expect(within(integrations).getAllByRole('link')).toHaveLength(1);
    expect(within(integrations).getByRole('link', { name: 'More Integrations' })).toHaveAttribute('href', '/contact');

    const primary = screen.getByRole('navigation', { name: 'Primary' });
    expect(within(primary).getByRole('button', { name: /Features/ })).toHaveClass('is-active');
    expect(within(screen.getByRole('navigation', { name: 'Product' })).getByRole('link', { name: 'Features' }))
      .toHaveAttribute('href', '/features');
  });
});
