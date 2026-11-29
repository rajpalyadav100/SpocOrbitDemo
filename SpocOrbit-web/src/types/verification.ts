// ---- BE-FIX-002: asynchronous verification runs (mirrors Application/Models/Verification) ----

export type VerificationRunStatus = 'Queued' | 'Running' | 'Completed' | 'Expired';
export type VerificationOutcome = 'Passed' | 'Failed' | 'Inconclusive';

export interface VerificationRun {
  id: string;
  source: string;
  findingId: string;
  ruleCode: string;
  strategy: string;
  ruleVersion: string;
  status: VerificationRunStatus;
  phase: string;
  outcome: VerificationOutcome | null;
  reason: string | null;
  message: string | null;
  attempt: number;
  cacheHint: string | null;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  expiresAt: string;
  before: VerificationBefore | null;
  after: VerificationAfter | null;
}

/** Snapshot taken when the run was requested (BE `VerificationService.BeforeSnapshot`). */
export interface VerificationBefore {
  workflowStatus?: string;
  changeStatus?: string | null;
  severity?: string | null;
  lastSeenAt?: string | null;
}

/** Snapshot taken by the check (BE `VerificationExecutionService.AfterSnapshot`). `stillDetected` is null when the check could not run. */
export interface VerificationAfter {
  checkedAt?: string;
  statusCode?: number | null;
  stillDetected?: boolean | null;
  cacheHint?: string | null;
}

export const isFinalRun = (r: Pick<VerificationRun, 'status'>): boolean => r.status === 'Completed' || r.status === 'Expired';

export interface VerificationRequestResult {
  run: VerificationRun;
  alreadyRunning: boolean;
  replayed: boolean;
  statusUrl: string;
}

export interface VerificationSupport {
  supported: boolean;
  strategy: string;
  ruleVersion: string;
  reason: string | null;
  pageAllowed: boolean;
  pageReason: string | null;
  entitlementOk: boolean;
  activeRunId: string | null;
}
