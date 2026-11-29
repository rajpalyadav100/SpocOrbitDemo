import { useCallback, useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { toErrorMessage } from '../../api/client';
import { getCrawlJob, getCrawlPostRuns } from '../../api/crawlApi';
import { getTechnicalSummary } from '../../api/technicalSeoApi';
import { fetchWebsites } from '../websites/websitesSlice';
import { isGuid } from '../problems/lib/problemSearch';

// DG-ON-001-FE: page-local data hooks (no Redux slice; websites come from the existing slice).

/** Selected website, kept in `?websiteId=`. Falls back to the first website and writes it to the URL. */
export function useSelectedWebsite() {
  const dispatch = useAppDispatch();
  const { items: websites, status, error } = useAppSelector((s) => s.websites);
  const [params, setParams] = useSearchParams();

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  const fromUrl = params.get('websiteId');
  const match = isGuid(fromUrl) ? websites.find((w) => w.id.toLowerCase() === fromUrl.toLowerCase()) : undefined;
  const website = match ?? websites[0];

  useEffect(() => {
    if (website && fromUrl !== website.id) setParams({ websiteId: website.id }, { replace: true });
  }, [website, fromUrl, setParams]);

  const selectWebsite = useCallback((id: string) => setParams({ websiteId: id }), [setParams]);
  const reloadWebsites = useCallback(() => void dispatch(fetchWebsites()), [dispatch]);

  return { websites, status, error, website, selectWebsite, reloadWebsites };
}

/**
 * DG-ON-002: persisted counts / progress of one crawl job (GET jobs/{id}). Same contract as `useWebsiteData`
 * (stale responses dropped, `reload(true)` = silent poll), keyed by website and job.
 */
export function useCrawlJobDetail(websiteId: string | undefined, jobId: string | undefined) {
  return useJobData(websiteId, jobId, getCrawlJob);
}

/** GAP-08: the job's automatic post-crawl analyses (GET jobs/{id}/post-runs). Same contract as `useCrawlJobDetail`. */
export function useCrawlPostRuns(websiteId: string | undefined, jobId: string | undefined) {
  return useJobData(websiteId, jobId, getCrawlPostRuns);
}

/** Design gap 1: the Technical SEO summary of one audit (crawl job), used for the Crawl & Discovery indexability panel. */
export function useTechnicalAuditSummary(websiteId: string | undefined, auditId: string | undefined) {
  return useJobData(websiteId, auditId, getTechnicalSummary);
}

/** Loads one crawl job's data; stale responses are dropped and `reload(true)` polls silently. `fetcher` must be module-level. */
function useJobData<T>(websiteId: string | undefined, jobId: string | undefined, fetcher: (websiteId: string, jobId: string) => Promise<T>) {
  const [state, setState] = useState<{ data: T | null; loading: boolean; error: string | null }>({ data: null, loading: false, error: null });
  const seq = useRef(0);

  const reload = useCallback(
    (silent = false) => {
      if (!websiteId || !jobId) return;
      const n = ++seq.current;
      if (!silent) setState((s) => ({ ...s, loading: true, error: null }));
      fetcher(websiteId, jobId)
        .then((data) => {
          if (n === seq.current) setState({ data, loading: false, error: null });
        })
        .catch((e) => {
          if (n !== seq.current) return;
          setState((s) => (silent ? s : { ...s, loading: false, error: toErrorMessage(e) }));
        });
    },
    [websiteId, jobId, fetcher],
  );

  useEffect(() => {
    setState({ data: null, loading: !!(websiteId && jobId), error: null });
    reload();
    return () => {
      seq.current++;
    };
  }, [reload, websiteId, jobId]);

  return { ...state, reload };
}

/**
 * Loads data for one website. Stale responses are dropped. `reload(true)` refetches silently
 * (no loading flag, errors ignored) for polling. `fetcher` must be a stable (module-level) function.
 */
export function useWebsiteData<T>(websiteId: string | undefined, fetcher: (websiteId: string) => Promise<T>) {
  const [state, setState] = useState<{ data: T | null; loading: boolean; error: string | null }>({ data: null, loading: !!websiteId, error: null });
  const seq = useRef(0);

  const reload = useCallback(
    (silent = false) => {
      if (!websiteId) return;
      const n = ++seq.current;
      if (!silent) setState((s) => ({ ...s, loading: true, error: null }));
      fetcher(websiteId)
        .then((data) => {
          if (n === seq.current) setState({ data, loading: false, error: null });
        })
        .catch((e) => {
          if (n !== seq.current) return;
          setState((s) => (silent ? s : { ...s, loading: false, error: toErrorMessage(e) }));
        });
    },
    [websiteId, fetcher],
  );

  useEffect(() => {
    setState({ data: null, loading: !!websiteId, error: null });
    reload();
    return () => {
      seq.current++;
    };
  }, [reload, websiteId]);

  return { ...state, reload };
}
