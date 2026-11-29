export { isSafeExternalPageUrl } from '../../accessibility/lib/format';

/** Mirrors the backend reference allowlist: https + exact host, no embedded credentials. */
export const REFERENCE_HOSTS: ReadonlySet<string> = new Set([
  'dequeuniversity.com', 'www.w3.org', 'developers.google.com', 'developer.mozilla.org', 'schema.org',
]);

export function isAllowedReferenceUrl(url: string | null | undefined): boolean {
  if (!url) return false;
  try {
    const u = new URL(url);
    return u.protocol === 'https:' && REFERENCE_HOSTS.has(u.hostname) && !u.username && !u.password;
  } catch {
    return false;
  }
}
