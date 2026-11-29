import { useEffect, useRef, useState, type ReactNode } from 'react';
import { ChevronDown, EllipsisVertical } from '../../../components/icons';

export interface MenuItem {
  label: string;
  onSelect: () => void;
  disabled?: boolean;
}

interface Props {
  label: string;
  items: MenuItem[];
  /** outline / primary: labelled toolbar button with a caret. kebab: icon-only row button, menu is fixed-positioned so the table scroller cannot clip it. */
  variant?: 'outline' | 'primary' | 'kebab';
  icon?: ReactNode;
  disabled?: boolean;
}

/** FE-ON-016: small dropdown menu (Bulk Actions, Export, row ⋮). Closes on outside click, Escape, scroll and resize. */
export function ActionMenu({ label, items, variant = 'outline', icon, disabled }: Props) {
  const [open, setOpen] = useState(false);
  const [pos, setPos] = useState<{ top: number; right: number } | null>(null);
  const wrap = useRef<HTMLDivElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const kebab = variant === 'kebab';

  useEffect(() => {
    if (!open) return;
    const close = () => setOpen(false);
    const onDown = (e: MouseEvent) => { if (wrap.current && !wrap.current.contains(e.target as Node)) close(); };
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') { close(); trigger.current?.focus(); } };
    document.addEventListener('mousedown', onDown);
    document.addEventListener('keydown', onKey);
    window.addEventListener('resize', close);
    window.addEventListener('scroll', close, true);
    return () => {
      document.removeEventListener('mousedown', onDown);
      document.removeEventListener('keydown', onKey);
      window.removeEventListener('resize', close);
      window.removeEventListener('scroll', close, true);
    };
  }, [open]);

  const toggle = () => {
    if (!open && kebab && trigger.current) {
      const r = trigger.current.getBoundingClientRect();
      setPos({ top: r.bottom + 4, right: window.innerWidth - r.right });
    }
    setOpen((o) => !o);
  };

  return (
    <div className="so-prob-menuwrap" ref={wrap}>
      <button
        ref={trigger}
        type="button"
        className={`so-prob-menubtn so-prob-menubtn--${variant}`}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={kebab ? label : undefined}
        disabled={disabled}
        onClick={toggle}
      >
        {kebab ? <EllipsisVertical size={18} /> : <>{icon}<span>{label}</span><ChevronDown size={16} /></>}
      </button>
      {open && (
        <ul
          className={`so-prob-menu${kebab ? ' so-prob-menu--fixed' : ''}`}
          role="menu"
          aria-label={label}
          style={kebab && pos ? { top: pos.top, right: pos.right } : undefined}
        >
          {items.map((i) => (
            <li role="none" key={i.label}>
              <button type="button" role="menuitem" disabled={i.disabled} onClick={() => { setOpen(false); i.onSelect(); }}>{i.label}</button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
