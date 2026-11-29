import { CircleAlert, Info, TriangleAlert } from '../../components/icons';
import type { ProblemDashboardStatus, ProblemSeverity } from '../../types/problems';

// FE-ON-016: severity is icon + text + colour, and status is text + colour, so neither relies on colour alone.

const SEVERITY_ICON = { Error: CircleAlert, Warning: TriangleAlert, Info } as const;

export function SeoFindingSeverityBadge({ severity }: { severity: ProblemSeverity }) {
  const Icon = SEVERITY_ICON[severity] ?? Info;
  return (
    <span className={`so-badge so-sev--${severity.toLowerCase()} so-fnd__sev`}>
      <Icon size={14} aria-hidden="true" />
      {severity}
    </span>
  );
}

export function SeoFindingStatusBadge({ status }: { status: ProblemDashboardStatus }) {
  return <span className={`so-fnd__status so-fnd__status--${status.toLowerCase()}`}>{status}</span>;
}
