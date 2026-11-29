import { useEffect, useState } from 'react';
import { Button } from '../../components/Button';
import type { VerificationRun } from '../../types/verification';
import { VERIFY_COPY, checkingPage, elapsedText } from './copy';
import { SLOW_AFTER_MS, phaseSteps } from './lib';

function pathOf(url: string | null | undefined): string {
  try { return url ? new URL(url).pathname : 'this page'; } catch { return 'this page'; }
}

interface Props {
  run: VerificationRun | null;
  ruleTitle?: string;
  pageUrl?: string | null;
  lost: boolean;
  onCheckAgain: () => void;
  alreadyRunning?: boolean;
}

/** Stepper (ordered list) + elapsed time. Phase changes are announced politely through one live region. */
export function VerificationProgress({ run, ruleTitle, pageUrl, lost, onCheckAgain, alreadyRunning }: Props) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (lost) return;
    const t = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(t);
  }, [lost]);

  if (lost) {
    return (
      <div className="so-verify__progress-panel">
        <p role="alert" className="mb-2">{VERIFY_COPY.lost}</p>
        <Button type="button" onClick={onCheckAgain}>{VERIFY_COPY.checkAgain}</Button>
      </div>
    );
  }

  if (!run) {
    return <p className="so-text-muted mb-0" role="status" aria-busy="true">Loading…</p>;
  }

  const steps = phaseSteps(run.phase);
  const current = steps.find((s) => s.state === 'current');
  const elapsedMs = Math.max(0, now - new Date(run.requestedAt).getTime());

  return (
    <div className="so-verify__progress-panel">
      {alreadyRunning && <p className="mb-2">{VERIFY_COPY.alreadyRunning}</p>}
      <p className="mb-2">
        {checkingPage(pathOf(pageUrl), ruleTitle ?? run.ruleCode)}{' '}
        <span className="so-text-muted">{elapsedText(Math.floor(elapsedMs / 1000))}</span>
      </p>
      <ol className="so-verify__steps">
        {steps.map((s) => (
          <li key={s.key} aria-current={s.state === 'current' ? 'step' : undefined} className={`so-verify__step-item so-verify__step-item--${s.state}`}>
            <span aria-hidden="true">{s.state === 'done' ? '✓' : s.state === 'current' ? '●' : '○'} </span>
            {s.label}
            <span className="visually-hidden">{s.state === 'done' ? ' (done)' : s.state === 'current' ? ' (in progress)' : ''}</span>
          </li>
        ))}
      </ol>
      {elapsedMs >= SLOW_AFTER_MS && <p className="so-text-muted so-small mb-0">{VERIFY_COPY.slow}</p>}
      <div className="visually-hidden" role="status" aria-live="polite">{current?.label}</div>
    </div>
  );
}
