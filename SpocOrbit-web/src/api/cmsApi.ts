import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  CmsAccess, CmsApplyRequest, CmsApproveRequest, CmsAuditEntry, CmsAuditParams, CmsChange, CmsChangeDetail, CmsChangeListParams, CmsChangesResult, CmsConnection,
  CmsConnectionInput, CmsConnectionListParams, CmsConnectionUpdate, CmsPreview, CmsPreviewRequest, CmsProvidersResult, CmsPublishStatus,
  CmsRecommendation, CmsRecommendationParams, CmsRollbackResult, CmsSummary, CmsTestResult, CmsValidateRequest, CmsValidation,
} from '../types/cms';
import {
  CmsClientError, backendStatusFilter, buildSummary, idsOf, mapAudit, mapChange, mapConnection, mapDetail, mapGroup, mapPreview, mapProvider, mapPublishStatus,
  mapRecommendation, mapRollbackResult, mapTestResult, mapValidation, pageOf,
  type BeApproval, type BeAudit, type BeChange, type BeConnection, type BeEligible, type BePreviewResult, type BeProvider, type BeValidationItem,
} from './cmsMappers';

// DG-ON-015: CMS change application against the BE-ON-015 API, `/v1/websites/{websiteId}/cms/...` (website-nested like the other On-Page SEO modules).
// `cmsMappers.ts` maps the backend's per-field changes and DTOs onto the UI types. Nothing here is called from recommendation generation or preview creation:
// publishing happens only through `applyCmsChanges` after `approveCmsChanges`. Credentials never travel through this API: a connection is created from the
// NAME of a credential in the server's secret store. `Idempotency-Key` is supplied by the caller (one key per user action); the backend honours it on apply.

const base = (websiteId: string) => `/v1/websites/${encodeURIComponent(websiteId)}/cms`;
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});
const statusOf = (e: unknown): number | undefined => (e as { response?: { status?: number } } | null)?.response?.status;

async function get<T>(url: string, params?: Record<string, unknown>, signal?: AbortSignal): Promise<T> {
  const { data } = await api.get<ApiResponse<T>>(url, { ...(params ? { params } : {}), ...withSignal(signal) });
  return data.payload as T;
}

async function post<T>(url: string, body?: unknown, key?: string): Promise<T> {
  const { data } = await api.post<ApiResponse<T>>(url, body, key ? { headers: { 'Idempotency-Key': key } } : undefined);
  return data.payload as T;
}

// ---------------- providers ----------------

/** Everything except `enabled` is for the page frame to narrow by role; the backend enforces each permission. A 402/403 means the feature is off. */
const ALLOWED: CmsAccess = { enabled: true, canConnect: true, canManage: true, canApprove: true, canPublish: true, canViewAudit: true, canRollback: true };
const DENIED: CmsAccess = { enabled: false, canConnect: false, canManage: false, canApprove: false, canPublish: false, canViewAudit: false, canRollback: false };

async function fetchProviders(websiteId: string, signal?: AbortSignal): Promise<BeProvider[]> {
  return get<BeProvider[]>(`${base(websiteId)}/providers`, undefined, signal);
}

export async function listCmsProviders(websiteId: string, signal?: AbortSignal): Promise<CmsProvidersResult> {
  try {
    return { access: ALLOWED, providers: (await fetchProviders(websiteId, signal)).map(mapProvider) };
  } catch (e) {
    if (statusOf(e) === 402 || statusOf(e) === 403) return { access: DENIED, providers: [] };
    throw e;
  }
}

/** Provider capabilities (supported fields) for the connection rows, which the backend does not repeat on every connection. */
async function capabilities(websiteId: string, signal?: AbortSignal): Promise<Map<string, BeProvider>> {
  return new Map((await fetchProviders(websiteId, signal)).map((p) => [p.code, p]));
}

// ---------------- connections ----------------

export async function listCmsConnections(params: CmsConnectionListParams, signal?: AbortSignal): Promise<PagedResult<CmsConnection>> {
  if (!params.websiteId) throw new CmsClientError('Select a website first.');
  const [rows, caps] = await Promise.all([get<BeConnection[]>(`${base(params.websiteId)}/connections`, undefined, signal), capabilities(params.websiteId, signal)]);
  const search = params.search?.trim().toLowerCase();
  const items = rows
    .filter((c) => c.status !== 'Disconnected')
    .map((c) => mapConnection(c, caps.get(c.provider)))
    .filter((c) => (!params.providerKey || c.providerKey === params.providerKey) && (!params.status || c.status === params.status) && (!search || c.name.toLowerCase().includes(search)));
  return pageOf(items, params.pageNumber, params.pageSize);
}

/**
 * `credentials.credentialRef` is the name of a credential in the server secret store; the secret itself is never sent. The key is accepted for a stable
 * signature (the page sends one per user action) but the backend only honours `Idempotency-Key` on apply; a repeated name answers 409.
 */
