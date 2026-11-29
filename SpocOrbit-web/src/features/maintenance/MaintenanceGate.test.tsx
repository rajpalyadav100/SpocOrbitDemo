import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import uiReducer from '../ui/uiSlice';
import { MaintenanceGate } from './MaintenanceGate';

vi.mock('../../api/systemApi', () => ({
  getSystemStatus: vi.fn(),
  subscribeToMaintenanceNotification: vi.fn(),
}));

import { getSystemStatus } from '../../api/systemApi';

function MaintenanceStub() {
  const { search } = useLocation();
  return <p>Maintenance stub {search}</p>;
}

function renderAt(entry: string) {
  const store = configureStore({ reducer: { ui: uiReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[entry]}>
        <MaintenanceGate>
          <Routes>
            <Route path="/maintenance" element={<MaintenanceStub />} />
            <Route path="/dashboard" element={<p>Dashboard stub</p>} />
            <Route path="/terms" element={<p>Terms stub</p>} />
          </Routes>
        </MaintenanceGate>
      </MemoryRouter>
    </Provider>,
  );
}

const status = (active: boolean) => ({ maintenance: { active }, serverTimeUtc: '2026-11-23T16:00:00Z' });

// FE-MNT-001
describe('MaintenanceGate', () => {
  beforeEach(() => vi.mocked(getSystemStatus).mockReset());

  it('sends protected routes to the maintenance page while maintenance is active', async () => {
    vi.mocked(getSystemStatus).mockResolvedValue(status(true));
    renderAt('/dashboard');
    expect(await screen.findByText('Maintenance stub ?from=%2Fdashboard')).toBeInTheDocument();
  });

  it('keeps permitted public routes reachable while maintenance is active', async () => {
    vi.mocked(getSystemStatus).mockResolvedValue(status(true));
    renderAt('/terms');
    await waitFor(() => expect(getSystemStatus).toHaveBeenCalledTimes(1));
    expect(await screen.findByText('Terms stub')).toBeInTheDocument();
  });

  it('leaves routing untouched when maintenance is off', async () => {
    vi.mocked(getSystemStatus).mockResolvedValue(status(false));
    renderAt('/dashboard');
    await waitFor(() => expect(getSystemStatus).toHaveBeenCalledTimes(1));
    expect(screen.getByText('Dashboard stub')).toBeInTheDocument();
  });
});
