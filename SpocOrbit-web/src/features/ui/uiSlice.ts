import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import { getSystemStatus } from '../../api/systemApi';
import { toErrorMessage } from '../../api/client';
import type { MaintenanceInfo, SystemStatus } from '../../types';

/** FE-MNT-001: the latest known maintenance state, shared by MaintenanceGate and MaintenancePage. */
interface MaintenanceState {
  info: MaintenanceInfo | null;
  status: 'idle' | 'loading' | 'ready' | 'error';
  error: string | null;
}

interface UiState {
  /** Whether the mobile navigation drawer is open. Ignored on desktop (sidebar is always shown). */
  sidebarOpen: boolean;
  maintenance: MaintenanceState;
}

const initialState: UiState = {
  sidebarOpen: false,
  maintenance: { info: null, status: 'idle', error: null },
};

/**
 * FE-MNT-001: reads the backend status endpoint. `condition` makes it single-flight app-wide, so repeated clicks
 * or a boot check racing a 503 never overlap.
 */
export const checkSystemStatus = createAsyncThunk<SystemStatus, void, { rejectValue: string; state: { ui: UiState } }>(
  'ui/checkSystemStatus',
  async (_, { rejectWithValue }) => {
    try {
      return await getSystemStatus();
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
  { condition: (_, { getState }) => getState().ui.maintenance.status !== 'loading' },
);

const uiSlice = createSlice({
  name: 'ui',
  initialState,
  reducers: {
    toggleSidebar(state) {
      state.sidebarOpen = !state.sidebarOpen;
    },
    openSidebar(state) {
      state.sidebarOpen = true;
    },
    closeSidebar(state) {
      state.sidebarOpen = false;
    },
    /** FE-MNT-001: an API call came back 503 SYSTEM.MAINTENANCE; schedule details follow from checkSystemStatus. */
    maintenanceDetected(state) {
      state.maintenance.info = { ...(state.maintenance.info ?? {}), active: true };
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(checkSystemStatus.pending, (state) => {
        state.maintenance.status = 'loading';
        state.maintenance.error = null;
      })
      .addCase(checkSystemStatus.fulfilled, (state, action) => {
        state.maintenance.status = 'ready';
        state.maintenance.info = action.payload.maintenance;
      })
      .addCase(checkSystemStatus.rejected, (state, action) => {
        // Keep the last known state: a network failure is not proof that maintenance started or ended.
        state.maintenance.status = 'error';
        state.maintenance.error = action.payload ?? 'Something went wrong. Please try again.';
      });
  },
});

export const { toggleSidebar, openSidebar, closeSidebar, maintenanceDetected } = uiSlice.actions;
export default uiSlice.reducer;