// eslint-disable-next-line @typescript-eslint/no-unused-vars
export async function createCmsConnection(input: CmsConnectionInput, _idempotencyKey?: string): Promise<CmsConnection> {
  const created = await post<BeConnection>(`${base(input.websiteId)}/connections`, {
    provider: input.providerKey, name: input.name, siteIdentifier: input.siteIdentifier ?? '', credentialRef: input.credentials.credentialRef ?? '',
  });
  return mapConnection(created, (await capabilities(input.websiteId)).get(created.provider));
}

export async function getCmsConnection(websiteId: string, connectionId: string, signal?: AbortSignal): Promise<CmsConnection> {
  const [c, caps] = await Promise.all([get<BeConnection>(`${base(websiteId)}/connections/${idsOf(connectionId)[0]}`, undefined, signal), capabilities(websiteId, signal)]);
  return mapConnection(c, caps.get(c.provider));
}

export async function updateCmsConnection(websiteId: string, connectionId: string, input: CmsConnectionUpdate): Promise<CmsConnection> {
  const { data } = await api.put<ApiResponse<BeConnection>>(`${base(websiteId)}/connections/${idsOf(connectionId)[0]}`, { name: input.name, siteIdentifier: input.siteIdentifier ?? '' });
  return mapConnection(data.payload as BeConnection);
}

/** Tests through the provider adapter; the stored outcome and timestamp come back with the connection. */
export async function testCmsConnection(websiteId: string, connectionId: string): Promise<CmsTestResult> {
  return mapTestResult(await post<BeConnection>(`${base(websiteId)}/connections/${idsOf(connectionId)[0]}/test`));
}

export async function disableCmsConnection(websiteId: string, connectionId: string): Promise<CmsConnection> {
  return mapConnection(await post<BeConnection>(`${base(websiteId)}/connections/${idsOf(connectionId)[0]}/disable`));
}

/** A re-enabled connection is Pending until it is tested again. */
export async function enableCmsConnection(websiteId: string, connectionId: string): Promise<CmsConnection> {
  return mapConnection(await post<BeConnection>(`${base(websiteId)}/connections/${idsOf(connectionId)[0]}/enable`));
}

export async function deleteCmsConnection(websiteId: string, connectionId: string): Promise<void> {
  await api.delete(`${base(websiteId)}/connections/${idsOf(connectionId)[0]}`);
}

// ---------------- recommendations ----------------

export async function listCmsRecommendations(params: CmsRecommendationParams, signal?: AbortSignal): Promise<PagedResult<CmsRecommendation>> {
  if (!params.connectionId) return pageOf([], params.pageNumber, params.pageSize);
  const rows = await get<BeEligible[]>(`${base(params.websiteId)}/recommendations`, { connectionId: params.connectionId }, signal);
  const search = params.search?.trim().toLowerCase();
  const items = rows.map(mapRecommendation).filter((r) =>
    (!params.type || r.type === params.type) && (!params.priority || r.priority === params.priority) && (!params.status || r.status === params.status)
    && (!params.compatibility || (params.compatibility === 'Compatible') === r.compatible) && (!search || r.title.toLowerCase().includes(search) || r.pageUrl.toLowerCase().includes(search)));
  return pageOf(items, params.pageNumber, params.pageSize);
}

// ---------------- preview, validation, approval, apply ----------------

const changeUrl = (websiteId: string, changeId: string, sub = '') => `${base(websiteId)}/changes/${changeId}${sub}`;

async function loadRows(websiteId: string, groupId: string, sub = '', signal?: AbortSignal): Promise<BeChange[]> {
  return Promise.all(idsOf(groupId).map((id) => get<BeChange>(changeUrl(websiteId, id, sub), undefined, signal)));
}

/** Creates a preview only. Nothing is sent to the CMS. Its id is the group id of the field changes it holds. A repeat refreshes the open preview instead of duplicating it. */
// eslint-disable-next-line @typescript-eslint/no-unused-vars
export async function createCmsPreview(input: CmsPreviewRequest, _idempotencyKey?: string): Promise<CmsPreview> {
  const result = await post<BePreviewResult>(`${base(input.websiteId)}/preview`, {
    connectionId: input.connectionId, items: input.recommendationIds.map((recommendationId) => ({ recommendationId })),
  });
  if (result.changes.length === 0) throw new CmsClientError(result.skipped[0]?.reason ?? 'None of the selected recommendations can be previewed.');
  return mapPreview(result.changes);
}

export async function getCmsPreview(websiteId: string, changeId: string, signal?: AbortSignal): Promise<CmsPreview> {
  return mapPreview(await loadRows(websiteId, changeId, '/preview', signal));
}

export async function validateCmsChanges(websiteId: string, input: CmsValidateRequest): Promise<CmsValidation> {
  return mapValidation(await post<BeValidationItem[]>(`${base(websiteId)}/changes/validate`, { changeIds: idsOf(input.changeId) }));
}

