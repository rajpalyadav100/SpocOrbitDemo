import { describe, it, expect, vi, beforeEach } from 'vitest';
import { getProblemDashboard, getProblemDetail } from './problemsApi';

vi.mock('./client', () => ({
  api: { get: vi.fn() },
}));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

describe('problemsApi', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
  });

  it('getProblemDashboard calls /v1/problems with filters as query params and unwraps payload', async () => {
    const payload = {
      summary: { total: 1, new: 1, confirmed: 0, regressed: 0, resolved: 0, ignored: 0, errors: 0, warnings: 1, infos: 0 },
      page: { items: [], page: 1, pageSize: 25, totalCount: 1, totalPages: 1, hasNext: false, hasPrevious: false },
    };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const filters = { severity: 'Warning' as const, page: 2, pageSize: 10 };
    const result = await getProblemDashboard(filters);

    expect(api.get).toHaveBeenCalledWith('/v1/problems', { params: filters });
    expect(result).toEqual(payload);
  });

  it('getProblemDashboard defaults to no filters when called with none', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { summary: {}, page: {} } } });

    await getProblemDashboard();

    expect(api.get).toHaveBeenCalledWith('/v1/problems', { params: {} });
  });

  it('getProblemDetail calls /v1/problems/{source}/{id} and unwraps payload', async () => {
    const payload = { id: 'abc-123', ruleCode: 'A11Y_COLOR_CONTRAST', source: 'Accessibility' };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const result = await getProblemDetail('Accessibility', 'abc-123');

    expect(api.get).toHaveBeenCalledWith('/v1/problems/Accessibility/abc-123');
    expect(result).toEqual(payload);
  });
});
