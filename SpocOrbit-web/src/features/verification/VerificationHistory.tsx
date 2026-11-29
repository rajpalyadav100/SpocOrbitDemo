import { useState } from 'react';
import { Button } from '../../components/Button';
import { toErrorMessage } from '../../api/client';
import type { ProblemSource } from '../../types/problems';
import type { VerificationRun } from '../../types/verification';
import { useMediaQuery } from '../problems/hooks';
import { formatDate, relativeTime } from '../problems/lib/labels';
import { VERIFY_COPY } from './copy';
import { effectOf } from './lib';
import { useVerificationHistory } from './hooks';

const EFFECT_TEXT = { Resolved: 'Marked verified fixed', Reopened: 'Reopened', None: '—' } as const;

function outcomeText(r: VerificationRun): string {
  if (r.status === 'Queued' || r.status === 'Running') return 'Running';
  if (r.outcome === 'Passed') return '✓ Passed';
  if (r.outcome === 'Failed') return '▲ Failed';
  return 'ℹ Inconclusive';
}

/** Collapsible, newest first, "Show more" paging. Loads when first opened; `version` reloads it after a new result. */
export function VerificationHistory({ source, findingId, version }: { source: ProblemSource; findingId: string; version: number }) {
  const [open, setOpen] = useState(false);
  const narrow = useMediaQuery('(max-width: 767px)');
  const { items, loading, error, hasMore, showMore } = useVerificationHistory(source, findingId, open, version);

  const when = (r: VerificationRun) => (
    <>
      {relativeTime(r.requestedAt)} <span className="so-text-muted so-small"><time dateTime={r.requestedAt}>{formatDate(r.requestedAt)}</time></span>
    </>
  );

  return (
    <section aria-labelledby={`verify-history-${findingId}`} className="so-verify__history">
      <h3 id={`verify-history-${findingId}`} className="so-card__title">
        <button type="button" className="so-fix-link" aria-expanded={open} onClick={() => setOpen((v) => !v)}>{VERIFY_COPY.history}</button>
      </h3>
      {open && (
        <>
          {error != null && <p className="text-danger" role="alert">{toErrorMessage(error)}</p>}
          {items.length === 0 && !loading && error == null && (
            <div className="so-empty"><div className="so-text-muted">{VERIFY_COPY.historyEmpty}</div></div>
          )}
          {items.length > 0 && !narrow && (
            <div className="so-table-scroll">
              <table className="so-table" aria-label={VERIFY_COPY.history}>
                <thead>
                  <tr><th scope="col">When</th><th scope="col">Outcome</th><th scope="col">Effect</th></tr>
                </thead>
                <tbody>
                  {items.map((r) => (
                    <tr key={r.id}>
                      <td>{when(r)}</td>
                      <td><span className={`so-badge so-verify-outcome so-verify-outcome--${(r.outcome ?? 'running').toLowerCase()}`}>{outcomeText(r)}</span></td>
                      <td>{EFFECT_TEXT[effectOf(r)]}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {items.length > 0 && narrow && (
            <ul className="so-a11y-plainlist so-verify__history-cards">
              {items.map((r) => (
                <li key={r.id} className="so-verify__history-card">
                  <div>{when(r)}</div>
                  <div>{outcomeText(r)} · {EFFECT_TEXT[effectOf(r)]}</div>
                </li>
              ))}
            </ul>
          )}
          {loading && <p className="so-text-muted" aria-busy="true">Loading…</p>}
          {hasMore && !loading && <Button type="button" onClick={showMore}>Show more</Button>}
        </>
      )}
    </section>
  );
}
