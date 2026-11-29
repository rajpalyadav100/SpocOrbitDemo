import { useEffect, useId, useRef, type KeyboardEvent, type ReactNode } from 'react';

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

interface DrawerProps {
  title: string;
  onClose: () => void;
  children: ReactNode;
  /** Element to give focus back to on close (the list row that opened the drawer). */
  returnFocusTo?: () => HTMLElement | null;
}

/**
 * Side panel (full screen on narrow screens) for FE-ON-002. Labelled by its heading, traps Tab, closes on Esc and returns
 * focus to the opener. Same behaviour as `Dialog`, but it keeps the page behind it visible.
 */
export function Drawer({ title, onClose, children, returnFocusTo }: DrawerProps) {
  const titleId = useId();
  const ref = useRef<HTMLDivElement>(null);
  const opener = useRef<HTMLElement | null>(document.activeElement as HTMLElement | null);

  useEffect(() => {
    ref.current?.focus();
    return () => {
      (returnFocusTo?.() ?? opener.current)?.focus();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const onKeyDown = (e: KeyboardEvent) => {
    if (e.key === 'Escape') {
      e.stopPropagation();
      onClose();
      return;
    }
    if (e.key !== 'Tab' || !ref.current) return;
    const els = Array.from(ref.current.querySelectorAll<HTMLElement>(FOCUSABLE));
    if (els.length === 0) return;
    const first = els[0];
    const last = els[els.length - 1];
    if (e.shiftKey && (document.activeElement === first || document.activeElement === ref.current)) { e.preventDefault(); last.focus(); }
    else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
  };

  return (
    <div className="so-drawer__backdrop" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className="so-drawer" role="dialog" aria-modal="true" aria-labelledby={titleId} tabIndex={-1} ref={ref} onKeyDown={onKeyDown}>
        <div className="so-drawer__head">
          <h2 id={titleId} className="so-card__title">{title}</h2>
          <button type="button" className="btn so-btn" onClick={onClose}>Close</button>
        </div>
        {children}
      </div>
    </div>
  );
}
