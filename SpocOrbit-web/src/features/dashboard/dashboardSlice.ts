import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import { ping, type PingResponse } from '../../api/pingApi';
import { toErrorMessage } from '../../api/client';

type Status = 'idle' | 'loading' | 'ok' | 'error';

interface DashboardState {
  apiStatus: Status;
  apiMessage: string | null;
  serverTimeUtc: string | null;
}

const initialState: DashboardState = {
  apiStatus: 'idle',
  apiMessage: null,
  serverTimeUtc: null,
};

/** Checks the web app can reach the API. Real dashboard metrics arrive with DG-PROB-001. */
export const checkApi = createAsyncThunk<PingResponse, string | undefined, { rejectValue: string }>(
  'dashboard/checkApi',
  async (name, { rejectWithValue }) => {
    try {
      return await ping(name);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

const dashboardSlice = createSlice({
  name: 'dashboard',
  initialState,
  reducers: {},
  extraReducers: (builder) => {
    builder
      .addCase(checkApi.pending, (state) => {
        state.apiStatus = 'loading';
      })
      .addCase(checkApi.fulfilled, (state, action) => {
        state.apiStatus = 'ok';
        state.apiMessage = action.payload.message;
        state.serverTimeUtc = action.payload.serverTimeUtc;
      })
      .addCase(checkApi.rejected, (state, action) => {
        state.apiStatus = 'error';
        state.apiMessage = action.payload ?? 'API unreachable';
      });
  },
});

export default dashboardSlice.reducer;
