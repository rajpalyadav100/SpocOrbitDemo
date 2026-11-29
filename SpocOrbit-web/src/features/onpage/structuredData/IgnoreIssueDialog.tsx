import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';

interface Props {
  ruleCode: string;
  /** GAP-10: IgnoredThisRun ignores the issue for this audit only; Ignored ignores the rule for the whole website, including future audits. */
  scope: 'IgnoredThisRun' | 'Ignored';
  busy: boolean;
  onConfirm: () => void;
  onClose: () => void;
}

/** FE-ON-009: confirmation before an issue is ignored (the ticket asks for confirmation where required). Nothing on the website is changed. */
export function IgnoreIssueDialog({ ruleCode, scope, busy, onConfirm, onClose }: Props) {
  const where = scope === 'IgnoredThisRun'
    ? 'for this audit only. A later audit shows it again while pages are still affected.'
    : 'for this website, including future audits.';
  return (
    <Dialog title={scope === 'IgnoredThisRun' ? `Ignore ${ruleCode} for this audit?` : `Ignore ${ruleCode} for this website?`} onClose={busy ? () => undefined : onClose}>
      <p>{ruleCode} is marked as ignored in SpocOrbit {where} Your website content is not changed. You can reopen it later.</p>
      <div className="so-dialog__foot">
        <Button variant="primary" onClick={onConfirm} disabled={busy}>{busy ? 'Saving…' : 'Ignore issue'}</Button>
        <Button onClick={onClose} disabled={busy}>Cancel</Button>
      </div>
    </Dialog>
  );
}
