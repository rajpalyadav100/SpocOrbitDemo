import type { PagedResult } from '../types';
import type {
  CmsAuditEntry, CmsChange, CmsChangeDetail, CmsChangeItem, CmsChangeStatus, CmsCheckStatus, CmsConnection, CmsConnectionStatus, CmsItemStatus, CmsPreview,
  CmsPreviewItem, CmsProvider, CmsPublishStatus, CmsRecommendation, CmsRollbackResult, CmsSummary, CmsTestFailure, CmsTestResult, CmsValidation,
} from '../types/cms';

// DG-ON-015: maps the BE-ON-015 backend contract (`/v1/websites/{websiteId}/cms`, SpocOrbit.Platform.Application/Models/Cms) onto the UI types in
// `types/cms.ts`. Pure functions, no I/O. The backend works per field change (one row per page and field); the UI works per preview, so the ids of the
// field changes of one preview are carried together as a comma-separated "group id" (the preview, approval, progress and results routes use it).

/** An error raised by the UI layer itself (not by HTTP): its message is safe to show as it is. */
export class CmsClientError extends Error {
  constructor(message: string) {
    super(message);
    this.name = 'CmsClientError';
  }
}

// ---------------- backend shapes ----------------

export interface BeProvider { code: string; name: string; available: boolean; supportedFields: string[]; supportsRollback: boolean }

export interface BeConnection {
  id: string; websiteId: string; provider: string; name: string; siteIdentifier: string; status: string; enabled: boolean;
  lastTestedAt: string | null; lastSuccessfulAt: string | null; lastTestMessage: string | null; createdBy: string; createdAt: string; updatedAt: string;
}

export interface BeChange {
  id: string; websiteId: string; connectionId: string; recommendationId: string; provider: string; pageUrl: string; resourceId: string; changeType: string;
  beforeValue: string; proposedValue: string; approvedValue: string | null; previewVersion: string; status: string; conflictStatus: string;
  validationStatus: string; validationErrors: string[]; previewExpiresAt: string | null; previewStale: boolean; approvalId: string | null;
  requestedBy: string; approvedBy: string | null; approvedAt: string | null; appliedAt: string | null; cmsResponse: string | null; errorDetails: string | null;
  retryAvailable: boolean; rollbackAvailable: boolean; createdAt: string; updatedAt: string;
}

export interface BePreviewResult { changes: BeChange[]; skipped: Array<{ recommendationId: string; reason: string }> }
export interface BeValidationItem { changeId: string; valid: boolean; errors: string[] }
export interface BeApproval { approvalId: string; changes: BeChange[] }
export interface BeEligible { id: string; pageUrl: string; title: string; priority: string; changeTypes: string[] }

export interface BeAudit {
  id: string; websiteId: string; connectionId: string | null; changeId: string | null; recommendationId: string | null; action: string; beforeValue: string | null;
  afterValue: string | null; userId: string | null; result: string; cmsResponse: string | null; occurredAt: string;
}

// ---------------- ids ----------------

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const MAX_GROUP = 50;

/** Splits a group id into change ids. Every id is checked before it can reach a URL path. */
export function idsOf(groupId: string): string[] {
  const ids = Array.from(new Set(groupId.split(',').map((s) => s.trim()).filter(Boolean)));
  if (ids.length === 0 || ids.length > MAX_GROUP || !ids.every((i) => GUID.test(i))) throw new CmsClientError('This change reference is not valid.');
  return ids;
}

export const groupIdOf = (rows: Array<{ id: string }>): string => rows.map((r) => r.id).join(',');

const words = (s: string): string => s.replace(/([a-z])([A-Z])/g, '$1 $2');

const latest = (values: string[]): string => values.reduce((a, b) => (a > b ? a : b), '');

// ---------------- paging ----------------

export function pageOf<T>(all: T[], pageNumber: number, pageSize: number): PagedResult<T> {
  const size = Math.max(1, pageSize);
  const page = Math.max(1, pageNumber);
  return { items: all.slice((page - 1) * size, page * size), page, pageSize: size, totalCount: all.length, totalPages: Math.ceil(all.length / size) };
}

