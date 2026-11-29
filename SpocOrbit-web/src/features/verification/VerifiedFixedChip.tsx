import { VERIFY_COPY } from './copy';

/** DG-FIX-002: workflow `Resolved`. Check icon plus text (never colour alone); never shares a label with the change status. */
export function VerifiedFixedChip() {
  return (
    <span className="so-badge so-verified">
      <span aria-hidden="true">✓ </span>
      {VERIFY_COPY.verifiedFixed}
    </span>
  );
}

/** Workflow status (Open / Resolved / Ignored) as shown in tables and headers. */
export function WorkflowStatusChip({ status }: { status: string }) {
  return status === 'Resolved' ? <VerifiedFixedChip /> : <span>{status}</span>;
}
