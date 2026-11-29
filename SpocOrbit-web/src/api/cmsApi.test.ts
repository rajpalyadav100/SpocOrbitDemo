import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));

import { api } from './client';
import { approveCmsChanges, applyCmsChanges, createCmsConnection, createCmsPreview, listCmsProviders, requestCmsRollback } from './cmsApi';

const W = '11111111-1111-4111-8111-111111111111';
const C1 = '22222222-2222-4222-8222-222222222222';
const C2 = '33333333-3333-4333-8333-333333333333';
const A1 = '44444444-4444-4444-8444-444444444444';

const row = (over: Record<string, unknown> = {}) => ({
  id: C1, websiteId: W, connectionId: 'conn', recommendationId: 'r1', provider: 'WordPress', pageUrl: 'https://demo.example/about', resourceId: 'pages:7', changeType: 'PageTitle',
  beforeValue: 'Old', proposedValue: 'New', approvedValue: null, previewVersion: 'h1', status: 'PendingApproval', conflictStatus: 'None', validationStatus: 'Valid', validationErrors: [],
  previewExpiresAt: null, previewStale: false, approvalId: null, requestedBy: 'u1', approvedBy: null, approvedAt: null, appliedAt: null, cmsResponse: null, errorDetails: null,
  retryAvailable: false, rollbackAvailable: false, createdAt: '2026-11-10T09:00:00Z', updatedAt: '2026-11-10T09:00:00Z', ...over,
});

describe('cmsApi (BE-ON-015 contract)', () => {
  beforeEach(() => vi.resetAllMocks());

  it('loads providers from the website-nested route and maps them to the UI provider shape', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: [{ code: 'WordPress', name: 'WordPress', available: true, supportedFields: ['PageTitle'], supportsRollback: true }] } });
    const result = await listCmsProviders(W);
    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${W}/cms/providers`, {});
    expect(result.access.enabled).toBe(true);
    expect(result.providers[0]).toMatchObject({ key: 'WordPress', supportedOperations: ['PageTitle'], credentialFields: [{ key: 'credentialRef', secret: false }] });
  });

  it('reports the feature as unavailable (not an error) when the backend answers 402 or 403', async () => {
    vi.mocked(api.get).mockRejectedValueOnce({ response: { status: 403 } });
    await expect(listCmsProviders(W)).resolves.toEqual({ access: expect.objectContaining({ enabled: false }), providers: [] });
  });

  it('creates a connection from a credential reference and never sends a secret', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: C1, websiteId: W, provider: 'WordPress', name: 'Main', siteIdentifier: 'https://demo.example', status: 'Pending', enabled: true, createdBy: 'u1', createdAt: 'x', updatedAt: 'x', lastTestedAt: null, lastSuccessfulAt: null, lastTestMessage: null } } });
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: [] } });
    const created = await createCmsConnection({ name: 'Main', websiteId: W, providerKey: 'WordPress', siteIdentifier: 'https://demo.example', authMethod: 'ApplicationPassword', credentials: { credentialRef: 'wp1' } });
    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/cms/connections`, { provider: 'WordPress', name: 'Main', siteIdentifier: 'https://demo.example', credentialRef: 'wp1' }, undefined);
    expect(created.status).toBe('NotConnected');
    expect(created.maskedCredential).toBeNull();
  });

  it('previews through the preview route and carries the field changes as one group (ids and versions in the same order)', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { changes: [row(), row({ id: C2, changeType: 'MetaDescription', previewVersion: 'h2' })], skipped: [] } } });
    const preview = await createCmsPreview({ websiteId: W, connectionId: 'conn', recommendationIds: ['r1'] });
    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/cms/preview`, { connectionId: 'conn', items: [{ recommendationId: 'r1' }] }, undefined);
    expect(preview.changeId).toBe(`${C1},${C2}`);
    expect(preview.version).toBe('h1,h2');
    expect(preview.items.map((i) => i.fieldName)).toEqual(['PageTitle', 'MetaDescription']);
  });

  it('explains why nothing could be previewed instead of returning an empty preview', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { changes: [], skipped: [{ recommendationId: 'r1', reason: 'Only approved recommendations can be applied to the CMS.' }] } } });
    await expect(createCmsPreview({ websiteId: W, connectionId: 'conn', recommendationIds: ['r1'] })).rejects.toThrow('Only approved recommendations');
  });

  it('approves each exact previewed version with explicit confirmation', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { approvalId: A1, changes: [row({ status: 'Approved', approvalId: A1 }), row({ id: C2, status: 'Approved', approvalId: A1 })] } } });
    const approved = await approveCmsChanges(W, { changeId: `${C1},${C2}`, previewVersion: 'h1,h2', confirmed: true }, 'key-1');
    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/cms/changes/approve`, { items: [{ changeId: C1, previewVersion: 'h1' }, { changeId: C2, previewVersion: 'h2' }], confirmed: true }, undefined);
    expect(approved.status).toBe('Approved');
  });

  it('applies only by approval reference and change ids, with the idempotency key header', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: row({ status: 'Approved', approvalId: A1 }) } });
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { approvalId: A1, changes: [row({ status: 'Queued', approvalId: A1 })] } } });
    await applyCmsChanges(W, { changeId: C1 }, 'key-2');
    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/cms/changes/apply`, { approvalId: A1, changeIds: [C1] }, { headers: { 'Idempotency-Key': 'key-2' } });
  });

  it('refuses to apply changes that were never approved and never calls apply', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: row() } });
    await expect(applyCmsChanges(W, { changeId: C1 })).rejects.toThrow('not been approved');
    expect(api.post).not.toHaveBeenCalled();
  });

  it('rejects a change reference that is not a list of ids before it can reach a URL', async () => {
    await expect(requestCmsRollback(W, '../../admin')).rejects.toThrow('not valid');
    expect(api.get).not.toHaveBeenCalled();
  });

  it('rolls back only the applied changes, with explicit confirmation', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: row({ status: 'Applied', approvedValue: 'New' }) } });
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: row({ status: 'RolledBack' }) } });
    const result = await requestCmsRollback(W, C1);
    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/cms/changes/${C1}/rollback`, { confirmed: true }, undefined);
    expect(result.status).toBe('RolledBack');
  });
});
