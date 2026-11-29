import { fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it } from 'vitest';
import { RenameNotice } from './RenameNotice';
import { shouldShowNotice } from './renameNoticeRule';

const DAY = 24 * 60 * 60 * 1000;

describe('shouldShowNotice', () => {
  it('shows until dismissed or 14 days after first seen', () => {
    expect(shouldShowNotice(null, false, 0)).toBe(true);
    expect(shouldShowNotice(0, false, 13 * DAY)).toBe(true);
    expect(shouldShowNotice(0, false, 14 * DAY)).toBe(false);
    expect(shouldShowNotice(0, true, 1)).toBe(false);
  });
});

describe('RenameNotice', () => {
  beforeEach(() => window.localStorage.clear());

  it('can be dismissed and stays dismissed', () => {
    const { unmount } = render(<RenameNotice />);
    fireEvent.click(screen.getByRole('button', { name: 'Dismiss notice' }));
    expect(screen.queryByText(/new name/i)).not.toBeInTheDocument();
    unmount();
    render(<RenameNotice />);
    expect(screen.queryByText(/new name/i)).not.toBeInTheDocument();
  });
});
