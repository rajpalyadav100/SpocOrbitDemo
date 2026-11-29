import { useState } from 'react';
import { approveRecommendation, dismissRecommendation } from '../../../api/recommendationsApi';
import { can } from './lib';
import { ConfirmDialog } from './ConfirmDialog';
import { useRecAction } from './useRecAction';
import type { RecAction } from '../../../types/recommendations';

// FE-ON-011: approve / dismiss confirmations shared by the list and the detail page. Both only change the status inside SpocOrbit.

interface Props {
  websiteId: string;
  item: { id: string; title: string; allowedActions: RecAction[] };
  onClose: () => void;
  onDone: () => void;
}

export function ApproveDialog({ websiteId, item, onClose, onDone }: Props) {
  const [fixTask, setFixTask] = useState(false);
  const action = useRecAction(onDone);
  const confirm = async () => {
    if (await action.run(() => approveRecommendation(websiteId, item.id, fixTask), 'Recommendation approved.')) onClose();
  };
  return (
    <ConfirmDialog title="Approve this recommendation?" confirmLabel="Approve" busyLabel="Approving…" busy={action.busy} error={action.error} onConfirm={() => void confirm()} onClose={onClose}>
      <p><strong>{item.title}</strong></p>
      <p>This marks the recommendation as Approved in SpocOrbit. <strong>No change is made to your live website</strong> and no content is published.</p>
      {can(item, 'createFixTask') && (
        <label className="so-rec__check">
          <input type="checkbox" checked={fixTask} onChange={(e) => setFixTask(e.target.checked)} disabled={action.busy} /> Create a Fix Task (optional)
        </label>
      )}
    </ConfirmDialog>
  );
}

export function DismissDialog({ websiteId, item, onClose, onDone }: Props) {
  const action = useRecAction(onDone);
  const confirm = async () => {
    if (await action.run(() => dismissRecommendation(websiteId, item.id), 'Recommendation dismissed.')) onClose();
  };
  return (
    <ConfirmDialog title="Dismiss this recommendation?" confirmLabel="Dismiss" busyLabel="Dismissing…" danger busy={action.busy} error={action.error} onConfirm={() => void confirm()} onClose={onClose}>
      <p><strong>{item.title}</strong></p>
      <p>The recommendation is marked Dismissed. It stays in the history and your website is not changed.</p>
    </ConfirmDialog>
  );
}
