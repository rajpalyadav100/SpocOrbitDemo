import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import organizationReducer from './organizationSlice';
import { MembersPage } from './MembersPage';
import type { MemberSummary } from '../../types/organization';

vi.mock('../../api/organizationsApi', () => ({
  listOrganizations: vi.fn(),
  createOrganization: vi.fn(),
  selectOrganization: vi.fn(),
  listMembers: vi.fn(),
  addMember: vi.fn(),
  updateMemberRole: vi.fn(),
  removeMember: vi.fn(),
}));

import { listMembers, addMember, updateMemberRole, removeMember } from '../../api/organizationsApi';

const members: MemberSummary[] = [
  { userId: 'u1', email: 'rajpal@example.com', displayName: 'Rajpal Yadav', role: 'Owner' },
  { userId: 'u2', email: 'sam@example.com', role: 'Member' },
];

function renderPage(roles: string[]) {
  const store = configureStore({
    reducer: {
      auth: () => ({ user: { userId: 'u1', email: 'rajpal@example.com', organizationId: 'o1', roles } }),
      organization: organizationReducer,
    },
  });
  return render(
    <Provider store={store}>
      <MemoryRouter>
        <MembersPage />
      </MemoryRouter>
    </Provider>,
  );
}

describe('MembersPage (FE-UI-015)', () => {
  beforeEach(() => {
    vi.mocked(listMembers).mockReset().mockResolvedValue(members);
    vi.mocked(addMember).mockReset();
    vi.mocked(updateMemberRole).mockReset().mockResolvedValue(undefined as never);
    vi.mocked(removeMember).mockReset().mockResolvedValue(undefined as never);
  });

  it('renders breadcrumb, heading, member count and member details', async () => {
    renderPage(['Owner']);
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' })).toHaveTextContent('Account');
    expect(screen.getByRole('heading', { name: 'Members' })).toBeInTheDocument();
    await waitFor(() => expect(screen.getByText('Team (2)')).toBeInTheDocument());
    expect(screen.getByRole('table', { name: 'Team members' })).toBeInTheDocument();
    expect(screen.getByText('Rajpal Yadav')).toBeInTheDocument();
    expect(screen.getByText('RY')).toBeInTheDocument();
  });

  it('adds a member through the existing form and shows the server error', async () => {
    vi.mocked(addMember).mockRejectedValueOnce(new Error('No account'));
    renderPage(['Owner']);
    await screen.findByText('Team (2)');
    fireEvent.change(screen.getByLabelText('Email'), { target: { value: ' new@example.com ' } });
    fireEvent.change(screen.getByLabelText('Role'), { target: { value: 'Admin' } });
    fireEvent.click(screen.getByRole('button', { name: /add member/i }));
    await waitFor(() => expect(addMember).toHaveBeenCalledWith('o1', 'new@example.com', 'Admin'));
    expect(await screen.findByRole('alert')).toBeInTheDocument();
  });

  it('lets an Owner change a role and remove a member', async () => {
    renderPage(['Owner']);
    await screen.findByText('Team (2)');
    fireEvent.change(screen.getByLabelText('Role for sam@example.com'), { target: { value: 'Admin' } });
    await waitFor(() => expect(updateMemberRole).toHaveBeenCalledWith('o1', 'u2', 'Admin'));
    fireEvent.click(screen.getByRole('button', { name: 'Remove sam@example.com' }));
    await waitFor(() => expect(removeMember).toHaveBeenCalledWith('o1', 'u2'));
  });

  it('shows roles as badges (no role dropdown) for an Admin', async () => {
    renderPage(['Admin']);
    await screen.findByText('Team (2)');
    expect(screen.queryByLabelText('Role for sam@example.com')).not.toBeInTheDocument();
    expect(screen.getByText('Member', { selector: '.so-badge' })).toBeInTheDocument();
  });

  it('shows the access error and hides the forms when members cannot be loaded', async () => {
    vi.mocked(listMembers).mockRejectedValue(new Error('Forbidden'));
    renderPage(['Owner']);
    expect(await screen.findByRole('alert')).toBeInTheDocument();
    expect(screen.queryByText('Add a member')).not.toBeInTheDocument();
  });
});
