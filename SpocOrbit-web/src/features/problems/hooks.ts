import { useCallback, useEffect, useRef, useState } from 'react';
import axios from 'axios';
import { getActiveOrganization } from '../../api/client';
import { getProblemDashboard, getProblemFilterOptions, getProblemOverview } from '../../api/problemsApi';
import type { ProblemDashboardResponse, ProblemFilterOptions, ProblemFilters, ProblemOverview } from '../../types/problems';
import { toApiFilters, maxPage, type ProblemQuery } from './lib/problemSearch';

// DG-PROB-001 FE: small page-local fetch helpers (the repo has no data-fetching library and Problems
// must not get a Redux slice). Cache entries are keyed by organization so a workspace switch never reuses them.

const LIST_TTL_MS = 60_000;
const OPTIONS_TTL_MS = 5 * 60_000;

interface Entry<T> { at: number; value: T }
const listCache = new Map<string, Entry<ProblemDashboardResponse>>();
let optionsCache: { org: string | null; entry: Entry<ProblemFilterOptions> } | null = null;

const listKey = (filters: ProblemFilters) => `${getActiveOrganization() ?? ''}|${JSON.stringify(filters)}`;
const fresh = <T,>(e: Entry<T> | undefined, ttl: number): e is Entry<T> => !!e && Date.now() - e.at < ttl;

/** Drops cached problem data (after a new scan or an explicit refresh). */
export function invalidateProblemCache(): void {
  listCache.clear();
  optionsCache = null;
}

export const isAbort = (e: unknown): boolean => axios.isCancel(e);
export const httpStatus = (e: unknown): number | undefined => (e as { response?: { status?: number } })?.response?.status;

/** Narrow-screen switch (`matchMedia` is missing in jsdom, where it is treated as "no match"). */
export function useMediaQuery(query: string): boolean {
  const get = () => (typeof window !== 'undefined' && typeof window.matchMedia === 'function' ? window.matchMedia(query).matches : false);
  const [matches, setMatches] = useState(get);
  useEffect(() => {
    if (typeof window.matchMedia !== 'function') return;
    const mql = window.matchMedia(query);
    const onChange = () => setMatches(mql.matches);
    onChange();
    mql.addEventListener('change', onChange);
    return () => mql.removeEventListener('change', onChange);
  }, [query]);
  return matches;
}

/**
 * The problem table's data. The previous page stays in `data` while the next one loads, an in-flight request is
 * aborted when the filters change (latest wins), and the next page is fetched when the browser is idle.
 */
export function useProblemList(query: ProblemQuery) {
  const filters = toApiFilters(query);
  const key = listKey(filters);
  const [data, setData] = useState<ProblemDashboardResponse | null>(null);
  const [fetching, setFetching] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [reload, setReload] = useState(0);
  const filtersRef = useRef(filters);
  filtersRef.current = filters;

  useEffect(() => {
    const ctrl = new AbortController();
    const f = filtersRef.current;
    const cached = listCache.get(key);
    setError(null);

    const prefetch = (value: ProblemDashboardResponse) => {
      const next = (f.page ?? 1) + 1;
      if (next > maxPage(value.page.totalCount, f.pageSize ?? query.pageSize)) return;
      const nextFilters = { ...f, page: next };
      const nextKey = listKey(nextFilters);
      if (fresh(listCache.get(nextKey), LIST_TTL_MS)) return;
      const run = () => {
        getProblemDashboard(nextFilters, ctrl.signal)
          .then((v) => listCache.set(nextKey, { at: Date.now(), value: v }))
          .catch(() => undefined); // a failed prefetch is silent; the real request reports its own error
      };
      if (typeof window.requestIdleCallback === 'function') window.requestIdleCallback(run);
      else window.setTimeout(run, 200);
    };

    if (fresh(cached, LIST_TTL_MS)) {
      setData(cached.value);
      setFetching(false);
      prefetch(cached.value);
      return () => ctrl.abort();
    }

    setFetching(true);
    getProblemDashboard(f, ctrl.signal)
      .then((value) => {
        listCache.set(key, { at: Date.now(), value });
        setData(value);
        setFetching(false);
        prefetch(value);
      })
      .catch((e) => {
        if (isAbort(e)) return;
        setError(e);
        setFetching(false);
      });
    return () => ctrl.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, reload]);

  const refresh = useCallback(() => {
    invalidateProblemCache();
    setReload((n) => n + 1);
  }, []);

  return { data, fetching, error, refresh };
}

/** Counts for the cards: same filters as the table, without paging or sort. */
export function useProblemOverview(query: ProblemQuery, reload: number) {
  const filters = toApiFilters(query, false);
  const key = JSON.stringify(filters);
  const [data, setData] = useState<ProblemOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);
  useEffect(() => {
    const ctrl = new AbortController();
    setLoading(true);
    setError(null);
    getProblemOverview(JSON.parse(key) as ProblemFilters, ctrl.signal)
      .then((v) => { setData(v); setLoading(false); })
      .catch((e) => {
        if (isAbort(e)) return;
        setError(e);
        setLoading(false);
      });
    return () => ctrl.abort();
  }, [key, reload]);
  return { data, loading, error };
}

/** Filter options, cached for five minutes per organization. */
export function useProblemFilterOptions() {
  const [options, setOptions] = useState<ProblemFilterOptions | null>(null);
  useEffect(() => {
    const org = getActiveOrganization();
    if (optionsCache && optionsCache.org === org && fresh(optionsCache.entry, OPTIONS_TTL_MS)) {
      setOptions(optionsCache.entry.value);
      return;
    }
    let live = true;
    getProblemFilterOptions()
      .then((v) => {
        optionsCache = { org, entry: { at: Date.now(), value: v } };
        if (live) setOptions(v);
      })
      .catch(() => { if (live) setOptions(null); });
    return () => { live = false; };
  }, []);
  return options;
}

/** New + Regressed from the unfiltered summary, refreshed on window focus and every 5 minutes (nav badge). */
export function useProblemAttentionCount(orgId: string | undefined): number {
  const [count, setCount] = useState(0);
  useEffect(() => {
    if (!orgId) return;
    let live = true;
    const load = () => {
      getProblemOverview({})
        .then((o) => { if (live) setCount((o.byChange.New ?? 0) + (o.byChange.Regressed ?? 0)); })
        .catch(() => undefined); // the badge is a convenience; errors stay on the Problems page
    };
    load();
    const timer = window.setInterval(load, 5 * 60_000);
    window.addEventListener('focus', load);
    return () => {
      live = false;
      window.clearInterval(timer);
      window.removeEventListener('focus', load);
    };
  }, [orgId]);
  return count;
}
