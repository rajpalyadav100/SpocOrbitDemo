import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Navigate, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { CookiePreferenceHost } from '../../consent/CookiePreferenceHost';
import { CONSENT_STORAGE_KEY, resetConsentForTests } from '../../consent/cookieConsent';
import { CookiePolicyPage } from './CookiePolicyPage';

function renderPage(path = '/cookie-policy') {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/cookie-policy" element={<CookiePolicyPage />} />
            <Route path="/cookies" element={<Navigate to="/cookie-policy" replace />} />
          </Route>
        </Routes>
        <CookiePreferenceHost />
      </MemoryRouter>
    </Provider>,
  );
}

const text = (els: HTMLElement[]) => els.map((e) => (e.textContent ?? '').replace(/\s+/g, ' ').trim());

const SECTION_TITLES = [
  '1. Overview', '2. What Are Cookies', '3. Types of Cookies We Use', '4. How We Use Cookies', '5. Third-Party Cookies',
  '6. Managing Your Cookie Preferences', '7. Cookie Retention', '8. Changes to This Policy', '9. Contact Us',
];

beforeEach(() => {
  window.localStorage.clear();
  resetConsentForTests();
});

// FE-LEGAL-003
describe('CookiePolicyPage', () => {
  it('renders the hero, last-updated date, the 9 sections in order, the approved bullets and provider cards', () => {
    renderPage('/cookies'); // legacy URL redirects
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Cookie Policy');
    expect(screen.getByText('Nov 19, 2026')).toHaveAttribute('datetime', '2026-11-19');
    const content = screen.getByRole('article', { name: 'Cookie Policy' });
    expect(text(within(content).getAllByRole('heading', { level: 2 }))).toEqual(SECTION_TITLES);

    expect(text(within(screen.getByRole('region', { name: '3. Types of Cookies We Use' })).getAllByRole('listitem'))).toEqual([
      'Essential Cookies: Required for the platform to function (e.g., login, security, session).',
      'Performance Cookies: Help us understand how users interact with the platform (e.g., page views, usage analytics).',
      'Functional Cookies: Remember your preferences (e.g., language, region, settings).',
      'Marketing Cookies: Used to deliver relevant content and marketing (e.g., ad performance, remarketing) where permitted.',
    ]);
    const third = screen.getByRole('region', { name: '5. Third-Party Cookies' });
    expect(text(within(within(third).getByRole('list', { name: 'Third-party services' })).getAllByRole('listitem')))
      .toEqual(['Google Analytics', 'Google Ads', 'Meta Ads', 'Microsoft Clarity']);
    expect(within(third).getByText(/in accordance with their own privacy and cookie policies\./)).toBeInTheDocument();
  });

  it('lists the 9 nav items with Overview active, and scrolls to and activates a clicked section', () => {
    const scroll = vi.fn();
    Element.prototype.scrollIntoView = scroll;
    renderPage();
    const nav = screen.getByRole('navigation', { name: 'On This Page' });
    const links = within(nav).getAllByRole('link');
    expect(text(links)).toEqual(SECTION_TITLES);
    expect(links[0]).toHaveAttribute('aria-current', 'location');

    fireEvent.click(within(nav).getByRole('link', { name: '7. Cookie Retention' }));
    expect(scroll).toHaveBeenCalled();
    expect(within(nav).getByRole('link', { name: '7. Cookie Retention' })).toHaveAttribute('aria-current', 'location');
    expect(screen.getByRole('heading', { name: '7. Cookie Retention' })).toHaveFocus();
  });

  it('wires the contact actions and the active footer link', () => {
    renderPage();
    expect(screen.getByRole('link', { name: /privacy@spocdev\.com/ })).toHaveAttribute('href', 'mailto:privacy@spocdev.com');
    expect(screen.getByRole('link', { name: '+91 98765 43210' })).toHaveAttribute('href', 'tel:+919876543210');
    expect(screen.getByRole('link', { name: /New Ashok Nagar, New Delhi – 110096, India/ }))
      .toHaveAttribute('href', expect.stringContaining('https://www.google.com/maps/'));

    const cookie = within(screen.getByRole('navigation', { name: 'Legal' })).getByRole('link', { name: 'Cookie Policy' });
    expect(cookie).toHaveAttribute('href', '/cookie-policy');
    expect(cookie).toHaveAttribute('aria-current', 'page');
  });

  it('opens the same preference center from both Manage Cookies buttons and reflects saved choices on reopen', () => {
    renderPage();
    const [choicesBtn, ctaBtn] = screen.getAllByRole('button', { name: /Manage Cookies/ });
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();

    fireEvent.click(choicesBtn);
    let dialog = screen.getByRole('dialog', { name: 'Cookie Preferences' });
    const essential = within(dialog).getByRole('switch', { name: 'Essential Cookies' });
    expect(essential).toBeChecked();
    expect(essential).toBeDisabled();
    expect(within(dialog).getByRole('switch', { name: 'Performance Cookies' })).not.toBeChecked();

    fireEvent.click(within(dialog).getByRole('switch', { name: 'Performance Cookies' }));
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save preferences' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(JSON.parse(window.localStorage.getItem(CONSENT_STORAGE_KEY) ?? '{}'))
      .toMatchObject({ performance: true, functional: false, marketing: false });

    fireEvent.click(ctaBtn);
    dialog = screen.getByRole('dialog', { name: 'Cookie Preferences' });
    expect(within(dialog).getByRole('switch', { name: 'Performance Cookies' })).toBeChecked();
    expect(within(dialog).getByRole('switch', { name: 'Marketing Cookies' })).not.toBeChecked();
  });
});
