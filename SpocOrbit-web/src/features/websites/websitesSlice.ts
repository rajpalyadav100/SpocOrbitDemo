import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import { listWebsites, createWebsite, updateWebsite, archiveWebsite, deleteWebsite } from '../../api/websitesApi';
import { toErrorMessage } from '../../api/client';
import type { Website } from '../../types/website';

type Status = 'idle' | 'loading' | 'ready' | 'error';

interface WebsitesState {
  items: Website[];
  status: Status;
  error: string | null;
}

const initialState: WebsitesState = { items: [], status: 'idle', error: null };

export const fetchWebsites = createAsyncThunk<Website[], boolean | undefined, { rejectValue: string }>(
  'websites/fetch',
  async (includeArchived, { rejectWithValue }) => {
    try {
      return await listWebsites(includeArchived ?? false);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const addWebsite = createAsyncThunk<Website, { name: string; url: string }, { rejectValue: string }>(
  'websites/add',
  async ({ name, url }, { rejectWithValue }) => {
    try {
      return await createWebsite(name, url);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const editWebsite = createAsyncThunk<Website, { id: string; name?: string; url?: string; status?: string }, { rejectValue: string }>(
  'websites/edit',
  async ({ id, ...patch }, { rejectWithValue }) => {
    try {
      return await updateWebsite(id, patch);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const archiveWebsiteThunk = createAsyncThunk<string, string, { rejectValue: string }>(
  'websites/archive',
  async (id, { rejectWithValue }) => {
    try {
      await archiveWebsite(id);
      return id;
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const deleteWebsiteThunk = createAsyncThunk<string, string, { rejectValue: string }>(
  'websites/delete',
  async (id, { rejectWithValue }) => {
    try {
      await deleteWebsite(id);
      return id;
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

const websitesSlice = createSlice({
  name: 'websites',
  initialState,
  reducers: {},
  extraReducers: (builder) => {
    builder
      .addCase(fetchWebsites.pending, (state) => {
        state.status = 'loading';
        state.error = null;
      })
      .addCase(fetchWebsites.fulfilled, (state, action) => {
        state.status = 'ready';
        state.items = action.payload;
      })
      .addCase(fetchWebsites.rejected, (state, action) => {
        state.status = 'error';
        state.error = action.payload ?? 'Could not load websites.';
      })
      .addCase(addWebsite.fulfilled, (state, action) => {
        state.items.unshift(action.payload);
      })
      .addCase(editWebsite.fulfilled, (state, action) => {
        const i = state.items.findIndex((w) => w.id === action.payload.id);
        if (i >= 0) state.items[i] = action.payload;
      })
      .addCase(archiveWebsiteThunk.fulfilled, (state, action) => {
        state.items = state.items.filter((w) => w.id !== action.payload);
      })
      .addCase(deleteWebsiteThunk.fulfilled, (state, action) => {
        state.items = state.items.filter((w) => w.id !== action.payload);
      });
  },
});

export default websitesSlice.reducer;
