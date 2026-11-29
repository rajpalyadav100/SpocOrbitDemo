import { useCallback, useEffect, useRef, useState } from 'react';
import { getActiveOrganization, toErrorMessage } from '../../api/client';
import {
  getFixCenterSummary, getFixGroup, getFixRecommendation, listFixActivity, listFixGroups, listReviewMarks,
} from '../../api/fixesApi';
import { getProblemDetail } from '../../api/problemsApi';
import type { FixActivity, FixGroupFilters, FixRecommendation } from '../../types/fixes';
import type { ProblemDetail, ProblemSource } from '../../types/problems';
import { httpStatus, isAbort } from '../problems/hooks';

// FE-FIX-001: page-local fetch helpers (no data-fetching library in the repo, and Fix Center gets no Redux slice).
// Cache entries are keyed by organization, so a workspace switch never reuses them. Anything that changes a review
// mark calls `invalidateFixCache()`, which also makes every mounted hook below refetch.

const TTL_MS = 60_000;
const cache = new Map<string, { at: number; value: unknown }>();
const listeners = new Set<() => void>();

export function invalidateFixCache(): void {
  cache.clear();
  listeners.forEach((l) => l());
}

export { httpStatus };

/** Trace id from the error response, when the API sent one. */
export function traceIdOf(e: unknown): string | null {
  const r = (e as { response?: { headers?: Record<string, string>; data?: { traceId?: string } } })?.response;
  return r?.headers?.['x-trace-id'] ?? r?.data?.traceId ?? null;
}

export const hasErrorCode = (e: unknown, code: string): boolean => toErrorMessage(e).includes(code);

function useFixQuery<T>(key: string, fetcher: (signal: AbortSignal) => Promise<T>, enabled = true) {
  const [state, setState] = useState<{ data: T | null; loading: boolean; error: unknown }>({ data: null, loading: enabled, error: null });
  const [version, setVersion] = useState(0);
  const fetcherRef = useRef(fetcher);
  fetcherRef.current = fetcher;

  useEffect(() => {
    const bump = () => setVersion((v) => v + 1);
    listeners.add(bump);
    return () => { listeners.delete(bump); };
  }, []);

  useEffect(() => {
    if (!enabled) return;
    const full = `${getActiveOrganization() ?? ''}|${key}`;
    const hit = cache.get(full);
    if (hit && Date.now() - hit.at < TTL_MS) {
      setState({ data: hit.value as T, loading: false, error: null });
      return;
    }
    const ctrl = new AbortController();
    setState((s) => ({ ...s, loading: true, error: null }));
    fetcherRef.current(ctrl.signal)
      .then((value) => {
        if (ctrl.signal.aborted) return;
        cache.set(full, { at: Date.now(), value });
        setState({ data: value, loading: false, error: null });
      })
      .catch((e) => {
        if (ctrl.signal.aborted || isAbort(e)) return;
        setState((s) => ({ ...s, loading: false, error: e }));
      });
    return () => ctrl.abort();
  }, [key, enabled, version]);

  return { ...state, reload: invalidateFixCache };
}

export const useFixSummary = (websiteId?: string) =>
  useFixQuery(`summary|${websiteId ?? ''}`, () => getFixCenterSummary(websiteId));

export const useFixGroups = (filters: FixGroupFilters) =>
  useFixQuery(`groups|${JSON.stringify(filters)}`, (signal) => listFixGroups(filters, signal));

export const useFixGroup = (ruleCode: string, websiteId: string | undefined, page: number, enabled: boolean) =>
  useFixQuery(`group|${ruleCode}|${websiteId ?? ''}|${page}`, (signal) => getFixGroup(ruleCode, websiteId, page, signal), enabled);

export const useReviewMarks = (filters: { websiteId?: string; assignee?: string; page?: number }) =>
  useFixQuery(`marks|${JSON.stringify(filters)}`, (signal) => listReviewMarks(filters, signal));

export const useProblemFix = (source: ProblemSource, id: string, enabled: boolean) =>
  useFixQuery<FixRecommendation>(`fix|${source}|${id}`, () => getFixRecommendation(source, id), enabled);

/** Evidence on the fix page comes from the problem's own data (BE-PROB-001), not from the fix payload. */
export const useProblemEvidence = (source: ProblemSource, id: string, enabled: boolean) =>
  useFixQuery<ProblemDetail>(`problem|${source}|${id}`, () => getProblemDetail(source, id), enabled);

/** Activity, newest first, appended page by page ("Show more"). Reset whenever the fix cache is invalidated. */
export function useFixActivity(source: ProblemSource, id: string, enabled: boolean) {
  const [items, setItems] = useState<FixActivity[]>([]);
  const [page, setPage] = useState(1);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    const bump = () => { setPage(1); setVersion((v) => v + 1); };
    listeners.add(bump);
    return () => { listeners.delete(bump); };
  }, []);

  useEffect(() => {
    if (!enabled) return;
    let live = true;
    setLoading(true);
    setError(null);
    listFixActivity(source, id, page)
      .then((p) => {
        if (!live) return;
        setItems((cur) => (page === 1 ? p.items : [...cur, ...p.items]));
        setTotal(p.totalCount);
      })
      .catch((e) => { if (live) setError(e); })
      .finally(() => { if (live) setLoading(false); });
    return () => { live = false; };
  }, [source, id, page, enabled, version]);

  const showMore = useCallback(() => setPage((p) => p + 1), []);
  return { items, loading, error, hasMore: items.length < total, showMore };
}

/** True once `active` has been true for `ms` (used for "Preparing suggested fix…" after one second). */
export function useAfterDelay(active: boolean, ms: number): boolean {
  const [late, setLate] = useState(false);
  useEffect(() => {
    if (!active) { setLate(false); return; }
    const t = window.setTimeout(() => setLate(true), ms);
    return () => window.clearTimeout(t);
  }, [active, ms]);
  return late;
}

/** `assignedToMe` for the nav badge; refreshed on window focus, every 5 minutes and after review changes. */
export function useFixAssignedCount(orgId: string | undefined): number {
  const [count, setCount] = useState(0);
  useEffect(() => {
    if (!orgId) return;
    let live = true;
    const load = () => {
      getFixCenterSummary()
        .then((s) => { if (live) setCount(s.assignedToMe); })
        .catch(() => undefined); // the badge is a convenience; errors stay on the Fix Center page
    };
    load();
    const timer = window.setInterval(load, 5 * 60_000);
    window.addEventListener('focus', load);
    listeners.add(load);
    return () => {
      live = false;
      window.clearInterval(timer);
      window.removeEventListener('focus', load);
      listeners.delete(load);
    };
  }, [orgId]);
  return count;
}

/** Small debounce for the search box (300 ms in the story). */
export function useDebouncedValue<T>(value: T, ms = 300): T {
  const [v, setV] = useState(value);
  useEffect(() => {
    const t = window.setTimeout(() => setV(value), ms);
    return () => window.clearTimeout(t);
  }, [value, ms]);
  return v;
}
