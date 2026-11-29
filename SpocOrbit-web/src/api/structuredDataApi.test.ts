import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), patch: vi.fn() } }));

import { api } from './client';
import { exportStructuredData, getStructuredDataSummary, listStructuredDataEntities, updateStructuredDataIssueStatus } from './structuredDataApi';

const W = 'w1';
const A = 'a1';
const BASE = `/v1/websites/${W}/audits/${A}/structured-data`;

describe('structuredDataApi (FE-ON-009)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.patch).mockReset();
  });

  it('unwraps the summary payload from the audit-nested route', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { totalEntities: 5 } } });
    expect(await getStructuredDataSummary(W, A)).toEqual({ totalEntities: 5 });
    expect(api.get).toHaveBeenCalledWith(`${BASE}/summary`, {});
  });

  it('sends pageNumber and drops empty filters', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [] } } });
    await listStructuredDataEntities(W, A, { pageNumber: 2, pageSize: 25, search: '', schemaType: 'Product', parsingStatus: undefined });
    expect(api.get).toHaveBeenCalledWith(`${BASE}/entities`, { params: expect.objectContaining({ pageNumber: 2, pageSize: 25, schemaType: 'Product', search: undefined, parsingStatus: undefined }) });
  });

  it('exportStructuredData requests the filtered tab as a blob and reads the file name (GAP-07)', async () => {
    const blob = new Blob(['csv']);
    vi.mocked(api.get).mockResolvedValueOnce({ data: blob, headers: { 'content-disposition': 'attachment; filename="structured-data-entities-20261126.csv"' } });
    const file = await exportStructuredData(W, A, { scope: 'entities', format: 'JsonLd', search: '' });
    expect(file).toEqual({ blob, filename: 'structured-data-entities-20261126.csv' });
    expect(api.get).toHaveBeenCalledWith(`${BASE}/export`, {
      params: expect.objectContaining({ scope: 'entities', format: 'JsonLd', search: undefined, pageNumber: undefined }), responseType: 'blob',
    });
  });

  it('patches the issue status', async () => {
    vi.mocked(api.patch).mockResolvedValueOnce({ data: { payload: { issueId: 'i1', status: 'Ignored' } } });
    await updateStructuredDataIssueStatus(W, A, 'i1', { status: 'Ignored' });
    expect(api.patch).toHaveBeenCalledWith(`${BASE}/issues/i1/status`, { status: 'Ignored' });
  });
});
