import { useEffect, useId, useRef, type KeyboardEvent, type ReactNode, type RefObject } from 'react';

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])';

interface DialogProps {
  title: string;
  onClose: () => void;
  children: ReactNode;
  className?: string;
  showClose?: boolean;
  /** GAP-02: element focused on open instead of the dialog itself (e.g. Cancel, so a destructive action is never focused first). */
  initialFocusRef?: RefObject<HTMLElement>;
}

/** Modal dialog: focus moves in and is trapped, Esc closes, focus returns to the element that opened it. */
export function Dialog({ title, onClose, children, className, showClose, initialFocusRef }: DialogProps) {
  const ref = useRef<HTMLDivElement>(null);
  const titleId = useId();

  useEffect(() => {
    const trigger = document.activeElement as HTMLElement | null;
    (initialFocusRef?.current ?? ref.current)?.focus();
    return () => trigger?.focus();
    // Focus only on open; a later ref change must not move focus.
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
    <div className="so-dialog-backdrop">
      <div className={`so-dialog${className ? ` ${className}` : ''}`} role="dialog" aria-modal="true" aria-labelledby={titleId} tabIndex={-1} ref={ref} onKeyDown={onKeyDown}>
        {showClose ? (
          <div className="so-dialog__head">
            <h2 id={titleId} className="so-card__title">{title}</h2>
            <button type="button" className="so-dialog__close" aria-label="Close" onClick={onClose}>×</button>
          </div>
        ) : <h2 id={titleId} className="so-card__title">{title}</h2>}
        {children}
      </div>
    </div>
  );
}
