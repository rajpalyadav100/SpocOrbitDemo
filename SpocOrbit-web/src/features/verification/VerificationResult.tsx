import { useEffect, useRef, type ReactNode } from 'react';
import type { VerificationRun } from '../../types/verification';
import { A11yDisclaimer } from '../accessibility/components';
import { BeforeAfterStatus } from './BeforeAfterStatus';
import { VERIFY_COPY } from './copy';
import { effectOf, outcomeView } from './lib';

interface Props {
  run: VerificationRun;
  /** Shown on a Passed accessibility result. */
  disclaimer?: string | null;
  /** True only when focus was on the Verify button or inside the panel when the run finished. */
  focusHeading: boolean;
  /** Passed: View problem / Back to Fix Center links. */
  passedActions?: ReactNode;
}

const VARIANT = { Passed: 'success', Failed: 'error', Inconclusive: 'info' } as const;

/**
 * Final run. Server texts (`message`) are shown verbatim; the outcome decides only the heading, role and layout.
 * Rendered once per run (role status for Passed, alert for Failed/Inconclusive), so it is not re-announced on re-render.
 */
export function VerificationResult({ run, disclaimer, focusHeading, passedActions }: Props) {
  const outcome = run.outcome ?? 'Inconclusive';
  const view = outcomeView(run.outcome);
  const effect = effectOf(run);
  const heading = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    if (focusHeading) heading.current?.focus();
  }, [focusHeading]);

  return (
    <div className={`so-alert so-alert--${VARIANT[outcome]} so-verify__result`} role={view.role}>
      <h3 ref={heading} tabIndex={-1} className="so-verify__result-head">
        <span aria-hidden="true">{view.icon} </span>{view.heading}
      </h3>
      {run.message && <p>{run.message}</p>}
      {outcome === 'Passed' && <p>Status: Open → <strong>{VERIFY_COPY.verifiedFixed}</strong></p>}
      {effect === 'Reopened' && <p>{VERIFY_COPY.reopened}</p>}
      {outcome === 'Inconclusive' && <p>{VERIFY_COPY.statusUnchanged}</p>}
      <BeforeAfterStatus run={run} />
      {outcome === 'Passed' && disclaimer && <A11yDisclaimer text={disclaimer} />}
      <p className="so-text-muted so-small">How we checked: {run.strategy}, rule version {run.ruleVersion}</p>
      {outcome === 'Passed' && passedActions && <div className="so-verify__result-actions">{passedActions}</div>}
    </div>
  );
}
