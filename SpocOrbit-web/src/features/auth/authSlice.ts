import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import {
  login as loginRequest,
  register as registerRequest,
  me as meRequest,
  logout as logoutRequest,
} from '../../api/authApi';
import { toErrorMessage, setActiveOrganization } from '../../api/client';
import type { AuthUser, RegisterRequest } from '../../types';
import { loginErrorMessage } from './loginErrors';
import { registerErrorMessage } from './registerErrors';

type Status = 'checking' | 'idle' | 'loading' | 'authenticated' | 'error';

interface AuthState {
  user: AuthUser | null;
  status: Status;
  error: string | null;
}

const initialState: AuthState = {
  user: null,
  status: 'checking', // until the initial /me bootstrap resolves
  error: null,
};

/** On app load, ask the API who we are (cookie-based). Clears state if unauthenticated. */
export const bootstrap = createAsyncThunk<AuthUser | null>('auth/bootstrap', async () => {
  try {
    return await meRequest();
  } catch {
    return null;
  }
});

export const login = createAsyncThunk<AuthUser, { email: string; password: string }, { rejectValue: string }>(
  'auth/login',
  async ({ email, password }, { rejectWithValue }) => {
    try {
      return await loginRequest(email, password);
    } catch (err) {
      // FE-LOGIN-001: friendly, status-based messages; never raw server or axios text.
      return rejectWithValue(loginErrorMessage(err));
    }
  },
);

export const register = createAsyncThunk<AuthUser, RegisterRequest, { rejectValue: string }>(
  'auth/register',
  async (request, { rejectWithValue }) => {
    try {
      return await registerRequest(request); // API auto-signs-in via cookies
    } catch (err) {
      // FE-REG-001: friendly, status-based messages (409 duplicate email, validation, 429, network).
      return rejectWithValue(registerErrorMessage(err));
    }
  },
);

/** AUTH-002: re-reads the current user (e.g. after email verification). Unlike bootstrap, a failure leaves the session alone. */
export const refreshCurrentUser = createAsyncThunk<AuthUser, void, { rejectValue: string }>(
  'auth/refreshCurrentUser',
  async (_, { rejectWithValue }) => {
    try {
      return await meRequest();
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

// UTH-001: forgot/reset password moved to page-local calls (ForgotPasswordPage, ResetPasswordPage)
// so the pages can tell expired, invalid, rate-limited and network failures apart.

export const logout = createAsyncThunk<void>('auth/logout', async () => {
  try {
    await logoutRequest();
  } catch {
    /* clear locally regardless */
  }
});

const authSlice = createSlice({
  name: 'auth',
  initialState,
  reducers: {
    clearSession(state) {
      state.user = null;
      state.status = 'idle';
      state.error = null;
    },
  },
  extraReducers: (builder) => {
    const authed = (state: AuthState, user: AuthUser) => {
      state.user = user;
      state.status = 'authenticated';
      state.error = null;
      setActiveOrganization(user.organizationId); // keep the API client's org context in sync
    };
    builder
      .addCase(bootstrap.fulfilled, (state, action) => {
        if (action.payload) authed(state, action.payload);
        else {
          state.user = null;
          state.status = 'idle';
        }
      })
      .addCase(bootstrap.rejected, (state) => {
        state.user = null;
        state.status = 'idle';
      })
      .addCase(login.pending, (state) => {
        state.status = 'loading';
        state.error = null;
      })
      .addCase(login.fulfilled, (state, action) => authed(state, action.payload))
      .addCase(login.rejected, (state, action) => {
        state.status = 'error';
        state.error = action.payload ?? 'Sign in failed.';
      })
      .addCase(register.fulfilled, (state, action) => authed(state, action.payload))
      .addCase(refreshCurrentUser.fulfilled, (state, action) => authed(state, action.payload))
      // FE-LOGIN-001: clear locally as soon as sign-out starts, so /login (which redirects signed-in users) is reachable right away.
      .addCase(logout.pending, (state) => {
        state.user = null;
        state.status = 'idle';
        state.error = null;
      })
      .addCase(logout.fulfilled, (state) => {
        state.user = null;
        state.status = 'idle';
        state.error = null;
      });
  },
});

export const { clearSession } = authSlice.actions;
export default authSlice.reducer;
