import axios, { AxiosError, type AxiosRequestConfig } from 'axios';
import { brand } from '../brand/brand';

/** Broadcast when the session ends so the app can clear state and return to sign-in. */
export const SESSION_EXPIRED_EVENT = brand.events.sessionExpired;

/**
 * One configured axios instance for the whole app.
 * `withCredentials` sends/receives the HttpOnly auth cookies the API sets — the browser
 * holds the access + refresh tokens; JavaScript never touches them.
 */
export const api = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || '/api',
  headers: { 'Content-Type': 'application/json' },
  withCredentials: true,
});

/** Broadcast when a request is refused by authorization (HTTP 403). */
export const FORBIDDEN_EVENT = 'spocorbit:forbidden';

/** AUTH-002: broadcast when the backend refuses a feature because the account email is not verified yet. */
export const EMAIL_VERIFICATION_REQUIRED_EVENT = 'spocorbit:email-verification-required';
/** AUTH-002: envelope `errors.code` the backend sends with that 403 (the backend policy decides which features). */
export const EMAIL_NOT_VERIFIED_CODE = 'AUTH.EMAIL_NOT_VERIFIED';

/** FE-MNT-001: broadcast when the backend refuses a request because maintenance mode is on (503 + this code). */
export const MAINTENANCE_EVENT = brand.events.maintenance;
export const MAINTENANCE_CODE = 'SYSTEM.MAINTENANCE';

/**
 * Active organization context. The server's source of truth is the auth cookie/token; this
 * header is advisory ("organization context in API client", DG-AUTH-002) and lets the API
 * cross-check the workspace the SPA believes is active.
 */
let activeOrganizationId: string | null = null;
export function setActiveOrganization(id: string | null): void {
  activeOrganizationId = id;
}
export function getActiveOrganization(): string | null {
  return activeOrganizationId;
}

// Attach the active-organization header to every request when known.
api.interceptors.request.use((config) => {
  if (activeOrganizationId) {
    config.headers = config.headers ?? {};
    (config.headers as Record<string, string>)['X-Organization-Id'] = activeOrganizationId;
  }
  return config;
});

interface ApiErrorBody {
  message?: string;
  errors?: Record<string, string[]>;
  title?: string;
  detail?: string;
}

/** BUG-BILL-001: friendly text for coded billing errors (the envelope's `errors.code`). */
const BILLING_CODE_MESSAGES: Record<string, string> = {
  'BILLING.PLAN_NOT_PURCHASABLE': "This plan can't be bought online yet. Contact support.",
};

/** Pulls a readable message out of whichever error shape came back. */
export function toErrorMessage(error: unknown): string {
  const axiosError = error as AxiosError<ApiErrorBody>;
  const body = axiosError?.response?.data;

  const code = body?.errors?.code?.[0];
  if (code && BILLING_CODE_MESSAGES[code]) return BILLING_CODE_MESSAGES[code];

  if (body?.errors) {
    const messages = Object.values(body.errors).flat();
    if (messages.length > 0) return messages.join(' ');
  }
  return body?.message || body?.detail || body?.title || axiosError?.message || 'Something went wrong. Please try again.';
}

function notifyForbidden(): void {
  window.dispatchEvent(new CustomEvent(FORBIDDEN_EVENT));
}

let notified = false;
function endSession(): void {
  if (notified) return;
  notified = true;
  window.dispatchEvent(new CustomEvent(SESSION_EXPIRED_EVENT));
  window.setTimeout(() => (notified = false), 1000);
}

// Endpoints where a 401 is expected and must NOT trigger a refresh/redirect.
// UTH-001: the public password-reset calls (forgot, validate, reset) never refresh or end a session.
const NO_REFRESH = [
  '/v1/auth/login',
  '/v1/auth/refresh',
  '/v1/auth/me',
  '/v1/auth/register',
  '/v1/auth/forgot-password',
  '/v1/auth/reset-password',
  // AUTH-002: public verification calls (the link may be opened signed out).
  '/v1/auth/verify-email',
  '/v1/auth/resend-verification',
];

// FE-HOME-001: the public homepage lists plans signed out. Matched on the exact path so the signed-in
// `/v1/plans/current` still refreshes on 401 (NO_REFRESH above matches by substring).
const NO_REFRESH_EXACT = ['/v1/plans'];

const isNoRefresh = (url: string) => NO_REFRESH.some((u) => url.includes(u)) || NO_REFRESH_EXACT.includes(url.split('?')[0]);

let refreshing: Promise<boolean> | null = null;

/** Calls the refresh endpoint at most once at a time; resolves true on success. */
async function tryRefresh(): Promise<boolean> {
  refreshing ??= api
    .post('/v1/auth/refresh')
    .then(() => true)
    .catch(() => false)
    .finally(() => {
      refreshing = null;
    });
  return refreshing;
}

/**
 * On a 401, transparently attempt a token refresh once and replay the original request.
 * If the refresh fails, the session is over — clear it and let the app redirect to sign-in.
 */
api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const status = error.response?.status;
    const original = error.config as (AxiosRequestConfig & { _retried?: boolean }) | undefined;
    const url = original?.url ?? '';

    if (status === 401 && original && !original._retried && !isNoRefresh(url)) {
      original._retried = true;
      if (await tryRefresh()) {
        return api(original);
      }
      endSession();
    }

    // Authorization failures surface to the app so pages can show an unauthorized state.
    if (status === 403) {
      notifyForbidden();
      const code = (error.response?.data as ApiErrorBody | undefined)?.errors?.code?.[0];
      if (code === EMAIL_NOT_VERIFIED_CODE) window.dispatchEvent(new CustomEvent(EMAIL_VERIFICATION_REQUIRED_EVENT));
    }

    // FE-MNT-001: the server enforces maintenance; the app only reacts (MaintenanceGate routes to /maintenance).
    if (status === 503 && (error.response?.data as ApiErrorBody | undefined)?.errors?.code?.[0] === MAINTENANCE_CODE) {
      window.dispatchEvent(new CustomEvent(MAINTENANCE_EVENT));
    }
    return Promise.reject(error);
  },
);