/** Explicit approval of one exact preview version (one version per field change, in the same order as the ids). Does not publish. Approval is bound to the version, so it needs no key. */
// eslint-disable-next-line @typescript-eslint/no-unused-vars
export async function approveCmsChanges(websiteId: string, input: CmsApproveRequest, _idempotencyKey?: string): Promise<CmsChange> {
  const ids = idsOf(input.changeId);
  const versions = input.previewVersion.split(',');
  if (versions.length !== ids.length) throw new CmsClientError('The preview version does not match the changes. Refresh the preview.');
  const approval = await post<BeApproval>(`${base(websiteId)}/changes/approve`, {
    items: ids.map((changeId, i) => ({ changeId, previewVersion: versions[i] })), confirmed: input.confirmed,
  });
  return mapGroup(approval.changes, input.changeId);
}

/** Queues the approved changes. The approval reference comes from the stored changes; no values are sent. */
export async function applyCmsChanges(websiteId: string, input: CmsApplyRequest, idempotencyKey?: string): Promise<CmsChange> {
  const rows = await loadRows(websiteId, input.changeId);
  const approvalId = rows.find((r) => r.approvalId)?.approvalId;
  if (!approvalId) throw new CmsClientError('These changes have not been approved yet.');
  const applied = await post<{ approvalId: string; changes: BeChange[] }>(`${base(websiteId)}/changes/apply`, { approvalId, changeIds: idsOf(input.changeId) }, idempotencyKey);
  return mapGroup(applied.changes, input.changeId);
}

// ---------------- changes and status ----------------

/** Counts need every change, so they are only sent when the website has at most 100 of them. */
async function loadSummary(websiteId: string, signal?: AbortSignal): Promise<CmsSummary | null> {
  try {
    const [changes, connections] = await Promise.all([
      get<PagedResult<BeChange>>(`${base(websiteId)}/changes`, { pageNumber: 1, pageSize: 100 }, signal),
      get<BeConnection[]>(`${base(websiteId)}/connections`, undefined, signal),
    ]);
    if (changes.totalCount > changes.items.length) return null;
    return buildSummary(changes.items, connections.filter((c) => c.status === 'Connected').length);
  } catch {
    return null;
  }
}

export async function listCmsChanges(params: CmsChangeListParams, signal?: AbortSignal): Promise<CmsChangesResult> {
  if (!params.websiteId) throw new CmsClientError('Select a website first.');
  const [page, summary] = await Promise.all([
    get<PagedResult<BeChange>>(`${base(params.websiteId)}/changes`, { status: backendStatusFilter(params.status), pageNumber: params.pageNumber, pageSize: params.pageSize }, signal),
    params.pageNumber === 1 && !params.status ? loadSummary(params.websiteId, signal) : Promise.resolve(null),
  ]);
  return { items: page.items.map(mapChange), page: page.page, pageSize: page.pageSize, totalCount: page.totalCount, totalPages: page.totalPages, summary };
}

export async function getCmsChange(websiteId: string, changeId: string, signal?: AbortSignal): Promise<CmsChangeDetail> {
  return mapDetail(await loadRows(websiteId, changeId, '', signal), changeId);
}

/** Status of a group of changes. Each change is read in full, which carries everything the progress page shows. */
export async function getCmsStatus(websiteId: string, changeId: string, signal?: AbortSignal): Promise<CmsPublishStatus> {
  return mapPublishStatus(await loadRows(websiteId, changeId, '', signal), changeId);
}

// ---------------- audit and rollback ----------------

export async function listCmsAuditLogs(params: CmsAuditParams, signal?: AbortSignal): Promise<PagedResult<CmsAuditEntry>> {
  const ids = params.changeId ? idsOf(params.changeId) : [];
  if (ids.length <= 1) {
    const page = await get<PagedResult<BeAudit>>(`${base(params.websiteId)}/audit-logs`, { changeId: ids[0], action: params.action, pageNumber: params.pageNumber, pageSize: params.pageSize }, signal);
    return { ...page, items: page.items.map(mapAudit) };
  }

  // A preview with several field changes: the backend filters by one change id, so merge the (newest first) history of each.
  const all = (await Promise.all(ids.map((changeId) => get<PagedResult<BeAudit>>(`${base(params.websiteId)}/audit-logs`, { changeId, action: params.action, pageNumber: 1, pageSize: 100 }, signal))))
    .flatMap((p) => p.items)
    .sort((a, b) => (a.occurredAt < b.occurredAt ? 1 : -1))
    .map(mapAudit);
  return pageOf(all, params.pageNumber, params.pageSize);
}

/** Rolls back every applied field change of the group. The backend refuses (409) when the CMS value changed after publishing or rollback is unsupported. */
// eslint-disable-next-line @typescript-eslint/no-unused-vars
export async function requestCmsRollback(websiteId: string, changeId: string, _idempotencyKey?: string): Promise<CmsRollbackResult> {
  const rows = await loadRows(websiteId, changeId);
  const applied = rows.filter((r) => r.status === 'Applied');
  if (applied.length === 0) throw new CmsClientError('Only applied changes can be rolled back.');
  const results: BeChange[] = [];
  for (const row of applied) results.push(await post<BeChange>(changeUrl(websiteId, row.id, '/rollback'), { confirmed: true }));
  return mapRollbackResult(results);
}
