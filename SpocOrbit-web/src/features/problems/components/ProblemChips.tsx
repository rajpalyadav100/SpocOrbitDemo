import type { ProblemChangeStatus } from '../../../types/problems';
import { sevClass } from '../../accessibility/components';
import { changeHelp, changeLabel } from '../lib/labels';

// DG-PROB-001 FE: chips always carry text and an icon, never colour alone.

const CHANGE_ICON: Record<string, string> = {
  New: '+', Regressed: '↩', Unchanged: '•', Baseline: '◆', Resolved: '✓', NotRechecked: '?',
};
const SEVERITY_ICON: Record<string, string> = { Error: '✖', Warning: '▲', Info: 'ℹ' };

/** Change status (what happened since the last scan). Workflow status is a separate plain-text column. */
export function ChangeStatusChip({ status }: { status: ProblemChangeStatus | string | null | undefined }) {
  if (!status) return null;
  const help = changeHelp(status);
  return (
    <span className={`so-badge so-change so-change--${status.toLowerCase()}`} title={help || undefined}>
      <span aria-hidden="true">{CHANGE_ICON[status] ?? '•'} </span>
      {changeLabel(status)}
      {help && status === 'Resolved' && <span className="visually-hidden">: {help}</span>}
    </span>
  );
}

export function SeverityBadge({ severity }: { severity: string }) {
  return (
    <span className={sevClass(severity)}>
      <span aria-hidden="true">{SEVERITY_ICON[severity] ?? '•'} </span>
      {severity}
    </span>
  );
}
