import { describe, expect, it } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { PARTNERS } from '../marketing/partners';
import { AboutPage } from './AboutPage';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/about']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/about" element={<AboutPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-ABOUT-001
describe('AboutPage', () => {
  it('renders the approved sections in order inside the public layout with About active', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Building Smarter SEO & Marketing Tools for Sustainable Growth');
    expect(within(screen.getByRole('navigation', { name: 'Primary' })).getByRole('link', { name: 'About' }))
      .toHaveAttribute('aria-current', 'page');

    const stats = within(screen.getByRole('region', { name: 'Company statistics' }));
    ['10,000+', '2,500+', '1M+', '98%'].forEach((v) => expect(stats.getByText(v)).toBeInTheDocument());

    expect(screen.getByRole('heading', { name: 'Our Mission' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Our Vision' })).toBeInTheDocument();

    const values = within(screen.getByRole('region', { name: 'Our Core Values' })).getAllByRole('heading', { level: 3 });
    expect(values.map((h) => h.textContent)).toEqual(['Customer First', 'Innovation', 'Trust & Transparency', 'Growth Together']);

    expect(within(screen.getByRole('list', { name: 'SpocOrbit team portraits' })).getAllByRole('listitem')).toHaveLength(4);

    const trusted = within(screen.getByRole('region', { name: 'Trusted by Growing Businesses' }));
    expect(trusted.getAllByRole('img').map((i) => i.getAttribute('alt'))).toEqual(PARTNERS.map((p) => p.name));

    expect(screen.getByRole('heading', { name: 'Ready to Grow with SpocOrbit?' })).toBeInTheDocument();
    expect(within(screen.getByRole('navigation', { name: 'Company' })).getByRole('link', { name: 'About Us' })).toHaveAttribute('href', '/about');
  });

  it('connects the CTAs to registration and Watch Our Story to the mission section', () => {
    renderPage();

    const trialLinks = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trialLinks.length).toBe(3); // header, hero, final CTA
    trialLinks.forEach((a) => expect(a).toHaveAttribute('href', '/register'));

    expect(screen.getByRole('link', { name: /Watch Our Story/ })).toHaveAttribute('href', '#our-mission');
    expect(document.getElementById('our-mission')).toContainElement(screen.getByRole('heading', { name: 'Our Mission' }));
  });
});
