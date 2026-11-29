import { describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Navigate, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { RefundPolicyPage } from './RefundPolicyPage';

function renderPage(path = '/refund-policy') {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/refund-policy" element={<RefundPolicyPage />} />
            <Route path="/refund" element={<Navigate to="/refund-policy" replace />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const text = (els: HTMLElement[]) => els.map((e) => (e.textContent ?? '').replace(/\s+/g, ' ').trim());

const SECTION_TITLES = [
  '1. Overview', '2. Refund Eligibility', '3. Refund Request Process', '4. Refund Timelines', '5. Non-Refundable Cases',
  '6. Trial Plans', '7. Subscription Changes', '8. Contact Us',
];

// FE-LEGAL-004
describe('RefundPolicyPage', () => {
  it('renders the hero, last-updated date, the 8 sections in order and the 3 numbered request steps', () => {
    renderPage('/refund'); // legacy URL redirects
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Refund Policy');
    expect(screen.getByText('Nov 19, 2026')).toHaveAttribute('datetime', '2026-11-19');
    const content = screen.getByRole('article', { name: 'Refund Policy' });
    expect(text(within(content).getAllByRole('heading', { level: 2 }))).toEqual(SECTION_TITLES);

    const steps = within(screen.getByRole('list', { name: 'Refund request steps' })).getAllByRole('listitem');
    expect(steps.map((li) => li.firstElementChild?.textContent)).toEqual(['1', '2', '3']);
    expect(text(steps.map((li) => li.lastElementChild as HTMLElement))).toEqual([
      'Contact our support team at support@spocdev.com with your account details (registered email, plan, and payment reference).',
      'Our team will review your request and may ask for additional information if needed.',
      'You will receive a confirmation email with the refund decision and next steps.',
    ]);
  });

  it('lists the 8 nav items with Overview active, and scrolls to and activates a clicked section', () => {
    const scroll = vi.fn();
    Element.prototype.scrollIntoView = scroll;
    renderPage();
    const nav = screen.getByRole('navigation', { name: 'On This Page' });
    const links = within(nav).getAllByRole('link');
    expect(text(links)).toEqual(SECTION_TITLES);
    expect(links[0]).toHaveAttribute('aria-current', 'location');

    fireEvent.click(within(nav).getByRole('link', { name: '6. Trial Plans' }));
    expect(scroll).toHaveBeenCalled();
    expect(within(nav).getByRole('link', { name: '6. Trial Plans' })).toHaveAttribute('aria-current', 'location');
    expect(screen.getByRole('heading', { name: '6. Trial Plans' })).toHaveFocus();
  });

  it('wires the support, contact, subscription and CTA links and the active footer link', () => {
    renderPage();
    // Need Help? card, §3 step and §8 contact row all open the approved support mailbox.
    const mailLinks = screen.getAllByRole('link', { name: /support@spocdev\.com/ });
    expect(mailLinks).toHaveLength(3);
    mailLinks.forEach((l) => expect(l).toHaveAttribute('href', 'mailto:support@spocdev.com'));
    expect(screen.getByRole('link', { name: '+91 98765 43210' })).toHaveAttribute('href', 'tel:+919876543210');
    expect(screen.getByRole('link', { name: /New Ashok Nagar, New Delhi – 110096, India/ }))
      .toHaveAttribute('href', expect.stringContaining('https://www.google.com/maps/'));

    // §7 (signed out): plan changes → Pricing, cancellation → Billing.
    expect(screen.getByRole('link', { name: 'Upgrade or downgrade your plan' })).toHaveAttribute('href', '/pricing');
    expect(screen.getByRole('link', { name: 'Cancel your subscription' })).toHaveAttribute('href', '/billing');

    expect(screen.getByRole('link', { name: /Contact Support/ })).toHaveAttribute('href', '/contact');

    const refund = within(screen.getByRole('navigation', { name: 'Legal' })).getByRole('link', { name: 'Refund Policy' });
    expect(refund).toHaveAttribute('href', '/refund-policy');
    expect(refund).toHaveAttribute('aria-current', 'page');
  });
});
