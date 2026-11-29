import { newIdempotencyKey } from '../../api/verificationApi';
import type { VerificationRun, VerificationSupport } from '../../types/verification';
import { toErrorMessage } from '../../api/client';
import { VERIFY_COPY } from './copy';

// DG-FIX-002 FE: pure helpers (no React) so the rules are unit-testable.

export { newIdempotencyKey };

export const PHASES = ['Queued', 'FetchingPage', 'RunningRule', 'Comparing', 'Completed'] as const;
export type Phase = (typeof PHASES)[number];

export const SLOW_AFTER_MS = 60_000;
/** Past this, a run the server has not closed is shown as "lost track" (the server expires runs after 180 s). */
export const GIVE_UP_AFTER_MS = 190_000;
export const DEFAULT_RETRY_AFTER_SECONDS = 60;

/** 2 s for the first 30 s, then 5 s. `serverHintSeconds` is only honoured in the fast window. */
export function pollInterval(elapsedMs: number, serverHintSeconds = 2): number {
  return elapsedMs < 30_000 ? Math.max(1, serverHintSeconds) * 1000 : 5000;
}

export function phaseSteps(phase: string): Array<{ key: Phase; label: string; state: 'done' | 'current' | 'todo' }> {
  const found = PHASES.indexOf(phase as Phase);
  const at = found < 0 ? 0 : found;
  return PHASES.map((key, i) => ({
    key,
    label: VERIFY_COPY.steps[key],
    state: phase === 'Completed' || i < at ? 'done' : i === at ? 'current' : 'todo',
  }));
}

export function outcomeView(outcome: 'Passed' | 'Failed' | 'Inconclusive' | null): { heading: string; icon: string; role: 'status' | 'alert' } {
  if (outcome === 'Passed') return { heading: VERIFY_COPY.result.Passed, icon: '✓', role: 'status' };
  if (outcome === 'Failed') return { heading: VERIFY_COPY.result.Failed, icon: '▲', role: 'alert' };
  return { heading: VERIFY_COPY.result.Inconclusive, icon: 'ℹ', role: 'alert' };
}

/** Workflow `Resolved` is only ever shown as "Verified fixed" (the crawl change status keeps its own label). */
export function workflowStatusLabel(status: string): string {
  return status === 'Resolved' ? VERIFY_COPY.verifiedFixed : status;
}

/** What this run did to the problem. Derived from the outcome: only a Passed run resolves, only a Failed run on a resolved problem reopens. */
export function effectOf(run: VerificationRun): 'Resolved' | 'Reopened' | 'None' {
  if (run.status !== 'Completed') return 'None';
  if (run.outcome === 'Passed') return 'Resolved';
  if (run.outcome === 'Failed' && run.before?.workflowStatus === 'Resolved') return 'Reopened';
  return 'None';
}

export interface BeforeAfterRow { label: string; before: string; after: string; changed: boolean }

export function beforeAfterRows(run: VerificationRun, formatTime: (iso: string) => string): BeforeAfterRow[] {
  const beforeStatus = run.before?.workflowStatus ?? 'Open';
  const effect = effectOf(run);
  const afterStatus = effect === 'Resolved' ? 'Resolved' : effect === 'Reopened' ? 'Open' : beforeStatus;
  const still = run.after?.stillDetected;
  const checked = still === null || still === undefined ? null : still;

  const detectedAfter = checked === null ? VERIFY_COPY.notChecked : checked ? 'Yes' : 'No';
  const checkedAfter = run.after?.checkedAt
    ? `${formatTime(run.after.checkedAt)}${run.after.statusCode ? ` (HTTP ${run.after.statusCode})` : ''}`
    : VERIFY_COPY.notChecked;

  return [
    { label: 'Problem detected', before: 'Yes', after: detectedAfter, changed: checked === false },
    {
      label: 'Status',
      before: workflowStatusLabel(beforeStatus),
      after: workflowStatusLabel(afterStatus),
      changed: afterStatus !== beforeStatus,
    },
    {
      label: 'Checked',
      before: run.before?.lastSeenAt ? formatTime(run.before.lastSeenAt) : '—',
      after: checkedAfter,
      changed: false,
    },
  ];
}

export function httpStatusOf(e: unknown): number | undefined {
  return (e as { response?: { status?: number } })?.response?.status;
}

/** Seconds from a `Retry-After` header (429), or null when the error is not a rate-limit with a usable header. */
export function retryAfterSeconds(e: unknown): number | null {
  const raw = (e as { response?: { headers?: Record<string, string> } })?.response?.headers?.['retry-after'];
  const n = Number.parseInt(raw ?? '', 10);
  return Number.isFinite(n) && n > 0 ? n : null;
}

export const isVerificationRequired = (e: unknown): boolean =>
  httpStatusOf(e) === 409 && toErrorMessage(e).includes('FIX.VERIFICATION_REQUIRED');

export function formatCountdown(totalSeconds: number): string {
  const s = Math.max(0, Math.ceil(totalSeconds));
  return `${String(Math.floor(s / 60)).padStart(2, '0')}:${String(s % 60).padStart(2, '0')}`;
}

export type SupportView =
  | { kind: 'ready' }
  | { kind: 'active'; runId: string }
  | { kind: 'blocked'; text: string }
  | { kind: 'upgrade' };

/** Maps the support API to the button state. The API's reason texts are shown as-is. */
export function supportView(s: VerificationSupport): SupportView {
  if (s.activeRunId) return { kind: 'active', runId: s.activeRunId };
  if (!s.entitlementOk) return { kind: 'upgrade' };
  if (!s.supported) return { kind: 'blocked', text: s.reason ?? 'This problem cannot be verified yet.' };
  if (!s.pageAllowed) return { kind: 'blocked', text: s.pageReason ?? 'This page cannot be verified.' };
  return { kind: 'ready' };
}
