import { useSyncExternalStore } from 'react';
import { getConsentState, subscribeConsent } from './cookieConsent';
import type { CookieConsentState } from './cookieConsent';

/** FE-LEGAL-003: the consent store as React state (re-renders only when it changes). */
export function useCookieConsent(): CookieConsentState {
  return useSyncExternalStore(subscribeConsent, getConsentState, getConsentState);
}
