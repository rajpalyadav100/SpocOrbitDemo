import { toErrorMessage } from '../../../api/client';
import { CmsClientError } from '../../../api/cmsMappers';
import type { CmsChange, CmsChangeStatus, CmsCheckStatus, CmsConnectionStatus, CmsItemStatus, CmsPreview, CmsTestFailure } from '../../../types/cms';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import { ONPAGE_CMS_PATH, withWebsite } from '../lib';

// DG-ON-015: pure helpers for the CMS pages. Statuses, permissions and counts always come from the backend; nothing here decides them.

const at = (sub: string, websiteId?: string) => withWebsite(`${ONPAGE_CMS_PATH}${sub}`, websiteId);
export const cmsPath = (websiteId?: string) => at('', websiteId);
export const cmsConnectPath = (websiteId?: string) => at('/connect', websiteId);
export const cmsConnectionsPath = (websiteId?: string) => at('/connections', websiteId);
export const cmsConnectionPath = (id: string, websiteId?: string) => at(`/connections/${id}`, websiteId);
export const cmsRecommendationsPath = (websiteId?: string, connectionId?: string) => {
  const p = at('/recommendations', websiteId);
  return connectionId ? `${p}${websiteId ? '&' : '?'}connectionId=${encodeURIComponent(connectionId)}` : p;
};
export const cmsPreviewPath = (previewId: string, websiteId?: string) => at(`/preview/${previewId}`, websiteId);
export const cmsApprovalPath = (changeId: string, websiteId?: string) => at(`/changes/${changeId}/approval`, websiteId);
export const cmsProgressPath = (changeId: string, websiteId?: string) => at(`/changes/${changeId}/progress`, websiteId);
export const cmsResultsPath = (changeId: string, websiteId?: string) => at(`/changes/${changeId}/results`, websiteId);
export const cmsRollbackPath = (changeId: string, websiteId?: string) => at(`/changes/${changeId}/rollback`, websiteId);
export const cmsAuditPath = (websiteId?: string, search?: string) => {
  const p = at('/audit-logs', websiteId);
  return search ? `${p}${websiteId ? '&' : '?'}q=${encodeURIComponent(search)}` : p;
};

/** Where a change row leads, by its backend status. */
export function changeLink(c: Pick<CmsChange, 'id' | 'status' | 'websiteId'>): string {
  switch (c.status) {
    case 'Pending': return cmsPreviewPath(c.id, c.websiteId);
    case 'Approved':
    case 'Queued':
    case 'Processing': return cmsProgressPath(c.id, c.websiteId);
    default: return cmsResultsPath(c.id, c.websiteId);
  }
}

export const TERMINAL: ReadonlyArray<CmsChangeStatus> = ['Applied', 'PartiallyApplied', 'Failed', 'ConflictDetected', 'RolledBack'];
export const isTerminal = (s: CmsChangeStatus): boolean => TERMINAL.includes(s);

/** The backend's audit action names (CmsAuditActions); it filters by one exact action. */
export const AUDIT_ACTIONS = [
  'ConnectionCreated', 'ConnectionUpdated', 'ConnectionTested', 'ConnectionEnabled', 'ConnectionDisabled', 'ConnectionDisconnected', 'RecommendationSelected',
  'PreviewGenerated', 'PreviewRefreshed', 'ApprovalGranted', 'PublishingRequested', 'PublishingStarted', 'PublishingSucceeded', 'PublishingPartiallySucceeded',
  'PublishingFailed', 'PublishingConflict', 'RollbackRequested', 'RollbackBlocked', 'RollbackSucceeded', 'RollbackFailed',
] as const;
export const CONNECTION_STATUSES: ReadonlyArray<CmsConnectionStatus> = ['Connected', 'NotConnected', 'Disabled', 'Error'];

export type Tone = 'ok' | 'bad' | 'warn' | 'info' | 'neutral';

export function statusTone(status: string): Tone {
  switch (status) {
    case 'Connected': case 'Applied': case 'Valid': case 'Success': case 'Completed': return 'ok';
    case 'Failed': case 'Error': case 'Invalid': case 'NotConnected': case 'Unsupported': case 'RollbackFailed': return 'bad';
    case 'PartiallyApplied': case 'ConflictDetected': case 'Conflict': case 'Warning': case 'Blocked': return 'warn';
    case 'Queued': case 'Processing': case 'Approved': case 'Pending': return 'info';
    default: return 'neutral';
  }
}

