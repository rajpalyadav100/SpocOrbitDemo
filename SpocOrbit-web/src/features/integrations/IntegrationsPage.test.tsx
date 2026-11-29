import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { IntegrationsPage } from './IntegrationsPage';

/** Stand-in login screen that shows where login would return to. */
function LoginProbe() {
  const state = useLocation().state as { from?: { pathname: string } } | null;
  return <p>login returns to {state?.from?.pathname}</p>;
}

function renderPage(signedIn = false) {
  const store = configureStore({
    reducer: { auth: authReducer },
    ...(signedIn ? { preloadedState: { auth: { user: null, status: 'authenticated' as const, error: null } } } : {}),
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/integrations']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/integrations" element={<IntegrationsPage />} />
          </Route>
          <Route path="/login" element={<LoginProbe />} />
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const CARDS = [
  'Google Search Console', 'Google Analytics', 'Google Ads', 'Meta Ads', 'Bing Webmaster',
  'WordPress', 'Shopify', 'Ahrefs', 'SEMrush', 'More Integrations',
];
const NO_FLOW = ['Google Search Console', 'Google Ads', 'Meta Ads', 'Bing Webmaster', 'Ahrefs', 'SEMrush'];

// FE-INT-001
describe('IntegrationsPage', () => {
  it('renders every section, the ten cards and the four steps in the reference order, without claiming a connection', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Connect SpocOrbit with Your Favorite Tools');
    expect(screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent).slice(0, 4)).toEqual([
      'Popular Integrations',
      'How Integrations Work?',
      'Benefits of Integrating with SpocOrbit',
      'Ready to Connect Your Tools?',
    ]);
    const highlights = screen.getByRole('region', { name: 'Integration highlights' });
    expect(within(highlights).getAllByRole('listitem').map((li) => li.textContent)).toEqual([
      'Seamless SetupConnect in just a few clicks.',
      'Real-time SyncKeep data always up to date.',
      'Secure & ReliableEnterprise-grade security.',
      'Unified InsightsAll your marketing data in one place.',
    ]);
    const popular = screen.getByRole('region', { name: 'Popular Integrations' });
    expect(within(popular).getAllByRole('heading', { level: 3 }).map((h) => h.textContent)).toEqual(CARDS);
    expect(within(popular).queryByText(/Connected/)).not.toBeInTheDocument();
    const steps = within(screen.getByRole('region', { name: 'How Integrations Work?' })).getAllByRole('listitem');
    expect(steps.map((li) => within(li).getByRole('heading').textContent)).toEqual([
      'Step 1: Choose a Tool', 'Step 2: Connect Your Account', 'Step 3: Sync Your Data', 'Step 4: Get Unified Insights',
    ]);
    expect(within(screen.getByRole('region', { name: 'Benefits of Integrating with SpocOrbit' })).getAllByRole('listitem')).toHaveLength(4);
  });

  it('signed out: trial goes to registration, Connect goes through login to the existing flow, others to Contact', () => {
    renderPage();
    screen.getAllByRole('link', { name: /Start Free Trial/ }).forEach((a) => expect(a).toHaveAttribute('href', '/register'));
    expect(screen.getByRole('link', { name: /Watch Integrations Demo/ })).toHaveAttribute('href', '/integrations#how-integrations-work');
    NO_FLOW.forEach((n) => expect(screen.getByRole('link', { name: `Connect ${n}` })).toHaveAttribute('href', '/contact'));
    expect(screen.getByRole('link', { name: /View All/ })).toHaveAttribute('href', '/contact');
    // OFF-REMOVE-001: Google Analytics lost its in-app flow (the ROI screen) and now goes to Contact.
    expect(screen.getByRole('link', { name: 'Connect Google Analytics' })).toHaveAttribute('href', '/contact');
    ['WordPress', 'Shopify'].forEach((n) =>
      expect(screen.getByRole('link', { name: `Connect ${n}` })).toHaveAttribute('href', '/login'));

    fireEvent.click(screen.getByRole('link', { name: 'Connect WordPress' }));
    expect(screen.getByText('login returns to /on-page-seo/cms/connect')).toBeInTheDocument();
  });

  it('signed in: Connect opens the existing in-app connection flows and trial goes to the dashboard', () => {
    renderPage(true);
    // OFF-REMOVE-001: the ROI integrations screen was removed with Off-Page SEO, so Google Analytics falls back to Contact.
    expect(screen.getByRole('link', { name: 'Connect Google Analytics' })).toHaveAttribute('href', '/contact');
    expect(screen.getByRole('link', { name: 'Connect WordPress' })).toHaveAttribute('href', '/on-page-seo/cms/connect');
    expect(screen.getByRole('link', { name: 'Connect Shopify' })).toHaveAttribute('href', '/on-page-seo/cms/connect');
    expect(screen.getByRole('link', { name: 'Connect Google Search Console' })).toHaveAttribute('href', '/contact');
    const main = screen.getByRole('main');
    within(main).getAllByRole('link', { name: /Start Free Trial/ }).forEach((a) => expect(a).toHaveAttribute('href', '/dashboard'));
  });
});
