import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn() } }));

import { api } from './client';
import { exportMetadataAnalysis, listMetadataIssues, runMetadataAnalysis } from './metadataAnalysisApi';

const W = 'w1';
const A = 'a1';
const base = `/v1/websites/${W}/audits/${A}/metadata-analysis`;

describe('metadataAnalysisApi (DG-ON-005)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('lists issues from the audit route and drops empty filters', async () => {
    const payload = { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 1 };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const result = await listMetadataIssues(W, A, { pageNumber: 1, pageSize: 10, search: '', severity: 'Error', issueType: 'Metadata', ruleCode: 'META-001', sortBy: 'severity', sortDirection: 'desc' });

    expect(api.get).toHaveBeenCalledWith(`${base}/issues`, {
      params: expect.objectContaining({ pageNumber: 1, severity: 'Error', issueType: 'Metadata', ruleCode: 'META-001', sortBy: 'severity', sortDirection: 'desc', search: undefined, status: undefined }),
    });
    expect(result).toEqual(payload);
  });

  it('posts the run request and returns the queued run', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { auditId: A, evaluationId: 'e1', status: 'Pending', message: 'queued', alreadyInProgress: false } } });

    const result = await runMetadataAnalysis(W, A);

    expect(api.post).toHaveBeenCalledWith(`${base}/run`, {});
    expect(result.status).toBe('Pending');
  });

  it('requests the whole filtered dataset as a blob and reads the file name', async () => {
    const blob = new Blob(['a,b']);
    vi.mocked(api.get).mockResolvedValueOnce({ data: blob, headers: { 'content-disposition': 'attachment; filename="metadata-pages.csv"' } });

    const file = await exportMetadataAnalysis(W, A, { scope: 'pages', indexability: 'Noindex', search: 'blog' });

    expect(api.get).toHaveBeenCalledWith(`${base}/export`, {
      params: expect.objectContaining({ scope: 'pages', indexability: 'Noindex', search: 'blog' }), responseType: 'blob',
    });
    expect(file).toEqual({ blob, filename: 'metadata-pages.csv' });
  });
});
