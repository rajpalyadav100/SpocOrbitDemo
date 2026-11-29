import { render, screen } from '@testing-library/react';
import { configureStore } from '@reduxjs/toolkit';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { axe } from 'vitest-axe';
import * as axeMatchers from 'vitest-axe/matchers';
import { describe, expect, it, vi } from 'vitest';
import authReducer from './authSlice';
import uiReducer from '../ui/uiSlice';
import { AppRoutes } from '../../routes/AppRoutes';
import { LEGACY_DISPLAY_NAME_PATTERN } from '../../compat/legacyBrand';

// FE-MNT-001: AppRoutes is wrapped in MaintenanceGate, which reads the status endpoint on load.
vi.mock('../../api/systemApi', () => ({
  getSystemStatus: vi.fn().mockResolvedValue({ maintenance: { active: false }, serverTimeUtc: '' }),
  subscribeToMaintenanceNotification: vi.fn(),
}));

expect.extend(axeMatchers);

function renderAt(path: string) {
  const store = configureStore({ reducer: { auth: authReducer, ui: uiReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[path]}>
        <AppRoutes />
      </MemoryRouter>
    </Provider>,
  );
}

describe('login screen branding (FE-REN-001)', () => {
  it('sets the title, shows SpocOrbit, and has no legacy name in the text', () => {
    const { container } = renderAt('/login');
    expect(document.title).toBe('Sign in · SpocOrbit');
    // FE-LOGIN-001: /login now renders inside the public header and footer, which both show the logo.
    expect(screen.getAllByRole('img', { name: 'SpocOrbit' }).length).toBeGreaterThan(0);
    expect(container.textContent ?? '').not.toMatch(LEGACY_DISPLAY_NAME_PATTERN);
  });

  it('uses the shared public header with Login highlighted (FE-LOGIN-001)', () => {
    renderAt('/login');
    expect(screen.getByRole('link', { name: 'Login' })).toHaveAttribute('aria-current', 'page');
    expect(screen.getByRole('heading', { level: 1, name: 'Welcome Back' })).toBeInTheDocument();
  });

  it('has no axe violations', async () => {
    const { container } = renderAt('/login');
    const results = await axe(container);
    // @ts-expect-error matcher is added by expect.extend above
    expect(results).toHaveNoViolations();
  });
});
