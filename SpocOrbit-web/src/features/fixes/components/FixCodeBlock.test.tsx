import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { FixCodeBlock, FixExamples } from './FixCodeBlock';
import { fixFixture, FINDING_ID } from '../testFixtures';

vi.mock('../../../api/fixesApi', () => ({ recordFixCopy: vi.fn().mockResolvedValue(undefined) }));
import { recordFixCopy } from '../../../api/fixesApi';

const example = fixFixture().codeExamples![0];
const context = { source: 'Accessibility' as const, findingId: FINDING_ID, recommendationId: 'rec1' };

function mockClipboard(writeText: () => Promise<void>) {
  Object.defineProperty(navigator, 'clipboard', { value: { writeText: vi.fn(writeText) }, configurable: true });
  return navigator.clipboard.writeText as ReturnType<typeof vi.fn>;
}

describe('FixCodeBlock', () => {
  beforeEach(() => vi.mocked(recordFixCopy).mockClear());

  it('copies exactly the suggested code, reminds about placeholders and reports the copy once', async () => {
    const write = mockClipboard(() => Promise.resolve());
    render(<FixCodeBlock example={example} index={0} presentation="ReviewBeforeUse" context={context} />);

    fireEvent.click(screen.getByRole('button', { name: 'Copy code' }));

    await waitFor(() => expect(screen.getByText('Copied. Replace 1 placeholder before using.')).toBeInTheDocument());
    expect(write).toHaveBeenCalledWith(example.after);
    expect(recordFixCopy).toHaveBeenCalledTimes(1);
    expect(recordFixCopy).toHaveBeenCalledWith('Accessibility', FINDING_ID, 'rec1', 'e1');
  });

  it('falls back to selected text and sends no copy event when the clipboard is denied', async () => {
    mockClipboard(() => Promise.reject(new Error('denied')));
    render(<FixCodeBlock example={example} index={0} presentation="ReviewBeforeUse" context={context} />);

    fireEvent.click(screen.getByRole('button', { name: 'Copy code' }));

    const manual = await screen.findByLabelText('Suggested code, selected for copying');
    expect(manual).toHaveValue(example.after);
    expect(screen.getByText('Press Ctrl+C (⌘C) to copy.')).toBeInTheDocument();
    expect(recordFixCopy).not.toHaveBeenCalled();
  });

  it('renders hostile code and notes as text only', () => {
    const hostile = {
      ...example, before: '<script>alert(1)</script>', after: '<img src=x onerror=alert(1)>‮', notes: '<b>note</b>',
      placeholders: [],
    };
    const { container } = render(<FixCodeBlock example={hostile} index={0} presentation="ReviewBeforeUse" />);
    expect(container.querySelector('script, img, b')).toBeNull();
    expect(screen.getByText('<b>note</b>')).toBeInTheDocument();
    expect(container.textContent).toContain('‹U+202E›');
  });
});

describe('FixExamples', () => {
  it('keeps manual-review code collapsed behind a disclosure and offers "Copy example"', () => {
    mockClipboard(() => Promise.resolve());
    render(<FixExamples examples={[example]} presentation="ManualReviewRequired" />);

    expect(screen.queryByRole('button', { name: 'Copy code' })).toBeNull();
    expect(screen.queryByRole('button', { name: 'Copy example' })).toBeNull();
    fireEvent.click(screen.getByRole('button', { name: 'Show example code (needs review)' }));
    expect(screen.getByRole('button', { name: 'Copy example' })).toBeInTheDocument();
    expect(screen.getAllByText('Review the change in your codebase before deploying.').length).toBeGreaterThan(0);
  });
});
