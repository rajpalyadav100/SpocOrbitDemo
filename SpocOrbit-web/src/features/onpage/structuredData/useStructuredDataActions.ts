import { useCallback, useRef, useState } from 'react';
import { showToast } from '../../../components/Toast';
import { runStructuredDataAnalysis, updateStructuredDataIssueStatus } from '../../../api/structuredDataApi';
import type { SdStatusUpdate } from '../../../types/structuredData';
import { mdErrorMessage } from '../metadata/lib';
import { sdLabel } from './lib';

// FE-ON-009: Run Analysis (dashboard) and the issue status change (tables and detail page). Both reload from the backend after success.

type Message = { kind: 'success' | 'error'; text: string } | null;

/** One request at a time: the ref blocks a second click before the re-render. `onDone` runs after the backend answered, so the caller re-reads its state. */
export function useStructuredDataRun(websiteId: string | undefined, auditId: string | undefined, onDone: () => void) {
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<Message>(null);
  const inFlight = useRef(false);

  const run = useCallback(async () => {
    if (!websiteId || !auditId || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setMessage(null);
    try {
      const r = await runStructuredDataAnalysis(websiteId, auditId);
      const text = `${r.alreadyInProgress ? 'An analysis is already in progress' : 'Analysis requested'}. Status: ${sdLabel(r.status)}.`;
      setMessage({ kind: 'success', text });
      showToast(text);
      onDone();
    } catch (e) {
      setMessage({ kind: 'error', text: mdErrorMessage(e) });
      onDone(); // the backend decides eligibility (409), so the page re-reads its state either way
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  }, [websiteId, auditId, onDone]);

  const clear = useCallback(() => setMessage(null), []);
  return { busy, message, run, clear };
}

export type StatusChange = SdStatusUpdate['status'];

// GAP-10 / GAP-18: each message states the scope of the change (this audit, or the rule for the whole website).
const DONE: Record<StatusChange, string> = {
  Fixed: 'Marked as fixed for this website. The next audit or a verification confirms it.',
  InReview: 'Issue marked in review for this website.',
  Accepted: 'Issue accepted for this website.',
  IgnoredThisRun: 'Issue ignored for this audit only.',
  Ignored: 'Rule ignored for this website, including future audits.',
  Open: 'Issue reopened.',
};

/** One status change at a time per issue. `onDone` runs after a successful response only, so the table, detail and counts come from the backend. */
export function useStructuredDataIssueStatus(websiteId: string | undefined, auditId: string | undefined, onDone: () => void) {
  const [busyId, setBusyId] = useState<string | null>(null);
  const [message, setMessage] = useState<Message>(null);
  const inFlight = useRef(new Set<string>());

  const change = useCallback(
    async (issueId: string, status: StatusChange) => {
      if (!websiteId || !auditId || inFlight.current.has(issueId)) return;
      inFlight.current.add(issueId);
      setBusyId(issueId);
      setMessage(null);
      try {
        await updateStructuredDataIssueStatus(websiteId, auditId, issueId, { status });
        setMessage({ kind: 'success', text: DONE[status] });
        showToast(DONE[status]);
        onDone();
      } catch (e) {
        setMessage({ kind: 'error', text: mdErrorMessage(e) });
      } finally {
        inFlight.current.delete(issueId);
        setBusyId(null);
      }
    },
    [websiteId, auditId, onDone],
  );

  const clear = useCallback(() => setMessage(null), []);
  return { busyId, message, change, clear };
}

export type IssueStatusApi = ReturnType<typeof useStructuredDataIssueStatus>;
