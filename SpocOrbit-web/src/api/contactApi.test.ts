import { describe, it, expect, vi, beforeEach } from 'vitest';
import { createContactMessage } from './contactApi';

vi.mock('./client', () => ({
  api: { post: vi.fn() },
}));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

// FE-CONTACT-001
describe('contactApi', () => {
  beforeEach(() => {
    vi.mocked(api.post).mockReset();
  });

  it('createContactMessage posts the form to /v1/contact and unwraps payload', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: 'm1' } } });
    const request = { fullName: 'Asha Rao', email: 'asha@example.com', subject: 'Partnership' as const, message: 'Hello' };

    const result = await createContactMessage(request);

    expect(api.post).toHaveBeenCalledWith('/v1/contact', request);
    expect(result).toEqual({ id: 'm1' });
  });
});