// ---------------- providers and connections ----------------

const PROVIDER_TEXT: Record<string, string> = { WordPress: 'Publish approved page changes through the WordPress REST API.' };

export function mapProvider(p: BeProvider): CmsProvider {
  return {
    key: p.code,
    name: p.name,
    description: PROVIDER_TEXT[p.code] ?? '',
    logoUrl: null,
    available: p.available,
    unavailableReason: p.available ? null : 'Not available yet.',
    supportedOperations: p.supportedFields,
    authMethods: p.available ? [{ key: 'ApplicationPassword', label: 'Application password (kept in the secret store)' }] : [],
    requiresSiteIdentifier: true,
    credentialFields: [{
      key: 'credentialRef', label: 'Credential reference', secret: false,
      hint: 'The name of the credential in the server secret store (for WordPress its value is "user:application-password"). The password itself is never entered here.',
    }],
  };
}

export function connectionStatus(status: string): CmsConnectionStatus {
  switch (status) {
    case 'Connected': return 'Connected';
    case 'Disabled': return 'Disabled';
    case 'Failed': return 'Error';
    default: return 'NotConnected';
  }
}

export function mapConnection(c: BeConnection, caps?: BeProvider): CmsConnection {
  return {
    id: c.id, websiteId: c.websiteId, name: c.name, providerKey: c.provider, providerName: c.provider, status: connectionStatus(c.status), siteIdentifier: c.siteIdentifier,
    authMethod: null, maskedCredential: null, supportedOperations: caps?.supportedFields ?? [], supportedFields: caps?.supportedFields ?? [],
    lastTestedAt: c.lastTestedAt, lastSuccessAt: c.lastSuccessfulAt, lastTestResult: c.lastTestMessage, createdAt: c.createdAt, createdBy: c.createdBy, updatedAt: c.updatedAt,
  };
}

/** The backend reports a test outcome as plain text; these are the fixed messages of the WordPress adapter. */
export function failureOf(message: string | null): CmsTestFailure {
  const m = (message ?? '').toLowerCase();
  if (/credential|authenticat|\(401\)/.test(m)) return 'AuthFailed';
  if (/permission|not allowed|\(403\)/.test(m)) return 'PermissionDenied';
  if (/unavailable|could not be reached|did not answer|rate limit/.test(m)) return 'ProviderUnavailable';
  return 'Unknown';
}

export function mapTestResult(c: BeConnection): CmsTestResult {
  const success = c.status === 'Connected';
  return { success, failure: success ? null : failureOf(c.lastTestMessage), message: c.lastTestMessage, testedAt: c.lastTestedAt ?? c.updatedAt };
}

// ---------------- recommendations ----------------

export function mapRecommendation(e: BeEligible): CmsRecommendation {
  return {
    id: e.id, pageUrl: e.pageUrl, title: e.title, type: e.changeTypes[0] ?? '', priority: e.priority, currentValue: null, proposedValue: null,
    compatible: e.changeTypes.length > 0, ineligibleReason: null, status: 'Approved',
  };
}

// ---------------- changes ----------------

export function changeStatus(s: string): CmsChangeStatus {
  switch (s) {
    case 'Draft': case 'PendingApproval': return 'Pending';
    case 'Approved': case 'Queued': case 'Processing': case 'Applied': case 'PartiallyApplied': case 'Failed': case 'ConflictDetected': case 'RolledBack': return s;
    case 'RollbackPending': return 'Processing';
    default: return 'Failed'; // Cancelled, RollbackFailed: nothing was published (or the restore failed), never shown as applied
  }
}

export function itemStatus(s: string): CmsItemStatus {
  switch (s) {
    case 'Applied': return 'Applied';
    case 'RolledBack': return 'RolledBack';
    case 'ConflictDetected': return 'Conflict';
    case 'Cancelled': return 'Skipped';
    case 'Failed': case 'RollbackFailed': return 'Failed';
    default: return 'Pending';
  }
}

