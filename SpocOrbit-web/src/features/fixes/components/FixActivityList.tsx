import { useState } from 'react';
import { Button } from '../../../components/Button';
import { toErrorMessage } from '../../../api/client';
import type { ProblemSource } from '../../../types/problems';
import { formatDate } from '../../problems/lib/labels';
import { useFixActivity } from '../hooks';

/** Collapsible activity (server-written text, newest first, "Show more"). Loads when first opened. */
export function FixActivityList({ source, id }: { source: ProblemSource; id: string }) {
  const [open, setOpen] = useState(false);
  const { items, loading, error, hasMore, showMore } = useFixActivity(source, id, open);
  return (
    <section aria-labelledby="fix-activity-title">
      <h3 id="fix-activity-title" className="so-card__title">
        <button type="button" className="so-fix-link" aria-expanded={open} onClick={() => setOpen((v) => !v)}>Activity</button>
      </h3>
      {open && (
        <>
          {error != null && <p className="text-danger" role="alert">{toErrorMessage(error)}</p>}
          {items.length === 0 && !loading && error == null && <p className="so-text-muted">No activity yet.</p>}
          <ul className="so-a11y-plainlist">
            {items.map((a) => (
              <li key={a.eventId}>
                {a.text}
                <span className="so-text-muted so-small">
                  {a.actor ? ` · ${a.actor.displayName}` : ''} · <time dateTime={a.occurredAt}>{formatDate(a.occurredAt)}</time>
                </span>
              </li>
            ))}
          </ul>
          {loading && <p className="so-text-muted" aria-busy="true">Loading…</p>}
          {hasMore && !loading && <Button type="button" onClick={showMore}>Show more</Button>}
        </>
      )}
    </section>
  );
}
