import { useCallback, useRef, useState } from 'react';
import { showToast } from '../../../components/Toast';
import { updateKeywordCandidateStatus } from '../../../api/keywordMappingApi';
import type { KmStatusUpdate } from '../../../types/keywordMapping';
import { kmErrorMessage } from './lib';

// FE-ON-010: the candidate status change (Mark as Reviewed / Ignore This Run). It reloads from the backend after success.

type Message = { kind: 'success' | 'error'; text: string } | null;

export type StatusChange = KmStatusUpdate['status'];

const DONE: Record<StatusChange, string> = {
  InReview: 'Candidate marked as reviewed.',
  Dismissed: 'Candidate ignored for this run.',
};

/** One status change at a time per candidate. `onDone` runs after a successful response only, so the detail comes from the backend and not from a local patch. */
export function useCandidateStatus(websiteId: string | undefined, auditId: string | undefined, onDone: () => void) {
  const [busyId, setBusyId] = useState<string | null>(null);
  const [message, setMessage] = useState<Message>(null);
  const inFlight = useRef(new Set<string>());

  const change = useCallback(
    async (candidateId: string, status: StatusChange) => {
      if (!websiteId || !auditId || inFlight.current.has(candidateId)) return;
      inFlight.current.add(candidateId);
      setBusyId(candidateId);
      setMessage(null);
      try {
        await updateKeywordCandidateStatus(websiteId, auditId, candidateId, { status });
        setMessage({ kind: 'success', text: DONE[status] });
        showToast(DONE[status]);
        onDone();
      } catch (e) {
        setMessage({ kind: 'error', text: kmErrorMessage(e) });
      } finally {
        inFlight.current.delete(candidateId);
        setBusyId(null);
      }
    },
    [websiteId, auditId, onDone],
  );

  const clear = useCallback(() => setMessage(null), []);
  return { busyId, message, change, clear };
}

export type CandidateStatusApi = ReturnType<typeof useCandidateStatus>;
