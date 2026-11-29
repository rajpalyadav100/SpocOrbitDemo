import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../features/auth/authSlice';
import dashboardReducer from '../features/dashboard/dashboardSlice';
import uiReducer from '../features/ui/uiSlice';
import organizationReducer from '../features/organization/organizationSlice';
import billingReducer from '../features/billing/billingSlice';
import websitesReducer from '../features/websites/websitesSlice';

/**
 * The single, centralised Redux store. Every feature registers its slice reducer here,
 * so all shared application state lives in one predictable place.
 */
export const store = configureStore({
  reducer: {
    auth: authReducer,
    dashboard: dashboardReducer,
    ui: uiReducer,
    organization: organizationReducer,
    billing: billingReducer,
    websites: websitesReducer,
  },
});

export type RootState = ReturnType<typeof store.getState>;
export type AppDispatch = typeof store.dispatch;
