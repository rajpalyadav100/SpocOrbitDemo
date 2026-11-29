import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { toErrorMessage } from '../../api/client';
import { requestVerification } from '../../api/verificationApi';
import type { ProblemSource } from '../../types/problems';
import type { VerificationRun } from '../../types/verification';
import { isFinalRun } from '../../types/verification';
import { CopyButton } from '../accessibility/components';
import { traceIdOf } from '../fixes/hooks';
import { VERIFY_COPY } from './copy';
import {
  DEFAULT_RETRY_AFTER_SECONDS, httpStatusOf, newIdempotencyKey, retryAfterSeconds, supportView, type SupportView,
} from './lib';
import { invalidateAfterVerification, useVerificationRun, useVerificationSupport } from './hooks';
import { VerificationHistory } from './VerificationHistory';
import { VerificationProgress } from './VerificationProgress';
import { VerificationResult } from './VerificationResult';
import { VerifyFixButton } from './VerifyFixButton';

interface Props {
  source: ProblemSource;
  findingId: string;
  /** Workflow status of the problem (Open / Resolved / Ignored), when the page has it. */
  workflowStatus?: string;
  ruleTitle?: string;
  pageUrl?: string | null;
  /** Server disclaimer, shown on a Passed accessibility result. */
  disclaimer?: string | null;
  passedActions?: ReactNode;
  /** Called once when a run reaches its final state (e.g. to refetch page-local data). */
  onFinished?: (run: VerificationRun) => void;
}

interface RequestError { message: string; trace: string | null }

/**
 * DG-FIX-002: Verify fix button, progress, result and history for one problem. Shared by the guided fix page and problem detail.
 * The Idempotency-Key lives in a ref for one click intent: reused when a request's outcome is unknown, dropped on any definite
 * answer and once the run is final. It is never persisted.
 */
export function VerifyFixPanel({ source, findingId, workflowStatus, ruleTitle, pageUrl, disclaimer, passedActions, onFinished }: Props) {
  const support = useVerificationSupport(source, findingId);
  const [runId, setRunId] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<RequestError | null>(null);
  const [upgrade, setUpgrade] = useState(false);
  const [notFound, setNotFound] = useState(false);
  const [alreadyRunning, setAlreadyRunning] = useState(false);
  const [rateLimit, setRateLimit] = useState<number | null>(null);
  const [historyVersion, setHistoryVersion] = useState(0);
  const [focusResult, setFocusResult] = useState(false);

  const keyRef = useRef<string | null>(null);
  const intentRef = useRef(false);
  const doneRef = useRef<string | null>(null);
  const rootRef = useRef<HTMLDivElement>(null);
  const onFinishedRef = useRef(onFinished);
  onFinishedRef.current = onFinished;

  const { run, lost, recheck } = useVerificationRun(runId);

  // Returning to the page: an active run reported by the support API is picked up and polled.
  const activeFromServer = support.data?.activeRunId ?? null;
  useEffect(() => {
    if (!runId && activeFromServer) setRunId(activeFromServer);
  }, [runId, activeFromServer]);

  const reloadSupport = support.reload;
  useEffect(() => {
    if (!run || !isFinalRun(run) || doneRef.current === run.id) return;
    doneRef.current = run.id;
    keyRef.current = null; // the next click is a new intent
    const active = document.activeElement;
    setFocusResult(intentRef.current && (active === document.body || !!rootRef.current?.contains(active)));
    intentRef.current = false;
    invalidateAfterVerification();
    reloadSupport();
    setHistoryVersion((v) => v + 1);
    onFinishedRef.current?.(run);
  }, [run, reloadSupport]);

  const onVerify = async () => {
    if (pending) return;
    intentRef.current = true;
    setPending(true);
    setError(null);
    setUpgrade(false);
    setAlreadyRunning(false);
    setFocusResult(false);
    keyRef.current ??= newIdempotencyKey();
    try {
      const res = await requestVerification(source, findingId, keyRef.current);
      setRunId(res.run.id);
      setAlreadyRunning(res.alreadyRunning);
    } catch (e) {
      const status = httpStatusOf(e);
      const message = toErrorMessage(e);
      if (status === 429) {
        keyRef.current = null;
        setRateLimit(retryAfterSeconds(e) ?? DEFAULT_RETRY_AFTER_SECONDS);
      } else if (status === 402) {
        keyRef.current = null;
        setUpgrade(true);
      } else if (status === 404) {
        keyRef.current = null;
        setNotFound(true);
      } else if (status === 422) {
        keyRef.current = null;
        reloadSupport();
        if (!message.includes('FIX.VERIFICATION')) setError({ message, trace: traceIdOf(e) });
      } else {
        // Outcome unknown (network error, 5xx): keep the key so "Try again" cannot start a second run.
        setError({ message: message || VERIFY_COPY.genericError, trace: traceIdOf(e) });
      }
    } finally {
      setPending(false);
    }
  };

  const final = run && isFinalRun(run) ? run : null;
  const inProgress = runId !== null && !final;
  const base: SupportView | null = support.data ? supportView(support.data) : null;
  const view: SupportView | null = upgrade ? { kind: 'upgrade' } : base;

  const label =
    final?.outcome === 'Inconclusive' ? VERIFY_COPY.tryAgain
    : final || workflowStatus === 'Resolved' ? VERIFY_COPY.again
    : VERIFY_COPY.button;

  return (
    <div ref={rootRef} className="so-verify__panel">
      {notFound && <Alert variant="error">{VERIFY_COPY.notFound}</Alert>}

      {inProgress && (
        <VerificationProgress run={run} ruleTitle={ruleTitle} pageUrl={pageUrl} lost={lost} onCheckAgain={recheck} alreadyRunning={alreadyRunning} />
      )}

      {!inProgress && (
        <>
          {final && <VerificationResult run={final} disclaimer={disclaimer} focusHeading={focusResult} passedActions={passedActions} />}

          {error ? (
            <>
              <Alert variant="error">
                {error.message}
                {error.trace && (
                  <div className="so-small">Trace ID: <code>{error.trace}</code> <CopyButton text={error.trace} label="Copy" done="Trace ID copied" /></div>
                )}
              </Alert>
              <Button type="button" disabled={pending} onClick={onVerify}>{VERIFY_COPY.tryAgain}</Button>
            </>
          ) : (
            <>
              {support.loading && !support.data && <p className="so-text-muted mb-0" aria-busy="true">Loading…</p>}
              {support.error != null && !support.data && (
                <>
                  <Alert variant="error">{toErrorMessage(support.error)}</Alert>
                  <Button type="button" onClick={support.reload}>{VERIFY_COPY.tryAgain}</Button>
                </>
              )}
              {view && view.kind !== 'active' && !notFound && (
                <VerifyFixButton
                  view={view}
                  label={label}
                  busy={pending}
                  rateLimitSeconds={rateLimit}
                  onRateLimitDone={() => setRateLimit(null)}
                  onVerify={onVerify}
                  idPrefix={`vf-${findingId}`}
                />
              )}
            </>
          )}
        </>
      )}

      <VerificationHistory source={source} findingId={findingId} version={historyVersion} />
    </div>
  );
}
