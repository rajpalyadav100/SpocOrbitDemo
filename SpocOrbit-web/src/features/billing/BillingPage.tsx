import { useCallback, useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchPlans, fetchCurrentPlan, fetchUsage, fetchOnPageUsage } from './billingSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import {
  Accessibility, Calendar, ChartColumn, CodeXml, Cpu, CreditCard, Database, Download, FileText, Gauge, Globe, House,
  Layers, Link2, Repeat, Users, Zap,
} from '../../components/icons';
import type { IconComponent } from '../../components/icons';
import { showToast, ToastRegion } from '../../components/Toast';
import { UpgradeButton } from './UpgradeButton';
import { UpgradeDialog } from './UpgradeDialog';
import { CheckoutReturnBanner } from './CheckoutReturnBanner';
import { CancelPlanDialog } from './CancelPlanDialog';
import { ReactivatePlanDialog } from './ReactivatePlanDialog';
import { FEATURE_ORDER, allowanceText, dateText, isHigherPlan, isPerWebsiteAllowance, labelFor, limitText, priceText, usageView } from './billingLib';
import type { Plan, SubscriptionChangeResult, UsageItem } from '../../types/billing';
import { DASHBOARD_PATH } from '../../routes/paths';

// FE-UI-015: decorative row icons only; unknown codes fall back to Layers. Never affects values or order.
const FEATURE_ICONS: Record<string, IconComponent> = {
  max_websites: Globe,
  max_pages_per_website: FileText,
  max_team_members: Users,
  monthly_scans: Zap,
  api_access: CodeXml,
  accessibility_scan: Accessibility,
  audit_retention_days: Database,
  crawl_frequency_daily: Calendar,
  onpage_ai_credits: Cpu,
  onpage_cms_changes_per_month: Repeat,
  onpage_cms_integration: Link2,
  onpage_performance_pages: Gauge,
  onpage_report_exports_per_month: Download,
  onpage_reports_per_month: ChartColumn,
  onpage_pages_per_month: FileText, // GAP-14
  onpage_keyword_mappings: Link2, // GAP-14
};

// GAP-19: keeps the checkout value typed as the banner's union once it is stored in state.
const isCheckoutResult = (v: string | null): v is 'success' | 'cancelled' => v === 'success' || v === 'cancelled';

