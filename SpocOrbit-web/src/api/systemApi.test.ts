import { describe, it, expect, vi, beforeEach } from 'vitest';
import { getSystemStatus, subscribeToMaintenanceNotification } from './systemApi';

vi.mock('./client', () => ({
  api: { get: vi.fn(), post: vi.fn() },
}));

import { api } from './client';

// FE-MNT-001
describe('systemApi', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('getSystemStatus calls /v1/system/status and unwraps payload', async () => {
    const payload = { maintenance: { active: true, startsAtUtc: '2026-11-23T16:30:00Z' }, serverTimeUtc: '2026-11-23T16:00:00Z' };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    await expect(getSystemStatus()).resolves.toEqual(payload);
    expect(api.get).toHaveBeenCalledWith('/v1/system/status');
  });

  it('subscribeToMaintenanceNotification posts the email and returns the backend message', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { success: true, payload: { message: 'We’ll email you.' } } });

    await expect(subscribeToMaintenanceNotification('a@b.co')).resolves.toEqual({ message: 'We’ll email you.' });
    expect(api.post).toHaveBeenCalledWith('/v1/system/maintenance/subscribers', { email: 'a@b.co' });
  });
});
