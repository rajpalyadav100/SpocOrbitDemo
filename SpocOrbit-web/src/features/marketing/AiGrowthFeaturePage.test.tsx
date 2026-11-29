import { describe, expect, it } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { AiGrowthFeaturePage } from './AiGrowthFeaturePage';

function renderPage(signedIn = false) {
  const store = configureStore({
    reducer: { auth: authReducer },
    ...(signedIn ? { preloadedState: { auth: { user: null, status: 'authenticated' as const, error: null } } } : {}),
  });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={['/features/ai-growth-manager']}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/features/ai-growth-manager" element={<AiGrowthFeaturePage />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

// FE-MKT-003
describe('AiGrowthFeaturePage', () => {
  it('renders every section of the reference in order', () => {
    renderPage();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Grow Your Website Faster with an AI-Powered SEO Assistant');
    const h2 = screen.getAllByRole('heading', { level: 2 }).map((h) => h.textContent);
    expect(h2.slice(0, 5)).toEqual([
      'Powerful AI Capabilities for SEO Growth',
      'Why Use the AI Growth Manager?',
      'How It Works',
      'Use Cases',
      'Ready to Grow with AI?',
    ]);
    const h3 = screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent);
    expect(h3).toEqual([
      'AI SEO Recommendations', 'AI Content Ideas', 'Keyword Opportunities', 'Growth Workflows',
      'Content Optimization', 'Competitor Insights', 'Task & Plan Automation', 'Growth Reports',
      'Step 1: Analyze', 'Step 2: Plan', 'Step 3: Grow',
      'Businesses', 'Agencies', 'Marketers', 'Startups',
    ]);
    // Illustrative assistant preview, in the reference order.
    ['GPT Powered', 'How can I help grow your website today?', 'Ask anything about SEO, content or growth...']
      .forEach((t) => expect(screen.getByText(t)).toBeInTheDocument());
    const actions = ['Analyze my website', 'Find keyword ideas', 'Create content plan', 'Suggest growth tasks'];
    const shown = screen.getAllByText((_, el) => el?.classList.contains('so-mkt-ai-chat__action') ?? false).map((el) => el.textContent?.trim());
    expect(shown).toEqual(actions);
    expect(screen.getAllByRole('listitem').filter((li) => li.closest('.so-mkt-why__list'))).toHaveLength(5);
  });

  it('keeps the assistant preview visual only', () => {
    renderPage();
    const preview = screen.getByRole('figure', { name: /Illustrative AI Growth Manager assistant/ });
    expect(within(preview).queryByRole('textbox', { hidden: true })).not.toBeInTheDocument();
    expect(within(preview).queryByRole('button', { hidden: true })).not.toBeInTheDocument();
  });

  it('highlights Features, shows the breadcrumb and wires navigation and CTAs when signed out', () => {
    renderPage();
    const primary = screen.getByRole('navigation', { name: 'Primary' });
    expect(within(primary).getByRole('button', { name: /Features/ })).toHaveClass('is-active');
    expect(within(primary).getByRole('link', { name: 'AI Growth Manager', hidden: true }))
      .toHaveAttribute('href', '/features/ai-growth-manager');
    const crumbs = screen.getByRole('navigation', { name: 'Breadcrumb' });
    expect(within(crumbs).getByRole('link', { name: 'Features' })).toHaveAttribute('href', '/features');
    expect(within(crumbs).getByText('AI Growth Manager')).toHaveAttribute('aria-current', 'page');
    const trials = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trials).toHaveLength(3); // header, hero, final CTA
    trials.forEach((a) => expect(a).toHaveAttribute('href', '/register'));
    expect(screen.getByRole('link', { name: /Watch Demo/ })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Login' })).toHaveAttribute('href', '/login');
    expect(within(screen.getByRole('navigation', { name: 'Product' })).getByRole('link', { name: 'AI Growth Manager' }))
      .toHaveAttribute('href', '/features/ai-growth-manager');
  });

  it('sends Start Free Trial to the app when signed in', () => {
    renderPage(true);
    screen.getAllByRole('link', { name: /Start Free Trial/ }).forEach((a) => expect(a).toHaveAttribute('href', '/dashboard'));
  });
});
