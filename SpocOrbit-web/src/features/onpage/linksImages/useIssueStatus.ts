import { useCallback, useRef, useState } from 'react';
import { showToast } from '../../../components/Toast';
import { updateLinksImagesIssueStatus } from '../../../api/linksImagesApi';
import type { LiStatusUpdate } from '../../../types/linksImages';
import { mdErrorMessage } from '../metadata/lib';

// DG-ON-007 / GAP-10 / GAP-18: the unified status changes plus Ignore This Run, shared by the issue tables' row menu and the detail page's Quick Actions.
// The unified statuses apply to the rule for the whole website (including later audits) and show the same in Issue Lifecycle; Ignore This Run applies to
// this audit only. Each success message states the scope.

export type StatusChange = LiStatusUpdate['status'];

/** GAP-24: the status API of a tab. Every On-Page status endpoint takes the same body, so Metadata, Technical SEO and Sitemaps pass their own. */
export type StatusUpdater = (websiteId: string, auditId: string, issueId: string, body: { status: StatusChange }) => Promise<unknown>;

const DONE: Record<StatusChange, string> = {
  Fixed: 'Marked as fixed for this website. The next audit or a verification confirms it.',
  InReview: 'Rule marked in review for this website.',
  Accepted: 'Rule accepted for this website.',
  IgnoredThisRun: 'Issue ignored for this audit only.',
  Ignored: 'Rule ignored for this website, including future audits.',
  Open: 'Rule reopened.',
};

/**
 * One status change at a time per issue: the ref blocks a second click before the re-render. `onDone` runs after a successful response only,
 * so the caller reloads its table, detail and dashboard counts from the backend rather than patching local state.
 */
export function useIssueStatus(websiteId: string | undefined, auditId: string | undefined, onDone: () => void,
  update: StatusUpdater = updateLinksImagesIssueStatus) {
  const [busyId, setBusyId] = useState<string | null>(null);
  const [message, setMessage] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);
  const inFlight = useRef(new Set<string>());

  const change = useCallback(
    async (issueId: string, status: StatusChange) => {
      if (!websiteId || !auditId || inFlight.current.has(issueId)) return;
      inFlight.current.add(issueId);
      setBusyId(issueId);
      setMessage(null);
      try {
        await update(websiteId, auditId, issueId, { status });
        setMessage({ kind: 'success', text: DONE[status] });
        showToast(DONE[status]); // the page alert can be scrolled out of view when the change is made from a table row
        onDone();
      } catch (e) {
        setMessage({ kind: 'error', text: mdErrorMessage(e) });
      } finally {
        inFlight.current.delete(issueId);
        setBusyId(null);
      }
    },
    [websiteId, auditId, onDone, update],
  );

  const clear = useCallback(() => setMessage(null), []);
  return { busyId, message, change, clear };
}

export type IssueStatusApi = ReturnType<typeof useIssueStatus>;