/** The status of a preview's group of field changes. Only an all-applied group is "Applied"; a mix is "PartiallyApplied". */
export function aggregateStatus(rows: BeChange[]): CmsChangeStatus {
  const st = rows.map((r) => changeStatus(r.status));
  if (st.length === 1) return st[0];
  const all = (s: CmsChangeStatus) => st.every((x) => x === s);
  const some = (s: CmsChangeStatus) => st.some((x) => x === s);
  if (some('Processing')) return 'Processing';
  if (some('Queued')) return all('Queued') ? 'Queued' : 'Processing';
  if (some('Approved')) return all('Approved') ? 'Approved' : 'Processing';
  if (all('Pending')) return 'Pending';
  if (all('Applied')) return 'Applied';
  if (all('RolledBack')) return 'RolledBack';
  if (some('Applied') || some('RolledBack')) return 'PartiallyApplied';
  if (some('ConflictDetected') && !some('Failed')) return 'ConflictDetected';
  return some('Pending') ? 'Pending' : 'Failed';
}

export function mapItem(r: BeChange): CmsChangeItem {
  const status = itemStatus(r.status);
  return {
    id: r.id, pageUrl: r.pageUrl, fieldName: r.changeType, recommendationTitle: `Update ${words(r.changeType).toLowerCase()}`, previousValue: r.beforeValue,
    appliedValue: r.approvedValue, status, cmsResponse: r.cmsResponse, appliedAt: r.appliedAt, updatedAt: r.updatedAt,
    failureReason: status === 'Failed' || status === 'Conflict' ? r.errorDetails : null, failedField: status === 'Failed' ? r.changeType : null,
    retryAvailable: r.retryAvailable, nextAction: status === 'Conflict' ? 'Refresh the preview and approve the change again.' : null,
  };
}

/** One backend change as a row of the change list. */
export function mapChange(r: BeChange): CmsChange {
  return {
    id: r.id, websiteId: r.websiteId, connectionId: r.connectionId, providerName: r.provider, pageUrl: r.pageUrl, recommendationTitle: `Update ${words(r.changeType).toLowerCase()}`,
    changeType: r.changeType, status: changeStatus(r.status), requestedBy: r.requestedBy, updatedAt: r.updatedAt,
  };
}

/** The field changes of one preview as one change (the group id is the one the UI navigates with). */
export function mapGroup(rows: BeChange[], groupId = groupIdOf(rows)): CmsChange {
  const first = rows[0];
  return {
    id: groupId, websiteId: first.websiteId, connectionId: first.connectionId, providerName: first.provider,
    pageUrl: Array.from(new Set(rows.map((r) => r.pageUrl))).join(', '), recommendationTitle: first ? mapChange(first).recommendationTitle : '',
    changeType: Array.from(new Set(rows.map((r) => r.changeType))).join(', '), status: aggregateStatus(rows), requestedBy: first.requestedBy,
    updatedAt: latest(rows.map((r) => r.updatedAt)),
  };
}

export function mapDetail(rows: BeChange[], groupId = groupIdOf(rows)): CmsChangeDetail {
  const approved = rows.find((r) => r.approvedBy);
  const rollbackRow = rows.find((r) => r.rollbackAvailable);
  return {
    ...mapGroup(rows, groupId),
    approvedBy: approved?.approvedBy ?? null,
    approvedAt: approved?.approvedAt ?? null,
    items: rows.map(mapItem),
    rollback: {
      supported: !!rollbackRow, permitted: true, conflict: false, conflictReason: null, pageUrl: (rollbackRow ?? rows[0]).pageUrl,
      originalValue: (rollbackRow ?? rows[0]).beforeValue, currentValue: rollbackRow?.approvedValue ?? null, rollbackValue: (rollbackRow ?? rows[0]).beforeValue, result: null,
    },
  };
}

export function mapPublishStatus(rows: BeChange[], groupId = groupIdOf(rows)): CmsPublishStatus {
  const items = rows.map(mapItem);
  const applied = items.filter((i) => i.status === 'Applied' || i.status === 'RolledBack').length;
  const failed = items.filter((i) => i.status === 'Failed' || i.status === 'Conflict').length;
  const total = items.length;
  const approved = rows.find((r) => r.approvedBy);
  return {
    changeId: groupId, status: aggregateStatus(rows), providerName: rows[0].provider, approvedBy: approved?.approvedBy ?? null, approvedAt: approved?.approvedAt ?? null,
    total, completed: applied, failed, remaining: total - applied - failed, percent: total === 0 ? null : ((applied + failed) / total) * 100,
    updatedAt: latest(rows.map((r) => r.updatedAt)), items,
  };
}

