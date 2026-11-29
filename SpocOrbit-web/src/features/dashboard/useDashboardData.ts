import { useCallback, useEffect, useMemo, useState } from 'react';
import axios from 'axios';
import { useAppSelector } from '../../app/hooks';
import { toErrorMessage } from '../../api/client';
import { listWebsites } from '../../api/websitesApi';
import {
  getDashboardHealth, getDashboardPlanName, getDashboardProblems, getDashboardScans, getDashboardTrend,
} from '../../api/dashboardApi';
import type { Website } from '../../types/website';
import type { ProblemOverview } from '../../types/problems';
import type {
  DashboardRange, DashboardScans, DashboardTrendPoint, DashboardWebsiteHealth, WidgetState,
} from '../../types/dashboard';

export interface DashboardData {
  websites: WidgetState<Website[]>;
  plan: WidgetState<string>;
  problems: WidgetState<ProblemOverview>;
  scans: WidgetState<DashboardScans | null>;
  health: WidgetState<DashboardWebsiteHealth[] | null>;
  trend: WidgetState<DashboardTrendPoint[] | null>;
}

type Key = keyof DashboardData;
type Payload<K extends Key> = NonNullable<DashboardData[K]['data']> | null;

const loading = { status: 'loading', data: null, error: null } as const;
const initial = (): DashboardData => ({
  websites: loading, plan: loading, problems: loading, scans: loading, health: loading, trend: loading,
});

function isStale(err: unknown): boolean {
  return axios.isCancel(err) || (err instanceof DOMException && err.name === 'AbortError');
}

function failure(err: unknown): WidgetState<never> {
  const code = axios.isAxiosError(err) ? err.response?.status : undefined;
  const status = code === 403 ? 'forbidden' : code === 402 ? 'upgrade' : 'error';
  return { status, data: null, error: toErrorMessage(err) };
}

/**
 * FE-DASH-001: loads every dashboard section independently, so one failing widget never blanks the rest.
 * Organization or date-range changes abort the previous requests and their late results are ignored.
 */
export function useDashboardData(range: DashboardRange) {
  const orgId = useAppSelector((s) => s.auth.user?.organizationId ?? null);
  const [data, setData] = useState<DashboardData>(initial);
  const [nonce, setNonce] = useState(0);

  const load = useCallback(<K extends Key>(key: K, loader: () => Promise<Payload<K>>, signal: AbortSignal) => {
    setData((d) => ({ ...d, [key]: loading }) as DashboardData);
    loader().then(
      (value) => {
        if (!signal.aborted) setData((d) => ({ ...d, [key]: { status: 'ready', data: value, error: null } }) as DashboardData);
      },
      (err: unknown) => {
        if (!signal.aborted && !isStale(err)) setData((d) => ({ ...d, [key]: failure(err) }) as DashboardData);
      },
    );
  }, []);

  // Organization-wide sections.
  useEffect(() => {
    const ctrl = new AbortController();
    load('websites', () => listWebsites(false), ctrl.signal);
    load('plan', getDashboardPlanName, ctrl.signal);
    load('problems', () => getDashboardProblems(ctrl.signal), ctrl.signal);
    return () => ctrl.abort();
  }, [orgId, nonce, load]);

  const websites = data.websites.status === 'ready' ? data.websites.data : null;

  // Per-website sections that do not depend on the date range.
  useEffect(() => {
    if (!websites) return undefined;
    const ctrl = new AbortController();
    load('scans', () => getDashboardScans(websites, ctrl.signal), ctrl.signal);
    load('health', () => getDashboardHealth(websites, ctrl.signal), ctrl.signal);
    return () => ctrl.abort();
  }, [websites, load]);

  // Date-dependent sections.
  useEffect(() => {
    if (!websites) return undefined;
    const ctrl = new AbortController();
    load('trend', () => getDashboardTrend(websites, range, ctrl.signal), ctrl.signal);
    return () => ctrl.abort();
  }, [websites, range, load]);

  const retry = useCallback(() => {
    setData(initial());
    setNonce((n) => n + 1);
  }, []);

  // If the website list itself failed, the per-website sections cannot load: show that failure instead of a skeleton forever.
  const resolved = useMemo<DashboardData>(() => {
    const w = data.websites;
    if (w.status === 'loading' || w.status === 'ready') return data;
    const blocked = { status: w.status, data: null, error: w.error } as const;
    return {
      ...data,
      scans: data.scans.status === 'loading' ? blocked : data.scans,
      health: data.health.status === 'loading' ? blocked : data.health,
      trend: data.trend.status === 'loading' ? blocked : data.trend,
    };
  }, [data]);

  return { data: resolved, retry };
}
