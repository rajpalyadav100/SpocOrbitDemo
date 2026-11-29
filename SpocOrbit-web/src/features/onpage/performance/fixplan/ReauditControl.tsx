import { useState } from 'react';
import { Button } from '../../../../components/Button';
import { Dialog } from '../../../../components/Dialog';
import { Play } from '../../../../components/icons';
import { PaidFeatureNotice } from '../../../../components/PaidFeatureNotice';
import { PAID_FEATURE, usePlanFeature } from '../../../billing/usePlanFeature';
import { reauditPerformancePage } from '../../../../api/performanceFixApi';
import type { PerfAudit } from '../../../../types/performance';
import { AuditStatus, useAuditRun, type AuditStarter } from '../AuditRun';
import { pagePath } from '../../lib';

// FE-ON-012-F2.7: Re-run Audit for ONE page, from Page Performance Detail, Fix Plan Detail and Implementation History.
// Always confirms first (page, device, baseline, source). The baseline audit is only referenced, never overwritten, and nothing here changes the website.

interface Props {
  websiteId: string;
  pageId: string;
  pageUrl: string;
  /** What the new measurement should match, taken from the baseline audit. Unknown parts read "Unavailable". */
  baseline: { auditId?: string; label?: string; device?: string | null; source?: string | null; measurementType?: string | null };
  planId?: string;
  canWrite: boolean;
  onFinished: (audit: PerfAudit) => void;
}

export function ReauditControl({ websiteId, pageId, pageUrl, baseline, planId, canWrite, onFinished }: Props) {
  const [confirming, setConfirming] = useState(false);
  const starter: AuditStarter = (wid, _body, key) =>
    reauditPerformancePage(wid, pageId, { baselineAuditId: baseline.auditId, planId, device: baseline.device ?? undefined }, key);
  const run = useAuditRun(websiteId, undefined, onFinished, starter);
  const text = (v: string | null | undefined) => v || 'Unavailable';
  // PLAN-FREE-001: a re-audit is a new Google PageSpeed measurement (paid).
  const locked = usePlanFeature(PAID_FEATURE.performance).locked;

  const confirm = async () => {
    setConfirming(false);
    await run.start({ pageId });
  };

  return (
    <>
      {canWrite && locked && <PaidFeatureNotice compact title="Re-running performance audits" />}
      {canWrite && !locked && (
        <Button variant="primary" className="so-onpage__btn so-onpage__btn--primary" disabled={run.busy || run.active} onClick={() => setConfirming(true)}>
          <Play size={16} />{run.busy ? 'Starting…' : run.active ? 'Re-audit running…' : 'Re-run Audit'}
        </Button>
      )}
      <div className="so-fp__reaudit-status">
        <AuditStatus run={run} />
        {run.failure && canWrite && !locked && <Button type="button" onClick={() => void run.start({ pageId })} disabled={run.busy || run.active}>Retry re-audit</Button>}
      </div>
      {confirming && (
        <Dialog title="Re-run performance audit?" onClose={() => setConfirming(false)}>
          <dl className="so-rec__facts">
            <div className="so-rec__fact"><dt>Page URL</dt><dd title={pageUrl}>{pagePath(pageUrl)}</dd></div>
            <div className="so-rec__fact"><dt>Device</dt><dd>{text(baseline.device)}</dd></div>
            <div className="so-rec__fact"><dt>Baseline audit</dt><dd>{baseline.label ?? text(baseline.auditId)}</dd></div>
            <div className="so-rec__fact"><dt>Measurement source</dt><dd>{[baseline.source, baseline.measurementType].filter(Boolean).join(' · ') || 'Unavailable'}</dd></div>
          </dl>
          <p className="so-rec__text">
            This page is measured again, with the same device, provider and measurement type as the baseline where possible. The baseline measurement is kept unchanged,
            and nothing on your website is changed. The audit counts toward your plan&apos;s audit limit.
          </p>
          <div className="so-rec__btnrow">
            <Button type="button" variant="primary" onClick={() => void confirm()}>Start Re-audit</Button>
            <Button type="button" onClick={() => setConfirming(false)}>Cancel</Button>
          </div>
        </Dialog>
      )}
    </>
  );
}
