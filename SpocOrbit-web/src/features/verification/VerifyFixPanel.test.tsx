import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import type { ComponentProps } from 'react';
import { MemoryRouter } from 'react-router-dom';
import type { VerificationRun, VerificationSupport } from '../../types/verification';

let keyCounter = 0;
vi.mock('../../api/verificationApi', () => ({
  newIdempotencyKey: vi.fn(() => `key-${++keyCounter}`),
  requestVerification: vi.fn(),
  getVerificationRun: vi.fn(),
  getVerificationSupport: vi.fn(),
  getVerificationHistory: vi.fn().mockResolvedValue({ items: [], page: 1, pageSize: 25, totalCount: 0, totalPages: 0 }),
}));
vi.mock('../../api/fixesApi', () => ({}));
vi.mock('../../api/problemsApi', () => ({}));

import { getVerificationRun, getVerificationSupport, requestVerification } from '../../api/verificationApi';
import { VerifyFixPanel } from './VerifyFixPanel';

const support = (patch: Partial<VerificationSupport> = {}): VerificationSupport => ({
  supported: true, strategy: 'PageRule', ruleVersion: '1', reason: null, pageAllowed: true, pageReason: null,
  entitlementOk: true, activeRunId: null, ...patch,
});

const run = (patch: Partial<VerificationRun> = {}): VerificationRun => ({
  id: 'run-1', source: 'Seo', findingId: 'f1', ruleCode: 'SEO_X', strategy: 'PageRule', ruleVersion: '1', status: 'Completed',
  phase: 'Completed', outcome: 'Passed', reason: null, message: 'No longer detected on the page.', attempt: 1, cacheHint: null,
  requestedAt: new Date().toISOString(), startedAt: null, completedAt: null, expiresAt: new Date().toISOString(),
  before: { workflowStatus: 'Open' }, after: { checkedAt: '2026-11-01T00:00:10Z', statusCode: 200, stillDetected: false }, ...patch,
});

const renderPanel = (props: Partial<ComponentProps<typeof VerifyFixPanel>> = {}) =>
  render(<MemoryRouter><VerifyFixPanel source="Seo" findingId="f1" ruleTitle="Missing title" {...props} /></MemoryRouter>);

const networkError = () => Object.assign(new Error('Network Error'), { response: undefined });

beforeEach(() => {
  vi.clearAllMocks();
  keyCounter = 0;
  vi.mocked(getVerificationSupport).mockResolvedValue(support());
});

describe('VerifyFixPanel', () => {
  it('sends one POST on a double click and reuses the key after an unknown-outcome failure', async () => {
    vi.mocked(requestVerification).mockRejectedValueOnce(networkError()).mockResolvedValue({ run: run({ status: 'Running', phase: 'RunningRule', outcome: null }), alreadyRunning: false, replayed: false, statusUrl: '' });
    vi.mocked(getVerificationRun).mockResolvedValue(run({ status: 'Running', phase: 'RunningRule', outcome: null }));
    renderPanel();

    const button = await screen.findByRole('button', { name: 'Verify fix' });
    fireEvent.click(button);
    fireEvent.click(button);
    await screen.findByRole('button', { name: 'Try again' });
    expect(requestVerification).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole('button', { name: 'Try again' }));
    await waitFor(() => expect(requestVerification).toHaveBeenCalledTimes(2));
    expect(vi.mocked(requestVerification).mock.calls[1][2]).toBe(vi.mocked(requestVerification).mock.calls[0][2]);
    expect(vi.mocked(requestVerification).mock.calls[0][2]).toBe('key-1');
  });

  it('shows progress with aria-current on the current step', async () => {
    vi.mocked(requestVerification).mockResolvedValue({ run: run({ status: 'Running', phase: 'RunningRule', outcome: null }), alreadyRunning: false, replayed: false, statusUrl: '' });
    vi.mocked(getVerificationRun).mockResolvedValue(run({ status: 'Running', phase: 'RunningRule', outcome: null }));
    renderPanel();
    fireEvent.click(await screen.findByRole('button', { name: 'Verify fix' }));
    const current = await screen.findByText('Checking the problem', { selector: 'li' });
    expect(current).toHaveAttribute('aria-current', 'step');
  });

  it('shows a Passed result as a status, uses a new key on the next click and never stores the key', async () => {
    vi.mocked(requestVerification).mockResolvedValue({ run: run(), alreadyRunning: false, replayed: false, statusUrl: '' });
    vi.mocked(getVerificationRun).mockResolvedValue(run());
    renderPanel();
    fireEvent.click(await screen.findByRole('button', { name: 'Verify fix' }));

    expect(await screen.findByText('Verification passed')).toBeInTheDocument();
    expect(screen.getByText('No longer detected on the page.')).toBeInTheDocument();
    expect(screen.getAllByText('Verified fixed').length).toBeGreaterThan(0);
    expect(localStorage.length).toBe(0);

    fireEvent.click(await screen.findByRole('button', { name: 'Verify again' }));
    await waitFor(() => expect(requestVerification).toHaveBeenCalledTimes(2));
    expect(vi.mocked(requestVerification).mock.calls[1][2]).toBe('key-2');
  });

  it('shows a Failed result as an alert with the server text', async () => {
    const failed = run({ outcome: 'Failed', message: 'The title is still missing.', after: { stillDetected: true, statusCode: 200, checkedAt: '2026-11-01T00:00:10Z' } });
    vi.mocked(requestVerification).mockResolvedValue({ run: failed, alreadyRunning: false, replayed: false, statusUrl: '' });
    vi.mocked(getVerificationRun).mockResolvedValue(failed);
    renderPanel();
    fireEvent.click(await screen.findByRole('button', { name: 'Verify fix' }));
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Problem still found');
    expect(alert).toHaveTextContent('The title is still missing.');
  });

  it('keeps a blocked button focusable with aria-disabled and does not start a run', async () => {
    vi.mocked(getVerificationSupport).mockResolvedValue(support({ supported: false, reason: 'Checked in the next scheduled scan.' }));
    renderPanel();
    const button = await screen.findByRole('button', { name: 'Verify fix' });
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).not.toBeDisabled();
    expect(button).toHaveAccessibleDescription('Checked in the next scheduled scan.');
    fireEvent.click(button);
    expect(requestVerification).not.toHaveBeenCalled();
  });

  it('offers no way to mark a problem resolved directly', async () => {
    renderPanel({ workflowStatus: 'Resolved' });
    await screen.findByRole('button', { name: 'Verify again' });
    expect(screen.queryByText(/mark (as )?resolved/i)).toBeNull();
    expect(screen.queryByRole('option', { name: /resolved/i })).toBeNull();
  });
});
