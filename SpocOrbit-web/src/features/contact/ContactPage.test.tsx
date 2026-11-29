import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { ContactPage } from './ContactPage';

vi.mock('../../api/contactApi', () => ({ createContactMessage: vi.fn() }));

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/contact']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/contact" element={<ContactPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-CONTACT-001
describe('ContactPage', () => {
  beforeEach(() => {
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText: vi.fn().mockResolvedValue(undefined) } });
  });

  it('renders the approved sections inside the public layout with Contact active and configured destinations', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Get in Touch with SpocOrbit');
    expect(within(screen.getByRole('navigation', { name: 'Primary' })).getByRole('link', { name: 'Contact' }))
      .toHaveAttribute('aria-current', 'page');
    ['Quick Response', 'Expert Support', 'Business Friendly'].forEach((t) => expect(screen.getByText(t)).toBeInTheDocument());

    const cards = within(screen.getByRole('list', { name: "Let's Connect" })).getAllByRole('heading', { level: 3 });
    expect(cards.map((h) => h.textContent)).toEqual(['Email Us', 'Call Us', 'Chat on WhatsApp', 'Book a Demo']);
    expect(screen.getByRole('link', { name: 'support@spocorbit.com' })).toHaveAttribute('href', 'mailto:support@spocorbit.com');
    expect(screen.getByRole('link', { name: '+91 98765 43210' })).toHaveAttribute('href', 'tel:+919876543210');
    expect(screen.getByRole('link', { name: /on WhatsApp/ })).toHaveAttribute('href', 'https://wa.me/919876543210');
    // No approved booking URL is configured: the button is disabled, never a guessed link.
    expect(screen.getByRole('button', { name: /Schedule a Demo/ })).toBeDisabled();

    expect(screen.getByRole('heading', { name: 'Send Us a Message' })).toBeInTheDocument();
    expect(screen.getByText('SPOCDEV Technologies', { selector: 'p' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /View on Map/ }).getAttribute('href')).toMatch(/^https:\/\/www\.google\.com\/maps\/search\//);
    expect(screen.getByRole('link', { name: /Get Directions/ }).getAttribute('href')).toMatch(/^https:\/\/www\.google\.com\/maps\/dir\//);
    expect(screen.getByRole('heading', { name: 'Still Have Questions?' })).toBeInTheDocument();
    expect(within(screen.getByRole('navigation', { name: 'Company' })).getByRole('link', { name: 'Contact Us' })).toHaveAttribute('href', '/contact');
  });

  it('copies the email address and confirms it', async () => {
    renderPage();
    fireEvent.click(screen.getByRole('button', { name: 'Copy email address' }));

    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('support@spocorbit.com');
    expect(await screen.findByText('Email address copied.')).toBeInTheDocument();
  });

  it('expands and collapses an FAQ answer', () => {
    renderPage();
    const question = screen.getByRole('button', { name: 'What is the typical response time?' });

    fireEvent.click(question);
    expect(question).toHaveAttribute('aria-expanded', 'true');
    fireEvent.click(question);
    expect(question).toHaveAttribute('aria-expanded', 'false');
  });

  it('Talk to an Expert opens the message form with Sales & Pricing selected', () => {
    renderPage();
    fireEvent.click(screen.getByRole('button', { name: /Talk to an Expert/ }));

    expect(screen.getByLabelText('Subject')).toHaveValue('Sales & Pricing');
    expect(screen.getByLabelText('Full Name')).toHaveFocus();
  });
});
