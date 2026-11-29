import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { HelpCenterPage } from './HelpCenterPage';

function renderPage(entry = '/help') {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[entry]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/help" element={<HelpCenterPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const page = () => within(document.querySelector('.so-help') as HTMLElement);
const resultTitles = () =>
  within(screen.getByRole('region', { name: /Results for|Getting Started|Integrations/ })).queryAllByRole('heading', { level: 3 }).map((h) => h.textContent);

// FE-HELP-001
describe('HelpCenterPage', () => {
  it('renders the approved sections in order with their existing destinations', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('How Can We Help You?');
    expect(page().getAllByRole('heading', { level: 2 }).map((h) => h.textContent)).toEqual([
      'Browse by Category',
      'Featured Guides',
      'Need More Help?',
      'Still Have Questions?',
    ]);

    const quick = within(screen.getByRole('region', { name: 'Quick access' })).getAllByRole('link');
    expect(quick.map((l) => [l.querySelector('h3')?.textContent, l.getAttribute('href')])).toEqual([
      ['Getting Started', '/help?topic=getting-started'],
      ['User Guides', '/help?type=guide'],
      ['Video Tutorials', '/help?type=video'],
      ['Contact Support', '/contact'],
    ]);

    const categories = within(screen.getByRole('region', { name: 'Browse by Category' })).getAllByRole('link');
    expect(categories.map((l) => l.querySelector('h3')?.textContent)).toEqual([
      'Account & Setup', 'On-Page SEO', 'Off-Page SEO', 'AI Growth Manager',
      'SEO Reporting', 'Integrations', 'Team & Collaboration', 'Billing & Plans',
    ]);
    expect(categories[5]).toHaveAttribute('href', '/help?category=integrations');
    expect(categories[5]).toHaveTextContent('2 Articles'); // computed from the content, not the reference value

    const guides = within(screen.getByRole('region', { name: 'Featured Guides' })).getAllByRole('link');
    expect(guides.map((l) => l.getAttribute('href'))).toEqual([
      '/help/articles/quick-start-set-up-spocorbit-in-5-minutes',
      '/help/articles/how-to-run-a-complete-website-audit',
      '/help/articles/connect-google-search-console-and-analytics',
    ]);

    expect(screen.getByRole('link', { name: 'Chat with our support team' })).toHaveAttribute('href', '/contact');
    expect(screen.getByRole('link', { name: 'Contact Support' })).toHaveAttribute('href', '/contact');
    // No approved booking URL is configured: demo actions are disabled, never a guessed link.
    expect(screen.getByRole('button', { name: 'Request a demo' })).toBeDisabled();
    expect(screen.getByRole('button', { name: /Book a Demo/ })).toBeDisabled();

    expect(within(screen.getByRole('region', { name: 'Help Center statistics' })).getAllByRole('listitem')).toHaveLength(4);
    expect(page().queryByRole('status')).not.toBeInTheDocument();
  });

  it('searches with Enter and the Search button, shows the empty state and clears the search', () => {
    renderPage();
    const input = screen.getByRole('searchbox', { name: 'Search the Help Center' });

    fireEvent.change(input, { target: { value: 'ga4' } });
    fireEvent.submit(input.closest('form')!); // Enter
    expect(page().getByRole('status')).toHaveTextContent('1 article found');
    expect(resultTitles()).toEqual(['Connect Google Search Console & Analytics']);

    fireEvent.change(input, { target: { value: 'no-such-help-topic' } });
    fireEvent.click(screen.getByRole('button', { name: 'Search' }));
    expect(page().getByRole('status')).toHaveTextContent('0 articles found');
    expect(screen.getByText('No help articles found')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Clear search' }));
    expect(page().queryByRole('status')).not.toBeInTheDocument();
    expect(input).toHaveValue('');
  });

  it('filters by a popular topic chip', () => {
    renderPage();
    const chip = within(screen.getByRole('navigation', { name: 'Popular topics' })).getByRole('link', { name: 'Integrations' });
    expect(chip).toHaveAttribute('href', '/help?category=integrations');

    fireEvent.click(chip);
    expect(resultTitles()).toEqual(['Connect Google Search Console & Analytics', 'Connect WordPress and Shopify']);
  });
});
