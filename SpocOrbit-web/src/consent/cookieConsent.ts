/**
 * FE-LEGAL-003: the application's single cookie-consent store (no third-party CMP is configured). Both "Manage Cookies"
 * buttons on /cookie-policy open the one preference center that reads and writes this store, and any future
 * analytics / advertising loader (Google Analytics, Google Ads, Meta Ads, Microsoft Clarity) must call
 * `hasConsent(category)` before it initialises. Until a visitor chooses, every non-essential category is off (opt-in).
 */

export type OptionalCookieCategory = 'performance' | 'functional' | 'marketing';
export type CookieCategory = 'essential' | OptionalCookieCategory;

export interface CookieChoices {
  performance: boolean;
  functional: boolean;
  marketing: boolean;
}

export interface SavedCookieConsent extends CookieChoices {
  version: number;
  /** ISO timestamp of the visitor's last save. */
  updatedAt: string;
}

export interface CookieConsentState {
  /** The saved choice, or null when the visitor has not chosen yet (or the policy version changed). */
  consent: SavedCookieConsent | null;
  /** The preference center is open. */
  isOpen: boolean;
}

/** Bump when the categories or their meaning change: earlier choices are then ignored and the visitor chooses again. */
export const CONSENT_VERSION = 1;
/** FE-REN-001 key convention (spocorbit.*). */
export const CONSENT_STORAGE_KEY = 'spocorbit.cookieConsent';

export const NO_OPTIONAL_COOKIES: CookieChoices = { performance: false, functional: false, marketing: false };
export const ALL_OPTIONAL_COOKIES: CookieChoices = { performance: true, functional: true, marketing: true };

const isBool = (v: unknown): v is boolean => typeof v === 'boolean';

function readStored(): SavedCookieConsent | null {
  try {
    const raw = window.localStorage.getItem(CONSENT_STORAGE_KEY);
    if (!raw) return null;
    const v = JSON.parse(raw) as Partial<SavedCookieConsent>;
    if (v.version !== CONSENT_VERSION || !isBool(v.performance) || !isBool(v.functional) || !isBool(v.marketing)) return null;
    return { version: v.version, updatedAt: String(v.updatedAt ?? ''), performance: v.performance, functional: v.functional, marketing: v.marketing };
  } catch {
    return null; // storage blocked or corrupt: behave as "not chosen" (no optional cookies)
  }
}

let state: CookieConsentState = { consent: readStored(), isOpen: false };
const listeners = new Set<() => void>();

function setState(next: CookieConsentState) {
  state = next;
  listeners.forEach((l) => l());
}

export const getConsentState = (): CookieConsentState => state;

export function subscribeConsent(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

/** The visitor's effective choices (all optional categories off until they save). */
export const getConsent = (): CookieChoices => state.consent ?? NO_OPTIONAL_COOKIES;

/** Essential cookies are always allowed; optional ones only after an explicit opt-in. */
export const hasConsent = (category: CookieCategory): boolean => category === 'essential' || getConsent()[category];

/** Persists the visitor's choices. In-memory state is updated even when storage is unavailable. */
export function saveConsent(choices: CookieChoices): void {
  const consent: SavedCookieConsent = {
    version: CONSENT_VERSION,
    updatedAt: new Date().toISOString(),
    performance: choices.performance,
    functional: choices.functional,
    marketing: choices.marketing,
  };
  try {
    window.localStorage.setItem(CONSENT_STORAGE_KEY, JSON.stringify(consent));
  } catch {
    // Private mode / blocked storage: the choice lasts for this page session only.
  }
  setState({ ...state, consent });
}

export const openCookiePreferences = (): void => { if (!state.isOpen) setState({ ...state, isOpen: true }); };
export const closeCookiePreferences = (): void => { if (state.isOpen) setState({ ...state, isOpen: false }); };

/** Test-only: re-read storage and close the center. */
export function resetConsentForTests(): void {
  setState({ consent: readStored(), isOpen: false });
}