/** "PartiallyApplied" -> "Partially Applied". */
export const humanize = (s: string): string => s.replace(/([a-z])([A-Z])/g, '$1 $2');

export const formatOps = (ops: string[]): string => (ops.length ? ops.map(humanize).join(', ') : '—');

export const TEST_FAILURE_TEXT: Record<CmsTestFailure, string> = {
  AuthFailed: 'Authentication failed. Check the credentials and enter them again.',
  PermissionDenied: 'The credentials do not have permission to edit content on this CMS.',
  ProviderUnavailable: 'The CMS is unavailable right now. Try again later.',
  Unknown: 'The connection test failed.',
};

export const CHECK_LABEL: Record<CmsCheckStatus | CmsItemStatus, string> = {
  Valid: 'Valid', Warning: 'Warning', Invalid: 'Invalid', ConflictDetected: 'Conflict Detected', Unsupported: 'Unsupported',
  Pending: 'Pending', Applied: 'Applied', Failed: 'Failed', Conflict: 'Conflict', Skipped: 'Skipped', RolledBack: 'Rolled Back',
};

/** A preview can be approved only when it is neither stale, expired nor in conflict. */
export function previewBlockReason(p: Pick<CmsPreview, 'stale' | 'conflict' | 'validUntil'>, now = Date.now()): string | null {
  if (p.conflict) return 'Conflict detected: the CMS content changed after this preview was generated. Refresh the preview.';
  if (p.stale) return 'This preview is stale. Refresh the preview before approving.';
  if (p.validUntil && Date.parse(p.validUntil) < now) return 'This preview has expired. Refresh the preview before approving.';
  return null;
}

export interface DiffPart { text: string; changed: boolean }

/** Word-level diff of `after` against `before` (LCS). Only the changed words of `after` are marked. */
export function diffWords(before: string | null, after: string | null): DiffPart[] {
  const a = (before ?? '').split(/(\s+)/).filter(Boolean);
  const b = (after ?? '').split(/(\s+)/).filter(Boolean);
  const dp: number[][] = Array.from({ length: a.length + 1 }, () => new Array<number>(b.length + 1).fill(0));
  for (let i = a.length - 1; i >= 0; i--) for (let j = b.length - 1; j >= 0; j--) dp[i][j] = a[i] === b[j] ? dp[i + 1][j + 1] + 1 : Math.max(dp[i + 1][j], dp[i][j + 1]);
  const out: DiffPart[] = [];
  let i = 0;
  let j = 0;
  while (j < b.length) {
    if (i < a.length && a[i] === b[j]) { out.push({ text: b[j], changed: false }); i++; j++; }
    else if (i < a.length && dp[i + 1][j] >= dp[i][j + 1]) i++;
    else { out.push({ text: b[j], changed: true }); j++; }
  }
  return out;
}

/** One message per failure; never echoes a request body (which can hold credentials). */
export function cmsErrorMessage(e: unknown, fallback = 'Something went wrong. Please try again.'): string {
  if (e instanceof CmsClientError) return e.message;
  const status = httpStatusOf(e);
  switch (status) {
    case 402: return 'Your plan does not include this CMS feature.';
    case 403: return 'You do not have permission to do this.';
    case 404: return 'This item was not found, or CMS integration is not available.';
    case 409: return 'The CMS content or change status has changed. Refresh the preview and try again.';
    case 412:
    case 428: return 'This was changed in the meantime. Reload and try again.';
    case 429: {
      const s = retryAfterSeconds(e);
      return s ? `Too many requests. Try again in ${s} seconds.` : 'Too many requests. Try again shortly.';
    }
    case 502: case 503: case 504: return 'The CMS is unavailable right now. Try again later.';
    case undefined: return (e as { response?: unknown })?.response ? fallback : 'Network error. Check your connection and try again.';
    default: return status === 422 || status === 400 ? toErrorMessage(e) : fallback;
  }
}
