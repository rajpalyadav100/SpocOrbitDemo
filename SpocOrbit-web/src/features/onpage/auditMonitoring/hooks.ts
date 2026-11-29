import { useCallback } from 'react';
import { useSearchParams } from 'react-router-dom';
import { AM_FILTER_KEYS } from './lib';

/**
 * DG-ON-013-F1: website, audit, tab, filters and paging live in the URL (no Context in this repo), so the context survives navigation.
 * `update` merges a patch into the query string; `undefined` removes a key. Changing `tab` drops the filters the previous tab owned.
 */
export function useUrlState() {
  const [params, setParams] = useSearchParams();
  const update = useCallback(
    (patch: Record<string, string | undefined>, replace = false) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        if ('tab' in patch) for (const k of AM_FILTER_KEYS) next.delete(k);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }, { replace }),
    [setParams],
  );
  return { params, update };
}
