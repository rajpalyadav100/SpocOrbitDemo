import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), delete: vi.fn() } }));

import { api } from './client';
import { createOnPageExport, deleteOnPageExport, downloadOnPageExport, listOnPageExports } from './onPageExportApi';

const base = '/v1/on-page-seo';

describe('onPageExportApi (DG-ON-014-F2, assumed contract)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
    vi.mocked(api.delete).mockReset();
  });

  it('requests an export with the format and the Idempotency-Key header', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: 'e1' } } });

    const result = await createOnPageExport('r1', 'Csv', 'key-1');

    expect(api.post).toHaveBeenCalledWith(`${base}/reports/r1/exports`, { format: 'Csv' }, { headers: { 'Idempotency-Key': 'key-1' } });
    expect(result).toEqual({ id: 'e1' });
  });

  it('lists exports with page/pageSize and drops empty filters', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [] } } });

    await listOnPageExports({ pageNumber: 2, pageSize: 10, websiteId: 'w1', status: 'Failed', search: '' });

    expect(api.get).toHaveBeenCalledWith(`${base}/exports`, { params: { page: 2, pageSize: 10, websiteId: 'w1', status: 'Failed' } });
  });

  it('downloads as a blob and reads the file name from Content-Disposition', async () => {
    const blob = new Blob(['x']);
    vi.mocked(api.get).mockResolvedValueOnce({ data: blob, headers: { 'content-disposition': 'attachment; filename="report.pdf"' } });

    const result = await downloadOnPageExport('e1');

    expect(api.get).toHaveBeenCalledWith(`${base}/exports/e1/download`, { responseType: 'blob' });
    expect(result).toEqual({ blob, filename: 'report.pdf' });
  });

  it('deletes an export', async () => {
    vi.mocked(api.delete).mockResolvedValueOnce({});

    await deleteOnPageExport('e1');

    expect(api.delete).toHaveBeenCalledWith(`${base}/exports/e1`);
  });
});
