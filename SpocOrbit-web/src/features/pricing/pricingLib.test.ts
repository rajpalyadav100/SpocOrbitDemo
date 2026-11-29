import { describe, expect, it } from 'vitest';
import type { Plan } from '../../types/billing';
import { parseInterval, planCtaTarget, planLimit } from './pricingLib';

const plan: Plan = {
  id: 'p', code: 'PRO', name: 'Pro', monthlyPrice: 49, currency: 'USD', isActive: true,
  features: [
    { featureCode: 'max_websites', numericLimit: 20, isEnabled: true },
    { featureCode: 'max_pages_per_website', numericLimit: null, isEnabled: true },
    { featureCode: 'api_access', isEnabled: false },
  ],
};

// FE-PRICE-001
describe('pricingLib', () => {
  it('reads limits from the catalog: number, unlimited, not included, or absent (approved copy)', () => {
    expect(planLimit(plan, 'max_websites')).toBe(20);
    expect(planLimit(plan, 'max_pages_per_website')).toBeNull();
    expect(planLimit(plan, 'api_access')).toBe(false);
    expect(planLimit(plan, 'offpage_seo')).toBeUndefined();
    expect(planLimit(undefined, 'max_websites')).toBeUndefined();
  });

  it('keeps plan and interval on the way to registration or Plans & billing', () => {
    expect(planCtaTarget('FREE', 'month', false)).toBe('/register');
    expect(planCtaTarget('PRO', 'month', false)).toBe('/register?plan=PRO&interval=month');
    expect(planCtaTarget('PRO', 'month', true)).toBe('/settings/billing?plan=PRO&interval=month');
    expect(parseInterval('year')).toBe('year');
    expect(parseInterval('weekly')).toBe('month');
    expect(parseInterval(null)).toBe('month');
  });
});
