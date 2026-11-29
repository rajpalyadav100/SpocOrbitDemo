import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../auth/authSlice';
import { PublicLayout } from '../../components/PublicLayout';
import { CaseStudiesPage } from './CaseStudiesPage';
import { CaseStudyDetailPlaceholder } from './CaseStudyDetailPlaceholder';
import { CASE_STUDIES } from './caseStudyContent';

function renderAt(path: string) {
  const store = configureStore({ reducer: { auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route element={<PublicLayout />}>
            <Route path="/case-studies" element={<CaseStudiesPage />} />
            <Route path="/case-studies/:slug" element={<CaseStudyDetailPlaceholder />} />
          </Route>
        </Routes>
      </MemoryRouter>
    </Provider>,
  );
}

const FILTER_ORDER = ['All Case Studies', 'SaaS', 'Education', 'Healthcare', 'eCommerce', 'Agency'];
const filters = () => within(screen.getByRole('group', { name: 'Filter case studies by industry' })).getAllByRole('button');
const gridTitles = () => within(screen.getByRole('region', { name: 'More Success Stories' })).queryAllByRole('heading', { level: 3 }).map((h) => h.textContent);

// FE-CASE-001
describe('CaseStudiesPage', () => {
  it('renders the approved sections with Resources highlighted, the featured study and the three cards linked to their detail routes', () => {
    renderAt('/case-studies');

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Real Results with SpocOrbit');
    expect(within(screen.getByRole('navigation', { name: 'Primary' })).getByRole('button', { name: /Resources/ })).toHaveClass('is-active');

    const stats = within(screen.getByRole('region', { name: 'Success statistics' }));
    ['50+', '20+', '3.2x', '96%'].forEach((v) => expect(stats.getByText(v)).toBeInTheDocument());

    const featured = within(screen.getByRole('region', { name: 'Featured Case Study' }));
    expect(featured.getByRole('heading', { level: 3 })).toHaveTextContent('How SkillUpWork Grew Organic Traffic by 320% in 3 Months');
    expect(featured.getByRole('list', { name: 'SkillUpWork results' })).toHaveTextContent('+320% Organic Traffic+185% Keyword Rankings+4.8x Lead Conversions');
    expect(featured.getByRole('link', { name: /Read Full Case Study/ })).toHaveAttribute('href', '/case-studies/skillupwork-organic-traffic-growth');

    expect(filters().map((b) => b.textContent)).toEqual(FILTER_ORDER);
    expect(filters()[0]).toHaveAttribute('aria-pressed', 'true');
    expect(gridTitles()).toEqual(CASE_STUDIES.map((c) => c.title));
    CASE_STUDIES.forEach((c) => expect(screen.getByRole('link', { name: c.title })).toHaveAttribute('href', `/case-studies/${c.slug}`));

    expect(screen.getByRole('heading', { name: 'Become Our Next Success Story' })).toBeInTheDocument();
    expect(within(screen.getByRole('navigation', { name: 'Resources' })).getByRole('link', { name: 'Case Studies' })).toHaveAttribute('href', '/case-studies');
  });

  it('connects the trial CTAs to registration and Watch Success Stories to the stories section', () => {
    renderAt('/case-studies');

    const trialLinks = screen.getAllByRole('link', { name: /Start Free Trial/ });
    expect(trialLinks.length).toBe(3); // header, hero, final CTA
    trialLinks.forEach((a) => expect(a).toHaveAttribute('href', '/register'));

    expect(screen.getByRole('link', { name: /Watch Success Stories/ })).toHaveAttribute('href', '#more-success-stories');
    expect(document.getElementById('more-success-stories')).toContainElement(screen.getByRole('heading', { name: 'More Success Stories' }));
  });

  it('filters the cards by category and shows an empty state when nothing matches', () => {
    renderAt('/case-studies');

    fireEvent.click(screen.getByRole('button', { name: 'Healthcare' }));
    expect(screen.getByRole('button', { name: 'Healthcare' })).toHaveAttribute('aria-pressed', 'true');
    expect(gridTitles()).toEqual(['How CareNexus Increased Appointments by 210%']);
    expect(screen.getByRole('status')).toHaveTextContent('Showing 1 case study');

    fireEvent.click(screen.getByRole('button', { name: 'SaaS' }));
    expect(screen.getByText('No case studies in this category yet')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Show all case studies' }));
    expect(gridTitles()).toHaveLength(3);
    // The featured study is not affected by the filters.
    expect(screen.getByRole('link', { name: /Read Full Case Study/ })).toBeInTheDocument();
  });

  it('opens a case study detail route with its title', () => {
    renderAt('/case-studies/carenexus-appointments-growth');
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('How CareNexus Increased Appointments by 210%');
  });
});
