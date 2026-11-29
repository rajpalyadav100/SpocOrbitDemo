import { describe, expect, it } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { SecurityTrustPage } from './SecurityTrustPage';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/security']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/security" element={<SecurityTrustPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const text = (els: HTMLElement[]) => els.map((e) => (e.textContent ?? '').replace(/\s+/g, ' ').trim());

// FE-SEC-001
describe('SecurityTrustPage', () => {
  it('renders every section and item of the reference in order', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Your Data is Safe with SpocOrbit');
    expect(text(screen.getAllByRole('heading', { level: 2 })).slice(0, 5)).toEqual([
      'Our Security Commitment',
      'Compliance & Standards',
      'Data Privacy & Protection',
      'Uptime & Reliability',
      'Experience a Secure & Trusted Platform',
    ]);
    expect(text(screen.getAllByRole('heading', { level: 3 }))).toEqual([
      'Secure Access', 'Data Encryption', 'Account Protection', 'Automatic Backup', 'Threat Monitoring', 'Audit & Activity Logs',
      'ISO 27001', 'SOC 2', 'GDPR', 'Privacy First',
      'High Uptime', 'High Availability', 'Disaster Recovery', 'Scalable & Reliable',
    ]);
    const privacy = screen.getByRole('region', { name: 'Data Privacy & Protection' });
    expect(text(within(privacy).getAllByRole('listitem'))).toEqual([
      'We collect only the data needed to run and improve the platform.',
      'Your data is never sold or shared with third parties.',
      'You stay in control of your data with export and deletion options.',
      'We follow global data protection and privacy regulations (e.g., GDPR).',
    ]);
  });

  it('shows no unverified uptime figure and no official compliance artwork by default', () => {
    renderPage();
    // VITE_PUBLIC_UPTIME_SLA is unset in tests: fallback wording, and no "99.9%" anywhere.
    expect(screen.queryByText(/99\.9%/)).not.toBeInTheDocument();
    expect(screen.getByText('Platform Uptime (Target)')).toBeInTheDocument();
    const compliance = screen.getByRole('region', { name: 'Compliance & Standards' });
    expect(within(compliance).queryAllByRole('img')).toHaveLength(0);
    expect(compliance.querySelectorAll('img')).toHaveLength(0);
  });

  it('wires CTAs and shared navigation to existing routes', () => {
    renderPage();
    const trials = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trials).toHaveLength(3); // header, hero, final CTA
    trials.forEach((a) => expect(a).toHaveAttribute('href', '/register'));
    // No approved video URL is configured in tests: Watch Security Overview falls back to the Contact page.
    expect(screen.getByRole('link', { name: /Watch Security Overview/ })).toHaveAttribute('href', '/contact');
    const company = within(screen.getByRole('navigation', { name: 'Company' })).getByRole('link', { name: 'Security & Trust' });
    expect(company).toHaveAttribute('href', '/security');
    expect(company).toHaveAttribute('aria-current', 'page');
    expect(within(screen.getByRole('navigation', { name: 'Legal' })).getByRole('link', { name: 'Privacy Policy' }))
      .not.toHaveAttribute('aria-current');
  });
});
