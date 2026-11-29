import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, useLocation } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../features/auth/authSlice';
import uiReducer from '../features/ui/uiSlice';
import { AppRoutes } from './AppRoutes';

// FE-MNT-001: AppRoutes is wrapped in MaintenanceGate, which reads the status endpoint on load.
vi.mock('../api/systemApi', () => ({
  getSystemStatus: vi.fn().mockResolvedValue({ maintenance: { active: false }, serverTimeUtc: '' }),
  subscribeToMaintenanceNotification: vi.fn(),
}));

function CurrentPath() {
  return <output data-testid="path">{useLocation().pathname}</output>;
}

function renderAt(path: string) {
  const store = configureStore({ reducer: { auth: authReducer, ui: uiReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <AppRoutes />
        <CurrentPath />
      </MemoryRouter>
    </Provider>,
  );
}

const notFoundHeading = () => screen.queryByRole('heading', { level: 1, name: 'Page Not Found' });

// FE-404-001
describe('NotFoundPage (application-wide fallback)', () => {
  it.each(['/does-not-exist', '/off-page-seo/nope'])('renders the branded 404 inside the public layout for %s and keeps the URL', (path) => {
    renderAt(path);
    expect(notFoundHeading()).toBeInTheDocument();
    expect(screen.getByText('Oops! The page you’re looking for doesn’t exist or has been moved.')).toBeInTheDocument();
    expect(screen.getByRole('banner')).toBeInTheDocument();
    expect(screen.getByRole('contentinfo')).toBeInTheDocument();
    expect(screen.getByTestId('path')).toHaveTextContent(path);
    expect(document.head.querySelector('meta[name="robots"][content="noindex"]')).not.toBeNull();
  });

  it('links every card and action to its existing destination', () => {
    renderAt('/does-not-exist');
    const href = (name: RegExp) => screen.getByRole('link', { name }).getAttribute('href');
    expect(href(/^Home Go to the homepage/)).toBe('/');
    expect(href(/^Features Explore our powerful features/)).toBe('/features');
    expect(href(/^Help Center Find guides/)).toBe('/help');
    expect(href(/^Contact Us Still need help/)).toBe('/contact');
    expect(href(/^Go to Home$/)).toBe('/');
    expect(href(/^Search the Site$/)).toBe('/sitemap#so-sitemap-search-input');
    expect(screen.getByRole('heading', { level: 2, name: 'Explore SpocOrbit' })).toBeInTheDocument();
    const trial = screen.getAllByRole('link', { name: /Start Free Trial/ }).map((a) => a.getAttribute('href'));
    expect(trial.every((h) => h === '/register')).toBe(true);
  });

  it('does not replace a valid route', () => {
    renderAt('/login');
    expect(notFoundHeading()).not.toBeInTheDocument();
  });
});
