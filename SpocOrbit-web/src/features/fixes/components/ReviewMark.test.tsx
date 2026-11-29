import type { ReactElement } from 'react';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Provider } from 'react-redux';
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../../auth/authSlice';
import organizationReducer from '../../organization/organizationSlice';
import { ClearReviewDialog, ReviewMarkDialog } from './ReviewMark';
import { FINDING_ID, markFixture } from '../testFixtures';

vi.mock('../../../api/fixesApi', () => ({ markForReview: vi.fn(), clearReviewMark: vi.fn() }));
import { clearReviewMark, markForReview } from '../../../api/fixesApi';

const wrap = (ui: ReactElement) => {
  const store = configureStore({ reducer: { auth: authReducer, organization: organizationReducer } });
  return render(<Provider store={store}>{ui}</Provider>);
};

describe('review mark dialogs', () => {
  beforeEach(() => {
    vi.mocked(markForReview).mockReset();
    vi.mocked(clearReviewMark).mockReset();
  });

  it('sends If-Match when editing, and keeps the unsent note after a 412', async () => {
    vi.mocked(markForReview).mockRejectedValue({ response: { status: 412 } });
    const onSaved = vi.fn();
    wrap(<ReviewMarkDialog source="Accessibility" findingId={FINDING_ID} existing={markFixture()} onSaved={onSaved} onClose={vi.fn()} />);

    fireEvent.change(screen.getByLabelText('Note (optional)'), { target: { value: 'My newer note' } });
    fireEvent.click(screen.getByRole('button', { name: 'Mark for review' }));

    await waitFor(() => expect(screen.getByText("Someone else changed this review. We've loaded the latest version.")).toBeInTheDocument());
    expect(markForReview).toHaveBeenCalledWith('Accessibility', FINDING_ID, { note: 'My newer note', assigneeUserId: 'u2' }, 'etag-1');
    expect(screen.getByLabelText('Note (optional)')).toHaveValue('My newer note');
    expect(onSaved).not.toHaveBeenCalled();
  });

  it('shows an assignee field error for a non-member', async () => {
    vi.mocked(markForReview).mockRejectedValue({ response: { status: 422, data: { errors: { assigneeUserId: ['FIX.ASSIGNEE_NOT_MEMBER: no.'] } } } });
    wrap(<ReviewMarkDialog source="Accessibility" findingId={FINDING_ID} existing={null} onSaved={vi.fn()} onClose={vi.fn()} />);
    fireEvent.click(screen.getByRole('button', { name: 'Mark for review' }));
    await waitFor(() => expect(screen.getByText('Choose a member of this workspace.')).toBeInTheDocument());
  });

  it('does not focus the destructive button, and explains a refused clear', async () => {
    vi.mocked(clearReviewMark).mockRejectedValue({ response: { status: 403 } });
    render(<ClearReviewDialog source="Accessibility" findingId={FINDING_ID} mark={markFixture()} onCleared={vi.fn()} onClose={vi.fn()} />);

    expect(screen.getByRole('button', { name: 'Cancel' })).toHaveFocus();
    expect(screen.getByRole('dialog', { name: 'Clear review' })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Clear review' }));

    await waitFor(() => expect(screen.getByText('Only the person who marked it, the assignee or an admin can clear this.')).toBeInTheDocument());
    expect(clearReviewMark).toHaveBeenCalledWith('Accessibility', FINDING_ID, 'etag-1');
  });
});
