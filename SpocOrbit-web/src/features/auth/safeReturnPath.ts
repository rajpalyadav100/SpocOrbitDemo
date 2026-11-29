/** FE-LOGIN-001: screens that must never be a post-login destination. */
const AUTH_PATHS = ['/login', '/register', '/forgot-password', '/reset-password'];

/** The `from` location ProtectedRoute stores in history state. History state is user-controllable, so every field is checked. */
interface ReturnLocation {
  pathname?: unknown;
  search?: unknown;
  hash?: unknown;
}

/**
 * FE-LOGIN-001: returns an in-app path (keeping query and hash) to go back to after sign-in,
 * or null when `from` is missing or could leave the app (`//host`, `/\host`, absolute URLs).
 */
export function safeReturnPath(from: ReturnLocation | null | undefined): string | null {
  const pathname = from?.pathname;
  if (typeof pathname !== 'string' || !pathname.startsWith('/')) return null;
  if (pathname.startsWith('//') || pathname.includes('\\')) return null;
  if (AUTH_PATHS.includes(pathname)) return null;

  const search = typeof from?.search === 'string' && from.search.startsWith('?') ? from.search : '';
  const hash = typeof from?.hash === 'string' && from.hash.startsWith('#') ? from.hash : '';
  return `${pathname}${search}${hash}`;
}
