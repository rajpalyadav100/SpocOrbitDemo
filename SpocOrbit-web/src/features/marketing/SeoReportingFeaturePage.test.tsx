import { describe, expect, it } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { SeoReportingFeaturePage } from './SeoReportingFeaturePage';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/features/seo-reporting']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/features/seo-reporting" element={<SeoReportingFeaturePage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-MKT-005
describe('SeoReportingFeaturePage', () => {
  it('renders every section and item of the reference in order', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Automated SEO Reports That Drive Growth');
    const h2 = screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent);
    expect(h2.slice(0, 5)).toEqual([
      'Comprehensive SEO Reporting',
      'Report Templates',
      'Automate & Share',
      'Why Use SpocOrbit Reports?',
      'See Your SEO Progress in Action',
    ]);
    const h3 = screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent);
    expect(h3).toEqual([
      'Performance Report', 'On-Page SEO Report', 'Off-Page SEO Report', 'Competitor Report', 'Keyword Report', 'Scheduled Reports',
      'Sample SEO Report',
      'SEO Monthly Report', 'Client Report (White-Label)', 'Executive Summary',
      'Step 1. Schedule', 'Step 2. Select Recipients', 'Step 3. Get Reports',
    ]);
    const benefits = within(screen.getByRole('region', { name: 'Reporting benefits' })).getAllByRole('listitem');
    expect(benefits.map((li) => li.textContent)).toEqual([
      'Automated ReportsSave time with scheduled delivery.',
      'Actionable InsightsClear metrics and recommendations.',
      'Multi-RecipientShare with team, clients or stakeholders.',
      'Professional & BrandedCustom branding and templates.',
    ]);
    expect(screen.getAllByRole('listitem').filter((li) => li.closest('.so-mkt-why__list')).map((li) => li.textContent)).toEqual([
      'Get a complete view of your SEO progress.',
      'Save time with fully automated reporting.',
      'Easy to share with teams, clients and leadership.',
      'Professional, branded reports (PDF/HTML).',
      'Track long-term growth and ROI.',
    ]);
  });

  it('labels the dashboard and sample report as illustrative', () => {
    renderPage();
    expect(screen.getByRole('figure', { name: /Illustrative SpocOrbit SEO Report/ })).toBeInTheDocument();
    const sample = screen.getByRole('figure', { name: /Illustrative sample monthly report \(Oct 1 – Oct 31, 2026\)/ });
    ['SEO Performance Report', '/100', '3.4K', '+320%', 'Organic Traffic Trend', 'May', 'Oct']
      .forEach((t) => expect(within(sample).getByText(t)).toBeInTheDocument());
    expect(within(sample).getAllByText('1.2M')).toHaveLength(2); // Organic Traffic tile + chart axis
  });

  it('wires CTAs and shared navigation to existing routes', () => {
    renderPage();
    const trials = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trials).toHaveLength(3); // header, hero, final CTA
    trials.forEach((a) => expect(a).toHaveAttribute('href', '/register'));
    expect(screen.getByRole('link', { name: /Schedule a Report Demo/ })).toHaveAttribute('href', '/contact');
    const primary = screen.getByRole('navigation', { name: 'Primary' });
    expect(within(primary).getByRole('button', { name: /Features/ })).toHaveClass('is-active');
    expect(within(primary).getByRole('link', { name: 'SEO Reporting', hidden: true })).toHaveAttribute('href', '/features/seo-reporting');
    expect(within(screen.getByRole('navigation', { name: 'Product' })).getByRole('link', { name: 'SEO Reporting' }))
      .toHaveAttribute('href', '/features/seo-reporting');
  });
});
