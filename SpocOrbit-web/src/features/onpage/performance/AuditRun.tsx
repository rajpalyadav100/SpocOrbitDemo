import { useEffect, useId, useRef, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { CalendarClock } from '../../../components/icons';
import { ProgressBar } from '../../../components/ProgressBar';
import { showToast } from '../../../components/Toast';
import { getPerformanceAudit, runPerformanceAudit } from '../../../api/performanceApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { PerfAudit } from '../../../types/performance';
import { auditLabel, isActiveAudit } from './lib';
import { usePerfAction } from './usePerfAction';

// FE-ON-012-F1: starting a performance audit and following it to the end. One audit at a time per screen: `start` is ignored while one is in
// flight or listed as active, and a retried request reuses its Idempotency-Key. Progress is the server's `progressPercent`; nothing is estimated here.

const POLL_MS = 3000;

/** DG-ON-012-F2: a page re-audit starts through its own endpoint but is followed to the end by the same poller. */
export type AuditStarter = (websiteId: string, body: { device?: string; pageId?: string }, idempotencyKey: string) => Promise<PerfAudit>;

export function useAuditRun(websiteId: string | undefined, listedActiveId: string | undefined, onFinished: (audit: PerfAudit) => void, starter: AuditStarter = runPerformanceAudit) {
  const [runningId, setRunningId] = useState<string | null>(null);
  const [progress, setProgress] = useState<PerfAudit | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const key = useRef(newIdempotencyKey());
  const action = usePerfAction();
  const doneRef = useRef(onFinished);
  useEffect(() => {
    doneRef.current = onFinished;
  });

  const pollId = runningId ?? listedActiveId;
  useEffect(() => {
    if (!websiteId || !pollId) {
      setProgress(null);
      return;
    }
    let stop = false;
    const tick = () => {
      getPerformanceAudit(websiteId, pollId)
        .then((a) => {
          if (stop) return;
          setProgress(a);
          if (isActiveAudit(a)) return;
          stop = true;
          clearInterval(timer);
          setRunningId(null);
          setProgress(null);
          if (a.status === 'Failed') setFailure(a.failureReason ?? 'The performance audit failed.');
          else showToast(a.status === 'Partial' ? 'Audit finished. The provider returned only part of the data.' : 'Performance audit completed.');
          doneRef.current(a);
        })
        .catch(() => undefined); // a failed poll is retried on the next tick
    };
    const timer = setInterval(tick, POLL_MS);
    tick();
    return () => {
      stop = true;
      clearInterval(timer);
    };
  }, [websiteId, pollId]);

  const active = !!pollId;
  const start = (body: { device?: string; pageId?: string } = {}) => {
    if (!websiteId || active) return Promise.resolve(false);
    setFailure(null);
    return action.run(async () => {
      const a = await starter(websiteId, body, key.current);
      key.current = newIdempotencyKey();
      setRunningId(a.id);
      setProgress(a);
    }, 'Performance audit started.');
  };

  return { start, busy: action.busy, active, error: action.error, progress, failure, clearFailure: () => setFailure(null) };
}

/** Audit progress, failure and start errors. The status text is announced to screen readers. */
export function AuditStatus({ run }: { run: ReturnType<typeof useAuditRun> }) {
  const pct = run.progress?.progressPercent ?? null;
  return (
    <>
      {run.error && <Alert variant="error">{run.error}</Alert>}
      {run.failure && <Alert variant="error">Audit failed: {run.failure}</Alert>}
      {run.active && (
        <div className="so-pp__progress" role="status" aria-live="polite">
          <span>{run.progress?.status === 'Queued' || !run.progress ? 'Audit queued…' : `Audit running… ${pct === null ? '' : `${Math.round(pct)}%`}`}</span>
          {pct !== null && <ProgressBar label="Performance audit progress" percent={pct} valueText={`${Math.round(pct)} percent`} />}
        </div>
      )}
    </>
  );
}

/** Performance audits of one website. Native select, so it is keyboard and screen-reader ready. */
export function PerfAuditSelector({ audits, value, onChange }: { audits: PerfAudit[]; value: string; onChange: (id: string) => void }) {
  const id = useId();
  return (
    <div className="so-onpage__selector so-pf__audit">
      <label className="so-onpage__label" htmlFor={id}>Audit Run</label>
      <div className="so-pf__select-wrap">
        <CalendarClock size={16} className="so-onpage__select-icon" aria-hidden="true" />
        <select id={id} className="so-pf__select" value={value} onChange={(e) => onChange(e.target.value)}>
          {audits.map((a) => <option key={a.id} value={a.id}>{auditLabel(a)}</option>)}
        </select>
      </div>
    </div>
  );
}
