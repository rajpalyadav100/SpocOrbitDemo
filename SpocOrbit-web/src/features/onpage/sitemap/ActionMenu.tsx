import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { EllipsisVertical } from '../../../components/icons';

// FE-ON-008: the three-dot row menu of the sitemap and issue tables. Same fixed positioning and close rules as `RowActions` / `IssueRowActions`,
// so the table's scroll container does not clip it. Only the actions the user may take are passed in.

export interface MenuItem {
  label: string;
  /** In-app link. */
  to?: string;
  /** External link, opened in a new tab; the caller passes a checked http(s) URL. */
  href?: string;
  onSelect?: () => void;
  disabled?: boolean;
}

export function ActionMenu({ label, items }: { label: string; items: MenuItem[] }) {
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

  return (
    <>
      <button
        type="button"
        className="so-pf__icon-link"
        aria-label={`More actions for ${label}`}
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
          {items.map((i) => (
            <li key={i.label} role="none">
              {i.to && <Link role="menuitem" to={i.to}>{i.label}</Link>}
              {i.href && <a role="menuitem" href={i.href} target="_blank" rel="noopener noreferrer">{i.label}</a>}
              {i.onSelect && <button type="button" role="menuitem" disabled={i.disabled} onClick={i.onSelect}>{i.label}</button>}
            </li>
          ))}
        </ul>
      )}
    </>
  );
}
