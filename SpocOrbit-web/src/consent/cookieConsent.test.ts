import { beforeEach, describe, expect, it } from 'vitest';
import { CONSENT_STORAGE_KEY, hasConsent, resetConsentForTests, saveConsent } from './cookieConsent';

beforeEach(() => {
  window.localStorage.clear();
  resetConsentForTests();
});

// FE-LEGAL-003: non-essential tracking is gated on an explicit, persisted opt-in.
describe('cookieConsent', () => {
  it('allows only essential cookies until the visitor opts in', () => {
    expect(hasConsent('essential')).toBe(true);
    expect(hasConsent('performance')).toBe(false);
    expect(hasConsent('functional')).toBe(false);
    expect(hasConsent('marketing')).toBe(false);
  });

  it('persists saved choices and restores them on the next load', () => {
    saveConsent({ performance: true, functional: false, marketing: true });
    resetConsentForTests(); // simulates a reload: state re-read from storage
    expect(hasConsent('performance')).toBe(true);
    expect(hasConsent('functional')).toBe(false);
    expect(hasConsent('marketing')).toBe(true);
    expect(window.localStorage.getItem(CONSENT_STORAGE_KEY)).toContain('"version":1');
  });
});
