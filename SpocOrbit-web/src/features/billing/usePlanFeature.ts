import { useCallback, useContext, useEffect, useSyncExternalStore } from 'react';
import { ReactReduxContext } from 'react-redux';
import type { AppDispatch } from '../../app/store';
import type { CurrentPlan, UsageItem } from '../../types/billing';
import { fetchCurrentPlan, fetchUsage, type BillingState } from './billingSlice';

/**
 * PLAN-FREE-001: plan features backed by a paid third-party service. The Free plan has none of them (backend V088); the backend
 * enforces every one (402), the UI only shows a locked state instead of an action that would fail.
 */
export const PAID_FEATURE = {
  /** AI provider: recommendations, performance explanations, SEO copy suggestions, Off-Page AI. */
  ai: 'onpage_ai_credits',
  /** Google PageSpeed measurements (manual audits, re-audits, post-crawl Page Performance). */
  performance: 'onpage_performance_pages',
  /** Notification and report emails (account emails are never gated). */
  email: 'email_notifications',
} as const;

/** true / false from the current plan; null when the plan is not loaded or the feature is not in its catalogue (nothing is assumed). */
export function planFeatureEnabled(current: CurrentPlan | null | undefined, code: string): boolean | null {
  const f = current?.plan.features.find((x) => x.featureCode.toLowerCase() === code.toLowerCase());
  return f ? f.isEnabled : null;
}

const noSubscribe = () => () => undefined;

/**
 * PLAN-FREE-001: whether the organization's plan includes `code`. Loads the current plan once into the billing slice.
 * `locked` is true only when the plan is known and the feature is off, so a failed plan request never hides a paid feature
 * (the backend still decides). Without a Redux store or billing slice (isolated component tests) the answer is "unknown".
 */
export function usePlanFeature(code: string): { enabled: boolean | null; locked: boolean } {
  const store = useContext(ReactReduxContext)?.store;
  const billing = useSyncExternalStore(
    store ? store.subscribe : noSubscribe,
    () => (store?.getState() as { billing?: BillingState } | undefined)?.billing,
  );
  const status = billing?.currentStatus;
  useEffect(() => {
    if (store && status === 'idle') void (store.dispatch as AppDispatch)(fetchCurrentPlan());
  }, [store, status]);
  const enabled = planFeatureEnabled(billing?.current, code);
  return { enabled, locked: enabled === false };
}

/**
 * The organization's usage of a metered feature (e.g. AI credits) from GET /v1/usage, refreshed on mount so the numbers are
 * current. `usage` is null until loaded, when the request failed or without a store; callers then assume nothing and the
 * backend still decides (402). Call `refresh` after an action that consumed the feature.
 */
export function useFeatureUsage(code: string): { usage: UsageItem | null; refresh: () => void } {
  const store = useContext(ReactReduxContext)?.store;
  const billing = useSyncExternalStore(
    store ? store.subscribe : noSubscribe,
    () => (store?.getState() as { billing?: BillingState } | undefined)?.billing,
  );
  const refresh = useCallback(() => {
    if (store) void (store.dispatch as AppDispatch)(fetchUsage());
  }, [store]);
  useEffect(() => { refresh(); }, [refresh]);
  const usage = billing?.usage?.items.find((x) => x.featureCode.toLowerCase() === code.toLowerCase()) ?? null;
  return { usage, refresh };
}
