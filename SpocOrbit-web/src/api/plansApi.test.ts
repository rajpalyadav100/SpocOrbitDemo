import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn() } }));

import { api } from './client';
import { cancelSubscription, currentPlan, previewCancellation, reactivateSubscription } from './plansApi';

// BILL-XXX: subscription cancellation against the BILL-XXX-BE contract.
describe('plansApi subscription changes', () => {
  beforeEach(() => {
    vi.mocked(api.post).mockReset();
    vi.mocked(api.get).mockReset();
  });

  const end = '2026-12-31T00:00:00Z';
  const backendCurrent = {
    organizationId: 'o1',
    plan: { id: 'p', code: 'Pro', name: 'Pro', monthlyPrice: 49, currency: 'USD', isActive: true, features: [] },
    status: 'Active', currentPeriodEnd: end,
    cancelAtPeriodEnd: true, cancelAt: end, accessUntil: end, cancelRequestedAt: null, canCancel: false, canResume: true,
  };

  it('maps the backend cancellation fields of the current plan', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: backendCurrent } });

    const current = await currentPlan();

    expect(current.cancellationEffectiveAt).toBe(end);
    expect(current.accessThroughAt).toBe(end);
    expect(current.canReactivate).toBe(true);
  });

  it('builds the cancellation preview from the current plan without a preview endpoint', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: { ...backendCurrent, cancelAtPeriodEnd: false, cancelAt: null, canResume: false } } });

    await expect(previewCancellation()).resolves.toEqual({
      planName: 'Pro', status: 'Active', timing: 'EndOfPeriod', effectiveAt: end, accessThroughAt: end, fallbackPlanName: 'Free',
    });
    expect(api.get).toHaveBeenCalledWith('/v1/plans/current');
    expect(api.post).not.toHaveBeenCalled();
  });

  it('cancels at period end and resumes, mapping the result', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { status: 'cancellation_scheduled', plan: 'PRO', cancelAt: end, accessUntil: end } } });

    await expect(cancelSubscription('k-1')).resolves.toEqual({ status: 'cancellation_scheduled', cancelAtPeriodEnd: true, effectiveAt: end, accessThroughAt: end });
    expect(api.post).toHaveBeenCalledWith('/v1/billing/subscription/cancel', { cancellationTiming: 'period_end' });

    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { status: 'active', plan: 'PRO', cancelAt: null, accessUntil: end } } });

    await expect(reactivateSubscription('k-2')).resolves.toEqual({ status: 'active', cancelAtPeriodEnd: false, effectiveAt: null, accessThroughAt: end });
    expect(api.post).toHaveBeenLastCalledWith('/v1/billing/subscription/resume');
  });
});
