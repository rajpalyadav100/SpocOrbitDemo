import { CookiePreferenceCenter } from './CookiePreferenceCenter';
import { useCookieConsent } from './useCookieConsent';

/**
 * FE-LEGAL-003: mounted once in App.tsx, so every "Manage Cookies" entry point (public or authenticated) opens the same
 * preference center via openCookiePreferences().
 */
export function CookiePreferenceHost() {
  const { isOpen } = useCookieConsent();
  return isOpen ? <CookiePreferenceCenter /> : null;
}
