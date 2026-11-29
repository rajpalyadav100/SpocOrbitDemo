import { afterEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Navigate, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { PrivacyPolicyPage } from './PrivacyPolicyPage';

function renderPage(path = '/privacy-policy') {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/privacy-policy" element={<PrivacyPolicyPage />} />
            <Route path="/privacy" element={<Navigate to="/privacy-policy" replace />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const text = (els: HTMLElement[]) => els.map((e) => (e.textContent ?? '').replace(/\s+/g, ' ').trim());

const SECTION_TITLES = [
  '1. Overview', '2. Information We Collect', '3. How We Use Your Information', '4. How We Share Information',
  '5. Data Security', '6. Data Retention', '7. Your Rights & Choices', '8. Cookies & Tracking',
  '9. Third-Party Services', '10. Changes to This Policy', '11. Contact Us',
];

afterEach(() => vi.restoreAllMocks());

// FE-LEGAL-001
describe('PrivacyPolicyPage', () => {
  it('renders the hero, the 11 sections in order and their approved bullets', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Privacy Policy');
    expect(screen.getByText('Nov 19, 2026')).toHaveAttribute('datetime', '2026-11-19');
    const content = screen.getByRole('article', { name: 'Privacy Policy' });
    expect(text(within(content).getAllByRole('heading', { level: 2 }))).toEqual(SECTION_TITLES);
    expect(text(within(screen.getByRole('region', { name: '2. Information We Collect' })).getAllByRole('listitem'))).toEqual([
      'Account information (name, email, phone, organization, etc.)',
      'Usage information (features used, activity logs, performance data)',
      'Website data (IP address, browser type, device, referring pages)',
      'Marketing information (preferences, subscriptions, and communications)',
    ]);
    expect(within(screen.getByRole('region', { name: '4. How We Share Information' })).getAllByRole('listitem')).toHaveLength(3);
    expect(within(screen.getByRole('region', { name: '7. Your Rights & Choices' })).getAllByRole('listitem')).toHaveLength(4);
  });

  it('lists the 11 nav items with Overview active, and scrolls to and activates a clicked section', () => {
    const scroll = vi.fn();
    Element.prototype.scrollIntoView = scroll;
    renderPage();
    const nav = screen.getByRole('navigation', { name: 'On This Page' });
    const links = within(nav).getAllByRole('link');
    expect(text(links)).toEqual(SECTION_TITLES);
    expect(links[0]).toHaveAttribute('aria-current', 'location');

    fireEvent.click(within(nav).getByRole('link', { name: '5. Data Security' }));
    expect(scroll).toHaveBeenCalled();
    expect(within(nav).getByRole('link', { name: '5. Data Security' })).toHaveAttribute('aria-current', 'location');
    expect(links[0]).not.toHaveAttribute('aria-current');
    expect(screen.getByRole('heading', { name: '5. Data Security' })).toHaveFocus();
  });

  it('wires email, phone, address, CTAs and the active footer link', () => {
    renderPage();
    const emails = screen.getAllByRole('link', { name: /privacy@spocdev\.com/ });
    expect(emails).toHaveLength(2); // Privacy Queries card + Contact Us row
    emails.forEach((a) => expect(a).toHaveAttribute('href', 'mailto:privacy@spocdev.com'));
    expect(screen.getByRole('link', { name: '+91 98765 43210' })).toHaveAttribute('href', 'tel:+919876543210');
    expect(screen.getByRole('link', { name: /New Ashok Nagar, New Delhi – 110096, India/ }))
      .toHaveAttribute('href', expect.stringContaining('https://www.google.com/maps/'));

    const trials = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trials).toHaveLength(2); // header, final CTA (the hero has no CTA)
    trials.forEach((a) => expect(a).toHaveAttribute('href', '/register'));

    const privacy = within(screen.getByRole('navigation', { name: 'Legal' })).getByRole('link', { name: 'Privacy Policy' });
    expect(privacy).toHaveAttribute('href', '/privacy-policy');
    expect(privacy).toHaveAttribute('aria-current', 'page');
  });

  it('redirects the legacy /privacy URL', () => {
    renderPage('/privacy');
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Privacy Policy');
  });
});
