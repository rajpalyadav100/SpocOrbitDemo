import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { useAppDispatch, useAppSelector } from '../../../app/hooks';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { toErrorMessage } from '../../../api/client';
import { clearReviewMark, markForReview } from '../../../api/fixesApi';
import type { ReviewMark } from '../../../types/fixes';
import type { ProblemSource } from '../../../types/problems';
import { fetchMembers } from '../../organization/organizationSlice';
import { formatDate } from '../../problems/lib/labels';
import { FIX_COPY } from '../copy';
import { hasErrorCode, httpStatus, invalidateFixCache } from '../hooks';

// FE-FIX-001 section 8. Notes are user text: rendered as plain text only (line breaks kept with CSS).

const NOTE_MAX = 1000;

/** Chip used in the Problem section and Fix Center lists. */
export function ReviewMarkChip({ mark }: { mark: ReviewMark }) {
  return (
    <span className="so-badge so-status so-status--review">
      <span aria-hidden="true">⚑ </span>Marked for review by {mark.markedBy.displayName}
      {mark.assignee ? ` · assigned to ${mark.assignee.displayName}` : ''}
    </span>
  );
}

export function ReviewMarkPanel({ mark, onEdit, onClear }: { mark: ReviewMark; onEdit: () => void; onClear: () => void }) {
  return (
    <div className="so-fix-panel" data-testid="review-mark-panel">
      <h3 className="so-fix-panel__title">Marked for review</h3>
      {mark.note && <p className="so-fix-note">{mark.note}</p>}
      <p className="so-small so-text-muted mb-1">
        Marked by {mark.markedBy.displayName} on {formatDate(mark.markedAt)}
        {mark.assignee ? ` · Assigned to ${mark.assignee.displayName}` : ' · Not assigned'}
      </p>
      <div className="so-fix__actions">
        <Button type="button" onClick={onEdit}>{FIX_COPY.editReview}</Button>
        {mark.callerCanClear && <Button type="button" onClick={onClear}>{FIX_COPY.clearReview}</Button>}
      </div>
    </div>
  );
}

export function ReviewMarkDialog({ source, findingId, existing, onSaved, onClose }: {
  source: ProblemSource; findingId: string; existing: ReviewMark | null; onSaved: () => void; onClose: () => void;
}) {
  const dispatch = useAppDispatch();
  const me = useAppSelector((s) => s.auth.user);
  const orgId = me?.organizationId;
  const members = useAppSelector((s) => s.organization.members);
  const membersStatus = useAppSelector((s) => s.organization.membersStatus);
  const noteId = useId();
  const assigneeId = useId();
  const searchId = useId();
  const [note, setNote] = useState(existing?.note ?? '');
  const [assignee, setAssignee] = useState(existing?.assignee?.userId ?? '');
  const [search, setSearch] = useState('');
  const [noteError, setNoteError] = useState<string | null>(null);
  const [assigneeError, setAssigneeError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  // The latest eTag, which changes when a 412 makes the page reload the mark (the draft stays in this component).
  const eTagRef = useRef(existing?.eTag);
  eTagRef.current = existing?.eTag;

  useEffect(() => {
    if (orgId && membersStatus === 'idle') void dispatch(fetchMembers(orgId));
  }, [orgId, membersStatus, dispatch]);

  const needle = search.trim().toLowerCase();
  const shown = members.filter((m) => !needle || `${m.displayName ?? ''} ${m.email}`.toLowerCase().includes(needle));

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setNoteError(null);
    setAssigneeError(null);
    setFormError(null);
    if (note.length > NOTE_MAX) {
      setNoteError(`Keep the note to ${NOTE_MAX} characters or fewer.`);
      return;
    }
    setSaving(true);
    try {
      await markForReview(source, findingId, { note: note.trim() || undefined, assigneeUserId: assignee || undefined }, eTagRef.current);
      invalidateFixCache(); // summary/badge, review list, activity and the group page
      onSaved();
    } catch (err) {
      const status = httpStatus(err);
      if (status === 412) {
        setFormError(FIX_COPY.conflict);
        invalidateFixCache(); // reload the latest mark; the unsent note stays in the dialog for re-apply
      } else if (hasErrorCode(err, 'FIX.ASSIGNEE_NOT_MEMBER')) {
        setAssigneeError(FIX_COPY.assigneeNotMember);
      } else {
        setFormError(toErrorMessage(err));
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog title={existing ? FIX_COPY.editReview : FIX_COPY.markButton} onClose={onClose}>
      <form onSubmit={onSubmit} noValidate>
        {formError && <Alert variant="error">{formError}</Alert>}

        <div className="mb-3">
          <label htmlFor={noteId} className="form-label">Note (optional)</label>
          <textarea
            id={noteId}
            className="form-control"
            rows={4}
            value={note}
            onChange={(e) => setNote(e.target.value)}
            aria-invalid={noteError ? true : undefined}
            aria-describedby={`${noteId}-count`}
          />
          <div id={`${noteId}-count`} className="so-small so-text-muted" aria-live="polite">{note.length}/{NOTE_MAX}</div>
          {noteError && <div className="so-small text-danger" role="alert">{noteError}</div>}
        </div>

        <div className="mb-3">
          <label htmlFor={searchId} className="form-label">Find a teammate</label>
          <input id={searchId} className="form-control" type="search" value={search} onChange={(e) => setSearch(e.target.value)} />
          <label htmlFor={assigneeId} className="form-label mt-2">Assign to (optional)</label>
          <select
            id={assigneeId}
            className="form-select"
            value={assignee}
            onChange={(e) => setAssignee(e.target.value)}
            aria-invalid={assigneeError ? true : undefined}
          >
            <option value="">Not assigned</option>
            {shown.map((m) => <option key={m.userId} value={m.userId}>{m.displayName || m.email}</option>)}
          </select>
          {me && <Button type="button" className="mt-2" onClick={() => setAssignee(me.userId)}>Me</Button>}
          {assigneeError && <div className="so-small text-danger" role="alert">{assigneeError}</div>}
        </div>

        <div className="so-fix__actions">
          <Button type="submit" variant="primary" disabled={saving}>{saving ? 'Saving…' : FIX_COPY.markButton}</Button>
          <Button type="button" onClick={onClose}>Cancel</Button>
        </div>
      </form>
    </Dialog>
  );
}

export function ClearReviewDialog({ source, findingId, mark, onCleared, onClose }: {
  source: ProblemSource; findingId: string; mark: ReviewMark; onCleared: () => void; onClose: () => void;
}) {
  const cancelRef = useRef<HTMLButtonElement>(null);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const onConfirm = async () => {
    setSaving(true);
    setError(null);
    try {
      await clearReviewMark(source, findingId, mark.eTag);
      invalidateFixCache();
      onCleared();
    } catch (err) {
      const status = httpStatus(err);
      if (status === 403) setError(FIX_COPY.clearForbidden);
      else if (status === 412) { setError(FIX_COPY.conflict); invalidateFixCache(); }
      else setError(toErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog title={FIX_COPY.clearReview} onClose={onClose} initialFocusRef={cancelRef}>
      {error && <Alert variant="error">{error}</Alert>}
      <p>{FIX_COPY.clearConfirm}</p>
      <div className="so-fix__actions">
        <button ref={cancelRef} type="button" className="btn so-btn" onClick={onClose}>Cancel</button>
        <Button type="button" variant="danger" disabled={saving} onClick={onConfirm}>{saving ? 'Clearing…' : FIX_COPY.clearReview}</Button>
      </div>
    </Dialog>
  );
}
