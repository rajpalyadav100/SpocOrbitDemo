import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { EllipsisVertical } from '../../../components/icons';
import { ACTION_LABEL, statusActions, type StatusTarget } from './lib';
import type { StatusChange } from './useIssueStatus';

// DG-ON-007: the issue row's three-dot menu. Same fixed positioning and close rules as the Page Facts `RowActions`, so the table's scroll
// container does not clip it. Only the actions the user may take are listed. GAP-10: Mark as Fixed and Ignore This Run apply to this audit only;
// Ignore Rule applies to the rule for the whole website.

interface Props {
  issue: StatusTarget;
  /** GAP-24: omitted where the row has no detail page (Technical SEO findings). */
  detailTo?: string;
  /** Fix Center rule page for this issue, or null when Fix Center cannot take its rule code. */
  fixTo: string | null;
  /** The user's role allows status changes and Fix Center tasks. */
  canWrite: boolean;
  busy: boolean;
  onChange: (status: StatusChange) => void;
}

export function IssueRowActions({ issue, detailTo, fixTo, canWrite, busy, onChange }: Props) {
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null);

  useEffect(() => {
    if (!pos) return;
    const close = () => setPos(null);
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') close(); };
    document.addEventListener('click', close);
    document.addEventListener('keydown', onKey);
    window.addEventListener('scroll', close, true);
    window.addEventListener('resize', close);
    return () => {
      document.removeEventListener('click', close);
      document.removeEventListener('keydown', onKey);
      window.removeEventListener('scroll', close, true);
      window.removeEventListener('resize', close);
    };
  }, [pos]);

  const actions = canWrite ? statusActions(issue) : [];
  const canTask = canWrite && !!fixTo;

  return (
    <>
      <button
        type="button"
        className="so-pf__icon-link"
        aria-label={`More actions for ${issue.ruleCode}`}
        aria-haspopup="menu"
        aria-expanded={!!pos}
        onClick={(e) => {
          e.stopPropagation();
          if (pos) { setPos(null); return; }
          const r = e.currentTarget.getBoundingClientRect();
          setPos({ top: r.bottom + 4, left: Math.max(8, r.right - 200) });
        }}
      >
        <EllipsisVertical size={16} className="so-pf__rotate" />
      </button>
      {pos && (
        <ul className="so-crawl__menu so-pf__menu" role="menu" style={{ top: pos.top, left: pos.left }}>
          {detailTo && <li role="none"><Link role="menuitem" to={detailTo}>View details</Link></li>}
          {actions.map((a) => (
            <li role="none" key={a}>
              <button type="button" role="menuitem" disabled={busy} onClick={() => onChange(a)}>{ACTION_LABEL[a]}</button>
            </li>
          ))}
          {canTask && <li role="none"><Link role="menuitem" to={fixTo!}>Create Fix Task</Link></li>}
        </ul>
      )}
    </>
  );
}
