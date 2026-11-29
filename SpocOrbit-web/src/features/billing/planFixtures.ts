import { configureStore } from '@reduxjs/toolkit';
import type { CurrentPlan } from '../../types/billing';
import billingReducer from './billingSlice';
import { PAID_FEATURE } from './usePlanFeature';

// PLAN-FREE-001: test fixtures for plan-gated screens.

export const freePlan = (features: Record<string, boolean> = { [PAID_FEATURE.ai]: false, [PAID_FEATURE.performance]: false, [PAID_FEATURE.email]: false }): CurrentPlan => ({
  organizationId: 'o1',
  status: 'Active',
  currentPeriodEnd: null,
  plan: {
    id: 'p0', code: 'Free', name: 'Free', monthlyPrice: 0, currency: 'USD', isActive: true,
    features: Object.entries(features).map(([featureCode, isEnabled]) => ({ featureCode, isEnabled, numericLimit: null })),
  },
});

/** Store with a loaded plan (status ready, so the hook does not fetch). */
export const planStore = (current: CurrentPlan) => {
  const store = configureStore({ reducer: { billing: billingReducer } });
  store.dispatch({ type: 'billing/fetchCurrent/fulfilled', payload: current });
  return store;
};