export function BillingPage() {
  const dispatch = useAppDispatch();
  const { plans, current, usage, onPageUsage, status, error, currentError, usageError } = useAppSelector((s) => s.billing);
  const isOwner = useAppSelector((s) => s.auth.user?.roles ?? []).includes('Owner');
  // BILL-XXX-FE: a workspace switch must not keep showing the previous organization's subscription.
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);

  // FE-FIX-BILL-001: the return URL is read once and then removed, so a refresh doesn't replay it. It never changes the plan.
  const [params, setParams] = useSearchParams();
  const [returned, setReturned] = useState(() => {
    const checkout = params.get('checkout');
    return isCheckoutResult(checkout) ? { checkout, session: params.get('session') } : null;
  });
  const [dialogPlan, setDialogPlan] = useState<Plan | null>(null);
  // BILL-XXX-FE: cancel / resume confirmation; focus moves to the plan status once the trigger button is gone.
  const [subDialog, setSubDialog] = useState<'cancel' | 'reactivate' | null>(null);
  const [focusStatus, setFocusStatus] = useState(false);
  const statusRef = useRef<HTMLDivElement>(null);

  const refreshAll = useCallback(() => {
    void dispatch(fetchPlans());
    void dispatch(fetchCurrentPlan());
    void dispatch(fetchUsage());
    void dispatch(fetchOnPageUsage()); // GAP-14
  }, [dispatch]);

  useEffect(() => {
    refreshAll();
  }, [refreshAll, orgId]);

  // BILL-XXX-FE (FE-07): renewal, expiry or a provider event may change the plan while the tab is in the background.
  useEffect(() => {
    const onVisible = () => {
      if (document.visibilityState === 'visible') refreshAll();
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => document.removeEventListener('visibilitychange', onVisible);
  }, [refreshAll]);

  // Runs after the dialog unmounted (its cleanup returns focus to the old trigger first).
  useEffect(() => {
    if (!focusStatus) return;
    statusRef.current?.focus();
    setFocusStatus(false);
  }, [focusStatus]);

  useEffect(() => {
    if (returned) setParams({}, { replace: true });
    // eslint-disable-next-line react-hooks/exhaustive-deps -- run once on mount
  }, []);

  const onCompleted = useCallback(() => {
    refreshAll();
    showToast('Your plan has been upgraded.');
  }, [refreshAll]);

  const finishChange = (message: string) => {
    setSubDialog(null);
    setFocusStatus(true);
    refreshAll();
    showToast(message, 6000, 'success');
  };

  const onCancelled = (r: SubscriptionChangeResult) => {
    const until = dateText(r.accessThroughAt ?? r.effectiveAt);
    finishChange(r.cancelAtPeriodEnd
      ? `Cancellation scheduled. You keep ${current?.plan.name ?? 'your plan'}${until ? ` until ${until}` : ' until the end of the billing period'}.`
      : 'Your subscription has been cancelled.');
  };

  const onReactivated = () => finishChange(current ? `Your ${current.plan.name} plan has been resumed.` : 'Your plan has been resumed.');

  const scheduled = !!current?.cancelAtPeriodEnd;
  // BILL-XXX: canCancel / canResume describe the subscription only; the server also enforces Owner (403 OWNER_REQUIRED).
  const canManage = current?.canManageBilling ?? isOwner;
  const showCancel = canManage && !!current?.canCancel && !scheduled;
  const showResume = canManage && !!current?.canReactivate && scheduled;
  const accessUntil = dateText(current?.accessThroughAt);
  const cancelsOn = dateText(current?.cancellationEffectiveAt);
  const ended = current?.lastEndedSubscription ?? null;
  const refreshError = currentError ?? usageError;

  const currentCode = current?.plan.code;
  const hasHigherPlan = !!current && plans.some((p) => isHigherPlan(p, current.plan));

  // Union of feature codes across plans, in a stable, friendly order.
  const featureCodes = Array.from(new Set(plans.flatMap((p) => p.features.map((f) => f.featureCode))))
    .sort((a, b) => {
      const ia = FEATURE_ORDER.indexOf(a);
      const ib = FEATURE_ORDER.indexOf(b);
      return (ia === -1 ? 99 : ia) - (ib === -1 ? 99 : ib);
    });

  const featureOf = (plan: Plan, code: string) => plan.features.find((f) => f.featureCode === code);

  // GAP-14: On-Page metered features get their own section (with the reset date), so they are not repeated in the general list.
  // If the On-Page request failed they stay in the general list.
  const onPageItems = onPageUsage?.items ?? [];
  const onPageCodes = new Set(onPageItems.map((it) => it.featureCode));
  const showUsage = (!!usage && usage.items.length > 0) || onPageItems.length > 0;
  // FE-CRAWL-LIMIT-001: pages per website is a per-crawl allowance, so it is kept apart from period usage (e.g. scans / month).
  const periodItems = usage?.items.filter((it) => !isPerWebsiteAllowance(it) && !onPageCodes.has(it.featureCode)) ?? [];
  const allowanceItems = usage?.items.filter(isPerWebsiteAllowance) ?? [];

  return (
    <div className="so-bill">
      <ToastRegion />
      <div className="so-prob-crumbs">
        <House size={16} />
        <Breadcrumbs items={[{ label: 'Home', to: DASHBOARD_PATH }, { label: 'Account' }, { label: 'Plans & billing' }]} />
      </div>
      <PageHeader
        icon={<CreditCard size={26} />}
        title="Plans & billing"
        description="Choose the plan that fits your team. Prices and limits are managed centrally and may change."
      />

      {returned && (
        <CheckoutReturnBanner
          key={returned.session ?? returned.checkout}
          checkout={returned.checkout}
          sessionId={returned.session}
          onCompleted={onCompleted}
          onRefresh={refreshAll}
          onTryAgain={() => setReturned(null)}
        />
      )}

      {/* Current-plan indicator */}
      {current && (
        <Card className="so-bill__current">
          <div className="so-currentplan">
            <div>
              <div className="so-text-muted so-small">Current plan</div>
              <div className="so-bill__plan-line" ref={statusRef} tabIndex={-1}>
                <span className="so-currentplan__name">{current.plan.name}</span>
                <span className={`so-bill__status so-bill__status--${current.status.toLowerCase()}`}>
                  <span className="visually-hidden">Status: </span>{current.status}
                </span>
                {scheduled && <span className="so-bill__status so-bill__status--scheduled">Cancellation scheduled</span>}
              </div>
              {scheduled ? (
                <div className="so-text-muted so-small">
                  {[accessUntil && `Paid access until ${accessUntil}`, cancelsOn && `Cancels on ${cancelsOn}`].filter(Boolean).join(' · ')
                    || 'Cancels at the end of the billing period'}
                </div>
              ) : current.currentPeriodEnd && (
                <div className="so-text-muted so-small">renews {new Date(current.currentPeriodEnd).toLocaleDateString()}</div>
              )}
              {!canManage && current.plan.monthlyPrice > 0 && (
                <div className="so-text-muted so-small">Only the workspace owner can manage this subscription.</div>
              )}
            </div>
            {(showCancel || showResume) && (
              <div className="so-bill__actions">
                {showCancel && <Button type="button" className="so-bill__cancel" onClick={() => setSubDialog('cancel')}>Cancel plan</Button>}
                {showResume && <Button type="button" variant="primary" onClick={() => setSubDialog('reactivate')}>Resume plan</Button>}
              </div>
            )}
            <div className="so-currentplan__price">{priceText(current.plan)}<span className="so-per">/mo</span></div>
          </div>
        </Card>
      )}

      {/* BILL-XXX-FE (FE-05): the plan shown above is the backend's fallback; the FE never works it out. */}
      {ended && (
        <Card>
          <Alert variant="info">
            Your {ended.planName} subscription ended on {dateText(ended.endedAt)}. Your organization is now on the {ended.fallbackPlanName} plan.
            Existing websites, members and data were kept; anything above the new limits is marked as over limit.
          </Alert>
        </Card>
      )}

      {error && <Card><Alert variant="error">{error}</Alert></Card>}
      {/* BILL-XXX-FE (FE-11): a refresh failure keeps the last loaded details visible. */}
      {refreshError && !error && (
        <Card>
          <Alert variant="error">
            <div>Couldn&apos;t refresh your subscription or usage. {refreshError}</div>
            <Button type="button" className="so-btn--sm" onClick={refreshAll}>Retry</Button>
          </Alert>
        </Card>
      )}
      {status === 'loading' && plans.length === 0 && (
        <Card><div className="so-skeleton" role="status" aria-label="Loading plans" /></Card>
      )}

      {/* Plan comparison (FE-FIX-BILL-001: real table, one row per plan, stacked cards on narrow screens) */}
      <div className={`so-bill__grid${showUsage && plans.length > 0 ? ' so-bill__grid--split' : ''}`}>
      {plans.length > 0 && (
        <Card className="so-bill__plans">
          {!isOwner && hasHigherPlan && <p className="so-text-muted so-small">Only the workspace owner can change the plan.</p>}
          <div className="so-table-scroll">
            <table className="so-plantable" id="plans">
              <caption>Compare plans</caption>
              <thead>
                <tr>
                  <th scope="col" className="so-plantable__corner"><span className="visually-hidden">Feature</span></th>
                  {plans.map((p) => {
                    const isCurrent = p.code === currentCode;
                    return (
                      <th key={p.id} scope="col" className="so-plantable__plan">
                        <div className={`so-plancol${isCurrent ? ' so-plancol--current' : ''}`}>
                          {isCurrent && <span className="so-plancol__badge">Current</span>}
                          <div className="so-plancol__name">{p.name}</div>
                          <div className="so-plancol__price">{priceText(p)}<span className="so-per">/mo</span></div>
                          {isCurrent && <Button type="button" disabled>Current plan</Button>}
                          {!isCurrent && isOwner && current && isHigherPlan(p, current.plan) && (
                            <UpgradeButton plan={p} onUpgrade={setDialogPlan} />
                          )}
                        </div>
                      </th>
                    );
                  })}
                </tr>
              </thead>
              <tbody>
                {featureCodes.map((code) => (
                  <tr key={code}>
                    <th scope="row" className="so-plangrid__feature">
                      <span className="so-bill__feat">
                        <FeatureIcon code={code} />
                        {labelFor(code)}
                      </span>
                    </th>
                    {plans.map((p) => (
                      <td
                        key={p.id}
                        className={`so-plangrid__cell${p.code === currentCode ? ' so-plangrid__cell--current' : ''}`}
                        data-label={p.name}
                      >
                        {limitText(featureOf(p, code))}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}

      {/* Current usage + remaining quota (DG-BILL-002) */}
      {showUsage && (
        <Card className="so-bill__usage">
          {periodItems.length > 0 && <h3 className="so-card__title">Usage this period</h3>}
          {periodItems.length > 0 && (
          <div className="so-usagegrid">
            {periodItems.map((it: UsageItem) => <UsageMeter key={it.featureCode} it={it} />)}
          </div>
          )}
          {onPageItems.length > 0 && (
            <section aria-labelledby="so-bill-onpage-h" className="so-bill__allowances">
              <h3 id="so-bill-onpage-h" className="so-card__title">On-Page usage</h3>
              <div className="so-usagegrid">
                {onPageItems.map((it) => (
                  <UsageMeter key={it.featureCode} it={it} resetsOn={it.period === 'month' ? dateText(it.resetsAt) : null} />
                ))}
              </div>
            </section>
          )}
          {allowanceItems.length > 0 && (
            <section aria-labelledby="so-bill-allow-h" className="so-bill__allowances">
              <h3 id="so-bill-allow-h" className="so-card__title">Plan allowances</h3>
              <div className="so-usagegrid">
                {allowanceItems.map((it) => (
                  <div key={it.featureCode} className="so-usage">
                    <div className="so-usage__label">{labelFor(it.featureCode)}</div>
                    <div className="so-bill__allow-value">{allowanceText(it)}</div>
                    <div className="so-text-muted so-small">Applies to each crawl of each website. Pages fetched are shown with every crawl result.</div>
                  </div>
                ))}
              </div>
            </section>
          )}
        </Card>
      )}
      </div>

      {dialogPlan && (
        <UpgradeDialog
          plan={dialogPlan}
          onClose={() => setDialogPlan(null)}
          onStale={refreshAll}
          onVerified={(sessionId) => {
            setDialogPlan(null);
            setReturned({ checkout: 'success', session: sessionId });
          }}
        />
      )}

      {current && subDialog === 'cancel' && (
        <CancelPlanDialog current={current} onClose={() => setSubDialog(null)} onStale={refreshAll} onDone={onCancelled} />
      )}
      {current && subDialog === 'reactivate' && (
        <ReactivatePlanDialog current={current} onClose={() => setSubDialog(null)} onStale={refreshAll} onDone={onReactivated} />
      )}
    </div>
  );
}

function FeatureIcon({ code }: { code: string }) {
  const Icon = FEATURE_ICONS[code] ?? Layers;
  return <span className="so-bill__feat-icon" aria-hidden="true"><Icon size={16} /></span>;
}

/**
 * BILL-XXX-FE (FE-08): one usage bar from backend values; remaining is never negative and usage over a downgraded limit is shown,
 * not hidden. GAP-14: `resetsOn` adds the next reset date for monthly On-Page items.
 */
function UsageMeter({ it, resetsOn }: { it: UsageItem; resetsOn?: string | null }) {
  const v = usageView(it);
  return (
    <div className="so-usage">
      <div className="so-usage__label">{labelFor(it.featureCode)}</div>
      <div
        className="so-usage__bar"
        role="progressbar"
        aria-label={labelFor(it.featureCode)}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={v.pct}
      >
        <div
          className={`so-usage__fill${it.limitReached || v.overLimit ? ' so-usage__fill--full' : ''}`}
          style={{ width: `${v.pct}%` }}
        />
      </div>
      <div className="so-text-muted so-small">
        {v.notIncluded ? 'Not included' : (
          <>
            {it.used.toLocaleString()} / {it.limit === null ? '∞' : it.limit.toLocaleString()}
            {it.limit !== null && !it.limitReached && !v.overLimit ? ` · ${(v.remaining ?? 0).toLocaleString()} left` : ''}
          </>
        )}
      </div>
      {resetsOn && <div className="so-text-muted so-small">Resets {resetsOn}</div>}
      {v.overLimit ? (
        <div className="so-usage__warn so-usage__warn--over">
          Over limit by {v.overBy.toLocaleString()} — existing items are kept; new ones are blocked. <a href="#plans">Upgrade</a>
        </div>
      ) : it.limitReached && (
        <div className="so-usage__warn">Limit reached — <a href="#plans">upgrade to add more</a></div>
      )}
    </div>
  );
}
