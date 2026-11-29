import { afterEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { TermsPage } from './TermsPage';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/terms']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/terms" element={<TermsPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const text = (els: HTMLElement[]) => els.map((e) => (e.textContent ?? '').replace(/\s+/g, ' ').trim());

const SECTION_TITLES = [
  '1. Acceptance of Terms', '2. Use of the Platform', '3. Account & Security', '4. Subscription & Payments',
  '5. Acceptable Use', '6. Intellectual Property', '7. Data & Privacy', '8. Service Availability',
  '9. Limitation of Liability', '10. Termination', '11. Changes to Terms', '12. Governing Law', '13. Contact Us',
];

afterEach(() => vi.restoreAllMocks());

// FE-LEGAL-002
describe('TermsPage', () => {
  it('renders the hero, last-updated date and the 13 sections in order', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Terms & Conditions');
    expect(screen.getByText('Nov 19, 2026')).toHaveAttribute('datetime', '2026-11-19');
    const content = screen.getByRole('article', { name: 'Terms & Conditions' });
    expect(text(within(content).getAllByRole('heading', { level: 2 }))).toEqual(SECTION_TITLES);
    expect(within(screen.getByRole('region', { name: '12. Governing Law' })).getByText(/exclusive jurisdiction of the courts in New Delhi, India\./))
      .toBeInTheDocument();
  });

  it('lists the 13 nav items with Acceptance of Terms active, and scrolls to and activates a clicked section', () => {
    const scroll = vi.fn();
    Element.prototype.scrollIntoView = scroll;
    renderPage();
    const nav = screen.getByRole('navigation', { name: 'On This Page' });
    const links = within(nav).getAllByRole('link');
    expect(text(links)).toEqual(SECTION_TITLES);
    expect(links[0]).toHaveAttribute('aria-current', 'location');

    fireEvent.click(within(nav).getByRole('link', { name: '5. Acceptable Use' }));
    expect(scroll).toHaveBeenCalled();
    expect(within(nav).getByRole('link', { name: '5. Acceptable Use' })).toHaveAttribute('aria-current', 'location');
    expect(links[0]).not.toHaveAttribute('aria-current');
    expect(screen.getByRole('heading', { name: '5. Acceptable Use' })).toHaveFocus();
  });

  it('wires the support and contact actions, in-text references, CTA and the active footer link', () => {
    renderPage();
    expect(screen.getByRole('link', { name: /support@spocdev\.com/ })).toHaveAttribute('href', 'mailto:support@spocdev.com');
    expect(screen.getByRole('link', { name: /legal@spocdev\.com/ })).toHaveAttribute('href', 'mailto:legal@spocdev.com');
    expect(screen.getByRole('link', { name: '+91 98765 43210' })).toHaveAttribute('href', 'tel:+919876543210');
    expect(screen.getByRole('link', { name: /New Ashok Nagar, New Delhi – 110096, India/ }))
      .toHaveAttribute('href', expect.stringContaining('https://www.google.com/maps/'));

    const content = screen.getByRole('article', { name: 'Terms & Conditions' });
    expect(within(content).getByRole('link', { name: 'Pricing page' })).toHaveAttribute('href', '/pricing');
    const privacy = within(content).getAllByRole('link', { name: 'Privacy Policy' });
    expect(privacy).toHaveLength(2); // §1 and §7
    privacy.forEach((a) => expect(a).toHaveAttribute('href', '/privacy-policy'));

    const trials = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trials).toHaveLength(2); // header, final CTA
    trials.forEach((a) => expect(a).toHaveAttribute('href', '/register'));

    const terms = within(screen.getByRole('navigation', { name: 'Legal' })).getByRole('link', { name: 'Terms & Conditions' });
    expect(terms).toHaveAttribute('href', '/terms');
    expect(terms).toHaveAttribute('aria-current', 'page');
  });
});
