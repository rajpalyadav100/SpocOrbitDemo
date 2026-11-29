import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { SitemapPage } from './SitemapPage';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/sitemap']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/sitemap" element={<SitemapPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const cardTitles = () => screen.queryAllByRole('heading', { level: 3 }).map((h) => h.textContent);
const cardLinks = (title: string) =>
  within(screen.getByRole('list', { name: title })).queryAllByRole('link').map((a) => [a.textContent, a.getAttribute('href')]);
const input = () => screen.getByRole('searchbox', { name: 'Search the sitemap' });
const search = (q: string) => fireEvent.change(input(), { target: { value: q } });
/** Enter in the field submits the search form. */
const pressEnter = () => fireEvent.submit(screen.getByRole('search', { name: 'Search the sitemap' }));

// FE-SITEMAP-001
describe('SitemapPage', () => {
  it('renders six category cards in order with their existing routes', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Sitemap');
    expect(cardTitles()).toEqual(['Main Pages', 'Product & Features', 'Resources', 'Account', 'Legal', 'Other']);
    expect(cardLinks('Main Pages')).toEqual([
      ['Home', '/'], ['Features', '/features'], ['Pricing', '/pricing'], ['About Us', '/about'], ['Contact Us', '/contact'],
    ]);
    expect(cardLinks('Product & Features')).toEqual([
      ['On-Page SEO', '/features/on-page-seo'], ['Off-Page SEO', '/features/off-page-seo'],
      ['AI Growth Manager', '/features/ai-growth-manager'], ['SEO Reporting', '/features/seo-reporting'], ['Integrations', '/integrations'],
    ]);
    expect(cardLinks('Resources')).toEqual([['Blog', '/blog'], ['Case Studies', '/case-studies'], ['Help Center', '/help'], ['FAQs', '/faqs']]);
    expect(within(screen.getByRole('list', { name: 'Resources' })).getByText('Documentation')).toBeInTheDocument();
    expect(cardLinks('Account')).toEqual([['Login', '/login'], ['Sign Up / Start Free Trial', '/register']]);
    // No booking URL configured in tests: Book a Demo is the disabled approved-booking action, not a guessed link.
    expect(within(screen.getByRole('list', { name: 'Account' })).getByRole('button', { name: 'Book a Demo' })).toBeDisabled();
    expect(cardLinks('Legal')).toEqual([
      ['Privacy Policy', '/privacy-policy'], ['Terms & Conditions', '/terms'], ['Cookie Policy', '/cookie-policy'], ['Refund Policy', '/refund-policy'],
    ]);
    expect(cardLinks('Other')).toEqual([['Security & Trust', '/security'], ['Sitemap', '/sitemap'], ['404 – Page Not Found', '/404']]);
  });

  it('searches partially and case-insensitively on Enter and on the Search button', () => {
    renderPage();

    search('pricing');
    pressEnter();
    expect(cardTitles()).toEqual(['Main Pages']);
    expect(cardLinks('Main Pages')).toEqual([['Pricing', '/pricing']]);

    search('sEo');
    fireEvent.click(screen.getByRole('button', { name: 'Search' }));
    expect(cardLinks('Product & Features').map(([name]) => name)).toEqual(['On-Page SEO', 'Off-Page SEO', 'SEO Reporting']);
    expect(screen.getByRole('status')).toHaveTextContent('3 pages found for “sEo”');
  });

  it('shows the no-results state and Clear search restores all six cards', () => {
    renderPage();

    search('zzz-unknown');
    pressEnter();
    expect(screen.getByText('No matching pages found')).toBeInTheDocument();
    expect(cardTitles()).toEqual([]);

    fireEvent.click(screen.getByRole('button', { name: 'Clear search' }));
    expect(cardTitles()).toHaveLength(6);
    expect(input()).toHaveValue('');
  });

  it('connects Quick Links, Can’t Find and the final CTA, and highlights Sitemap in the footer', () => {
    renderPage();

    const quick = screen.getByRole('region', { name: 'Quick Links' });
    expect(within(quick).getByRole('link', { name: 'Start Free Trial' })).toHaveAttribute('href', '/register');
    expect(within(quick).getByRole('button', { name: 'Book a Demo' })).toBeDisabled();
    expect(within(quick).getByRole('link', { name: 'Contact Support' })).toHaveAttribute('href', '/contact');
    expect(within(quick).getByRole('link', { name: 'FAQs' })).toHaveAttribute('href', '/faqs');

    const cantFind = screen.getByRole('region', { name: 'Can’t Find a Page?' });
    expect(within(cantFind).getByRole('link', { name: 'Visit Help Center' })).toHaveAttribute('href', '/help');
    expect(within(cantFind).getByRole('link', { name: 'Contact Us' })).toHaveAttribute('href', '/contact');

    const cta = screen.getByRole('region', { name: 'Ready to Grow with SpocOrbit?' });
    expect(within(cta).getByRole('link', { name: 'Start Free Trial' })).toHaveAttribute('href', '/register');

    const footerSitemap = within(screen.getByRole('navigation', { name: 'Legal' })).getByRole('link', { name: 'Sitemap' });
    expect(footerSitemap).toHaveAttribute('aria-current', 'page');
    expect(footerSitemap).toHaveClass('is-active');
  });
});
