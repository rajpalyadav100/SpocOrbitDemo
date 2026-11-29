import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { BlogPage } from './BlogPage';

function renderPage() {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/blog']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/blog" element={<BlogPage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const CATEGORY_ORDER = ['All Posts', 'SEO Basics', 'On-Page SEO', 'Off-Page SEO', 'AI & Automation', 'Case Studies', 'Product Updates'];
const articleTitles = () => screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent);

// FE-BLOG-001
describe('BlogPage', () => {
  it('renders the approved sections with Resources highlighted and every article linked to its detail route', () => {
    renderPage();

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Insights, Guides & Updates for SEO Growth');
    expect(within(screen.getByRole('navigation', { name: 'Primary' })).getByRole('button', { name: /Resources/ })).toHaveClass('is-active');

    const pills = within(screen.getByRole('navigation', { name: 'Blog categories' })).getAllByRole('button');
    expect(pills.map((b) => b.textContent)).toEqual(CATEGORY_ORDER);
    expect(pills[0]).toHaveAttribute('aria-pressed', 'true');

    expect(articleTitles()).toEqual([
      'A Complete Guide to On-Page SEO in 2026',
      "What is SEO? A Beginner's Guide for 2026",
      'Backlink Strategies That Still Work in 2026',
      'On-Page SEO Checklist: 20 Key Items to Follow',
      'How to Use AI for SEO Content and Growth',
      'How a Service Business Increased Traffic by 320% with SpocOrbit',
      'SpocOrbit Product Update: New Reports, Alerts and AI Suggestions',
    ]);
    expect(screen.getByRole('link', { name: 'A Complete Guide to On-Page SEO in 2026' })).toHaveAttribute('href', '/blog/complete-guide-to-on-page-seo-2026');
    expect(screen.getByText('New').closest('article')).toHaveTextContent('Product Updates');

    expect(within(screen.getByRole('region', { name: 'Categories' })).getByRole('button', { name: 'On-Page SEO (2)' })).toBeInTheDocument();
    const popular = within(screen.getByRole('region', { name: 'Popular Posts' })).getAllByRole('link');
    expect(popular).toHaveLength(3);
    expect(popular[0]).toHaveAttribute('href', '/blog/proven-ways-to-build-high-quality-backlinks');

    const pager = within(screen.getByRole('navigation', { name: 'Blog pagination' }));
    expect(pager.getByRole('button', { name: 'Previous page' })).toBeDisabled();
    expect(pager.getByRole('button', { name: 'Next page' })).toBeDisabled();
    expect(pager.getByRole('button', { name: 'Page 1' })).toHaveAttribute('aria-current', 'page');

    expect(within(screen.getByRole('region', { name: 'Stay Ahead with SEO Insights' })).getByRole('link', { name: /Start Free Trial/ }))
      .toHaveAttribute('href', '/register');
    expect(screen.getByRole('contentinfo')).toBeInTheDocument();
  });

  it('filters by category and keeps the pills and the sidebar in sync', () => {
    renderPage();

    fireEvent.click(within(screen.getByRole('navigation', { name: 'Blog categories' })).getByRole('button', { name: 'Case Studies' }));

    expect(articleTitles()).toEqual(['How a Service Business Increased Traffic by 320% with SpocOrbit']);
    expect(within(screen.getByRole('region', { name: 'Categories' })).getByRole('button', { name: 'Case Studies (1)' }))
      .toHaveAttribute('aria-pressed', 'true');
  });

  it('searches on submit and shows the empty state when nothing matches', () => {
    renderPage();
    const search = screen.getByRole('search');
    const input = within(search).getByRole('searchbox', { name: 'Search articles' });

    fireEvent.change(input, { target: { value: 'backlink' } });
    fireEvent.submit(search);
    expect(articleTitles()).toEqual(['Backlink Strategies That Still Work in 2026']);

    fireEvent.change(input, { target: { value: 'quantum' } });
    fireEvent.submit(search);
    expect(screen.getByText('No articles found')).toBeInTheDocument();
    expect(screen.queryByRole('navigation', { name: 'Blog pagination' })).not.toBeInTheDocument();
  });
});
