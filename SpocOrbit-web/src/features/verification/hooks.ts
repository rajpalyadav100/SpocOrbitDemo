import { useCallback, useEffect, useState } from 'react';
import { getVerificationHistory, getVerificationRun, getVerificationSupport } from '../../api/verificationApi';
import type { ProblemSource } from '../../types/problems';
import type { VerificationRun, VerificationSupport } from '../../types/verification';
import { isFinalRun } from '../../types/verification';
import { invalidateFixCache } from '../fixes/hooks';
import { invalidateProblemCache } from '../problems/hooks';
import { GIVE_UP_AFTER_MS, pollInterval } from './lib';

// DG-FIX-002 FE: page-local hooks (no data-fetching library, no Redux slice).

const MAX_POLL_FAILURES = 3;

/** After a final result: fix page, review marks, activity, problem list and summary all refetch. */
export function invalidateAfterVerification(): void {
  invalidateFixCache();
  invalidateProblemCache();
}

export function useVerificationSupport(source: ProblemSource, findingId: string) {
  const [data, setData] = useState<VerificationSupport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [version, setVersion] = useState(0);

  useEffect(() => {
    const ctrl = new AbortController();
    setLoading(true);
    setError(null);
    getVerificationSupport(source, findingId, ctrl.signal)
      .then((s) => { if (!ctrl.signal.aborted) setData(s); })
      .catch((e) => { if (!ctrl.signal.aborted) setError(e); })
      .finally(() => { if (!ctrl.signal.aborted) setLoading(false); });
    return () => ctrl.abort();
  }, [source, findingId, version]);

  const reload = useCallback(() => setVersion((v) => v + 1), []);
  return { data, loading, error, reload };
}

/**
 * Polls one run until it is final: one request in flight, 2 s then 5 s, paused while the tab is hidden (immediate refetch
 * when visible again), 3 silent retries with back-off, then `lost`. `recheck()` refetches without starting a new run.
 */
export function useVerificationRun(runId: string | null) {
  const [run, setRun] = useState<VerificationRun | null>(null);
  const [lost, setLost] = useState(false);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    setRun(null);
    setLost(false);
    if (!runId) return;

    let cancelled = false;
    let inFlight = false;
    let failures = 0;
    let timer: ReturnType<typeof setTimeout> | undefined;
    const started = Date.now();
    const ctrl = new AbortController();

    const schedule = (ms: number) => {
      clearTimeout(timer);
      timer = setTimeout(poll, ms);
    };

    async function poll() {
      if (cancelled || inFlight || document.hidden) return;
      inFlight = true;
      try {
        const r = await getVerificationRun(runId!, ctrl.signal);
        if (cancelled) return;
        failures = 0;
        setLost(false);
        setRun(r);
        if (isFinalRun(r)) return;
        if (Date.now() - started > GIVE_UP_AFTER_MS) { setLost(true); return; }
        schedule(pollInterval(Date.now() - started));
      } catch {
        if (cancelled) return;
        failures += 1;
        if (failures > MAX_POLL_FAILURES) { setLost(true); return; }
        schedule(1000 * 2 ** failures);
      } finally {
        inFlight = false;
      }
    }

    const onVisibility = () => {
      if (document.hidden) clearTimeout(timer);
      else { clearTimeout(timer); void poll(); }
    };
    document.addEventListener('visibilitychange', onVisibility);
    void poll();

    return () => {
      cancelled = true;
      ctrl.abort();
      clearTimeout(timer);
      document.removeEventListener('visibilitychange', onVisibility);
    };
  }, [runId, attempt]);

  const recheck = useCallback(() => setAttempt((n) => n + 1), []);
  return { run, lost, recheck };
}

/** Runs, newest first, appended page by page; restarts from page 1 whenever `version` changes. */
export function useVerificationHistory(source: ProblemSource, findingId: string, enabled: boolean, version: number) {
  const [items, setItems] = useState<VerificationRun[]>([]);
  const [page, setPage] = useState(1);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => { setPage(1); }, [version, source, findingId]);

  useEffect(() => {
    if (!enabled) return;
    let live = true;
    setLoading(true);
    setError(null);
    getVerificationHistory(source, findingId, page)
      .then((p) => {
        if (!live) return;
        setItems((cur) => (page === 1 ? p.items : [...cur, ...p.items]));
        setTotal(p.totalCount);
      })
      .catch((e) => { if (live) setError(e); })
      .finally(() => { if (live) setLoading(false); });
    return () => { live = false; };
  }, [source, findingId, page, enabled, version]);

  const showMore = useCallback(() => setPage((p) => p + 1), []);
  return { items, loading, error, hasMore: items.length < total, showMore };
}