// ---------------- preview and validation ----------------

function previewItem(r: BeChange): CmsPreviewItem {
  const conflict = r.status === 'ConflictDetected';
  const validation: CmsCheckStatus = conflict ? 'ConflictDetected' : r.validationStatus === 'Valid' ? 'Valid' : 'Invalid';
  return {
    recommendationId: r.recommendationId, pageUrl: r.pageUrl, fieldName: r.changeType, recommendationType: r.changeType, before: r.beforeValue, proposed: r.proposedValue,
    validation, validationMessage: conflict ? r.errorDetails ?? 'The CMS value changed after the preview.' : r.validationErrors.join(' ') || null, compatibility: 'Compatible',
    latestCmsValue: null,
  };
}

export function mapPreview(rows: BeChange[]): CmsPreview {
  const group = groupIdOf(rows);
  const expiries = rows.map((r) => r.previewExpiresAt).filter((v): v is string => !!v).sort();
  return {
    previewId: group, changeId: group, version: rows.map((r) => r.previewVersion).join(','), providerName: rows[0].provider, websiteId: rows[0].websiteId,
    connectionId: rows[0].connectionId, generatedAt: latest(rows.map((r) => r.updatedAt)), validUntil: expiries[0] ?? null, stale: rows.some((r) => r.previewStale),
    conflict: rows.some((r) => r.status === 'ConflictDetected'), items: rows.map(previewItem),
  };
}

export function mapValidation(items: BeValidationItem[]): CmsValidation {
  return {
    valid: items.length > 0 && items.every((i) => i.valid),
    conflict: false,
    checks: items.map((i) => ({ recommendationId: null, check: 'Content and status rules', status: i.valid ? 'Valid' : 'Invalid', message: i.errors.join(' ') || null })),
  };
}

// ---------------- rollback, summary, audit ----------------

export function mapRollbackResult(rows: BeChange[]): CmsRollbackResult {
  const failed = rows.find((r) => r.status === 'RollbackFailed');
  const allRolledBack = rows.every((r) => r.status === 'RolledBack');
  return {
    status: allRolledBack ? 'RolledBack' : failed ? 'RollbackFailed' : rows[0].status, cmsResponse: null, rolledBackAt: allRolledBack ? latest(rows.map((r) => r.updatedAt)) : null,
    restoredValue: allRolledBack ? rows[0].beforeValue : null, failureReason: failed ? failed.errorDetails ?? 'The CMS did not confirm the restored value.' : null,
  };
}

const PENDING = ['Draft', 'PendingApproval', 'Approved', 'Queued', 'Processing', 'RollbackPending'];

/** Counts for the overview cards, computed from every change (the caller only passes this when it has them all). */
export function buildSummary(rows: BeChange[], connected: number): CmsSummary {
  return {
    connected,
    pending: rows.filter((r) => PENDING.includes(r.status)).length,
    applied: rows.filter((r) => r.status === 'Applied').length,
    failed: rows.filter((r) => ['Failed', 'ConflictDetected', 'RollbackFailed'].includes(r.status)).length,
    rollbacks: rows.filter((r) => r.rollbackAvailable).length,
  };
}

/** UI status filter to the backend status it means. */
export const backendStatusFilter = (status: string | undefined): string | undefined => (status === 'Pending' ? 'PendingApproval' : status);

export function mapAudit(a: BeAudit): CmsAuditEntry {
  return {
    id: a.id, timestamp: a.occurredAt, user: a.userId ?? '—', action: a.action, status: a.result, changeId: a.changeId, recommendation: a.recommendationId,
    before: a.beforeValue, after: a.afterValue, cmsResponse: a.cmsResponse, result: a.result,
  };
}
