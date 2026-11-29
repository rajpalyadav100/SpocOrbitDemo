import { createAsyncThunk, createSlice } from '@reduxjs/toolkit';
import {
  listOrganizations,
  createOrganization as createOrgApi,
  selectOrganization as selectOrgApi,
  listMembers,
  addMember as addMemberApi,
  updateMemberRole as updateMemberRoleApi,
  removeMember as removeMemberApi,
} from '../../api/organizationsApi';
import { setActiveOrganization, toErrorMessage } from '../../api/client';
import type { OrganizationSummary, MemberSummary } from '../../types/organization';

type Status = 'idle' | 'loading' | 'ready' | 'error';

interface OrganizationState {
  list: OrganizationSummary[];
  members: MemberSummary[];
  listStatus: Status;
  membersStatus: Status;
  error: string | null;
}

const initialState: OrganizationState = {
  list: [],
  members: [],
  listStatus: 'idle',
  membersStatus: 'idle',
  error: null,
};

export const fetchOrganizations = createAsyncThunk<OrganizationSummary[], void, { rejectValue: string }>(
  'organization/fetch',
  async (_, { rejectWithValue }) => {
    try {
      return await listOrganizations();
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const createOrganization = createAsyncThunk<void, string, { rejectValue: string }>(
  'organization/create',
  async (name, { rejectWithValue }) => {
    try {
      const user = await createOrgApi(name);
      setActiveOrganization(user.organizationId);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const selectOrganization = createAsyncThunk<void, string, { rejectValue: string }>(
  'organization/select',
  async (id, { rejectWithValue }) => {
    try {
      const user = await selectOrgApi(id);
      setActiveOrganization(user.organizationId);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const fetchMembers = createAsyncThunk<MemberSummary[], string, { rejectValue: string }>(
  'organization/members/fetch',
  async (orgId, { rejectWithValue }) => {
    try {
      return await listMembers(orgId);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const addMember = createAsyncThunk<MemberSummary, { orgId: string; email: string; role: string }, { rejectValue: string }>(
  'organization/members/add',
  async ({ orgId, email, role }, { rejectWithValue }) => {
    try {
      return await addMemberApi(orgId, email, role);
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const changeMemberRole = createAsyncThunk<void, { orgId: string; userId: string; role: string }, { rejectValue: string }>(
  'organization/members/role',
  async ({ orgId, userId, role }, { rejectWithValue, dispatch }) => {
    try {
      await updateMemberRoleApi(orgId, userId, role);
      await dispatch(fetchMembers(orgId));
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

export const removeMember = createAsyncThunk<void, { orgId: string; userId: string }, { rejectValue: string }>(
  'organization/members/remove',
  async ({ orgId, userId }, { rejectWithValue, dispatch }) => {
    try {
      await removeMemberApi(orgId, userId);
      await dispatch(fetchMembers(orgId));
    } catch (err) {
      return rejectWithValue(toErrorMessage(err));
    }
  },
);

const organizationSlice = createSlice({
  name: 'organization',
  initialState,
  reducers: {
    clearOrgError(state) {
      state.error = null;
    },
  },
  extraReducers: (builder) => {
    builder
      .addCase(fetchOrganizations.pending, (state) => {
        state.listStatus = 'loading';
      })
      .addCase(fetchOrganizations.fulfilled, (state, action) => {
        state.listStatus = 'ready';
        state.list = action.payload;
      })
      .addCase(fetchOrganizations.rejected, (state, action) => {
        state.listStatus = 'error';
        state.error = action.payload ?? 'Could not load workspaces.';
      })
      .addCase(fetchMembers.pending, (state) => {
        state.membersStatus = 'loading';
        state.error = null;
      })
      .addCase(fetchMembers.fulfilled, (state, action) => {
        state.membersStatus = 'ready';
        state.members = action.payload;
      })
      .addCase(fetchMembers.rejected, (state, action) => {
        state.membersStatus = 'error';
        state.error = action.payload ?? 'Could not load members.';
      })
      .addCase(addMember.fulfilled, (state, action) => {
        state.members.push(action.payload);
      });
  },
});

export const { clearOrgError } = organizationSlice.actions;
export default organizationSlice.reducer;
