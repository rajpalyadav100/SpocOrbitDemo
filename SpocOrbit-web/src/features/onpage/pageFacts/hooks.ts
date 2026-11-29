import { useCallback, useEffect, useRef, useState } from 'react';
import { toErrorMessage } from '../../../api/client';

// DG-ON-003: page-local request hooks (no Redux slice).

/** Value that follows `value` after `delayMs` of quiet (search box -> API). */
export function useDebouncedValue<T>(value: T, delayMs = 300): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const t = setTimeout(() => setDebounced(value), delayMs);
    return () => clearTimeout(t);
  }, [value, delayMs]);
  return debounced;
}

/**
 * Runs `run` whenever `key` changes (null = nothing to load). Stale responses are dropped, so only the latest request
 * lands. `reload(true)` refetches silently (polling). `keepPrevious` keeps the old rows on screen while a new page loads.
 */
export function useRequest<T>(key: string | null, run: (signal: AbortSignal) => Promise<T>, keepPrevious = false) {
  const [state, setState] = useState<{ data: T | null; loading: boolean; error: string | null }>({ data: null, loading: key !== null, error: null });
  const seq = useRef(0);
  const runRef = useRef(run);
  // DG-ON-007: a new request or an unmount aborts the previous one, so obsolete requests are cancelled and not only ignored.
  const abort = useRef<AbortController | null>(null);
  useEffect(() => {
    runRef.current = run;
  });

  const reload = useCallback(
    (silent = false) => {
      if (key === null) return;
      const n = ++seq.current;
      abort.current?.abort();
      const ctrl = new AbortController();
      abort.current = ctrl;
      if (!silent) setState((s) => ({ ...s, loading: true, error: null }));
      runRef.current(ctrl.signal)
        .then((data) => {
          if (n === seq.current) setState({ data, loading: false, error: null });
        })
        .catch((e) => {
          if (n !== seq.current) return;
          setState((s) => (silent ? s : { ...s, loading: false, error: toErrorMessage(e) }));
        });
    },
    [key],
  );

  useEffect(() => {
    setState((s) => ({ data: keepPrevious ? s.data : null, loading: key !== null, error: null }));
    reload();
    return () => {
      seq.current++;
      abort.current?.abort();
    };
    // keepPrevious is a constant per call site.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [reload, key]);

  return { ...state, reload };
}
