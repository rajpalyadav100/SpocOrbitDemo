import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import { listPlans, currentPlan as currentPlanApi, getUsage } from '../../api/plansApi';
import { getOnPageUsage } from '../../api/onpageUsageApi';
import { toErrorMessage } from '../../api/client';
import type { Plan, CurrentPlan, UsageSnapshot, OnPageUsageSnapshot } from '../../types/billing';

type Status = 'idle' | 'loading' | 'ready' | 'error';

export interface BillingState {
  plans: Plan[];
  current: CurrentPlan | null;
  usage: UsageSnapshot | null;
  /** GAP-14: On-Page usage (period and reset date per feature). Null until loaded or when the request failed. */
  onPageUsage: OnPageUsageSnapshot | null;
  status: Status;
  error: string | null;
  /** BILL-XXX-FE: refresh failures for the subscription and usage (previously silent); stale data stays visible. */
  currentError: string | null;
  usageError: string | null;
  /** PLAN-FREE-001: load state of `current`, so plan-gated screens fetch the subscription once. */
  currentStatus: Status;
}

const initialState: BillingState = {
  plans: [], current: null, usage: null, onPageUsage: null, status: 'idle', error: null, currentError: null, usageError: null, currentStatus: 'idle',
};

export const fetchPlans = createAsyncThunk<Plan[], void, { rejectValue: string }>(
  'billing/fetchPlans',
  async (_, { rejectWithValue }) => {
    try {
      return await listPlans();
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const fetchCurrentPlan = createAsyncThunk<CurrentPlan, void, { rejectValue: string }>(
  'billing/fetchCurrent',
  async (_, { rejectWithValue }) => {
    try {
      return await currentPlanApi();
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const fetchUsage = createAsyncThunk<UsageSnapshot, void, { rejectValue: string }>(
  'billing/fetchUsage',
  async (_, { rejectWithValue }) => {
    try {
      return await getUsage();
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

/** GAP-14: On-Page usage. A failure keeps the On-Page rows in the general usage list instead of showing an error. */
export const fetchOnPageUsage = createAsyncThunk<OnPageUsageSnapshot, void, { rejectValue: string }>(
  'billing/fetchOnPageUsage',
  async (_, { rejectWithValue }) => {
    try {
      return await getOnPageUsage();
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

const billingSlice = createSlice({
  name: 'billing',
  initialState,
  reducers: {},
  extraReducers: (builder) => {
    builder
      .addCase(fetchPlans.pending, (state) => {
        state.status = 'loading';
        state.error = null;
      })
      .addCase(fetchPlans.fulfilled, (state, action) => {
        state.status = 'ready';
        state.plans = action.payload;
      })
      .addCase(fetchPlans.rejected, (state, action) => {
        state.status = 'error';
        state.error = action.payload ?? 'Could not load plans.';
      })
      .addCase(fetchCurrentPlan.pending, (state) => {
        state.currentError = null;
        state.currentStatus = 'loading';
      })
      .addCase(fetchCurrentPlan.fulfilled, (state, action) => {
        state.current = action.payload;
        state.currentStatus = 'ready';
      })
      .addCase(fetchCurrentPlan.rejected, (state, action) => {
        state.currentError = action.payload ?? 'Could not load your subscription.';
        state.currentStatus = 'error';
      })
      .addCase(fetchUsage.pending, (state) => {
        state.usageError = null;
      })
      .addCase(fetchUsage.fulfilled, (state, action) => {
        state.usage = action.payload;
      })
      .addCase(fetchUsage.rejected, (state, action) => {
        state.usageError = action.payload ?? 'Could not load usage.';
      })
      .addCase(fetchOnPageUsage.fulfilled, (state, action) => {
        state.onPageUsage = action.payload ?? null;
      })
      .addCase(fetchOnPageUsage.rejected, (state) => {
        state.onPageUsage = null;
      });
  },
});

export default billingSlice.reducer;
