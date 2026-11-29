import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import { ConfirmDialog } from './ConfirmDialog';

// FE-ON-011: unsaved-changes protection. The app uses <BrowserRouter>, which has no navigation blocker, so while `dirty` this
//  - asks the browser before a reload or tab close (beforeunload),
//  - catches clicks on in-app links (sidebar, breadcrumbs, back links) and asks first,
//  - lets the page wrap its own actions (tab switch, Cancel) in `confirmThen`.
// Programmatic navigation after a successful save is not intercepted.

/** `renderDialog` lets a module show its own "Discard changes?" dialog; without it the shared ConfirmDialog is used. */
export function useUnsavedGuard(dirty: boolean, renderDialog?: (p: { onConfirm: () => void; onClose: () => void }) => ReactNode): { confirmThen: (proceed: () => void) => void; dialog: ReactNode } {
  const navigate = useNavigate();
  const [pending, setPending] = useState<(() => void) | null>(null);

  useEffect(() => {
    if (!dirty) return;
    const onBeforeUnload = (e: BeforeUnloadEvent) => {
      e.preventDefault();
      e.returnValue = '';
    };
    const onClick = (e: MouseEvent) => {
      if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
      const a = (e.target as Element | null)?.closest?.('a[href]') as HTMLAnchorElement | null;
      if (!a || a.target === '_blank' || a.hasAttribute('download') || a.origin !== window.location.origin) return;
      e.preventDefault();
      e.stopPropagation();
      const to = `${a.pathname}${a.search}${a.hash}`;
      setPending(() => () => navigate(to));
    };
    window.addEventListener('beforeunload', onBeforeUnload);
    document.addEventListener('click', onClick, true);
    return () => {
      window.removeEventListener('beforeunload', onBeforeUnload);
      document.removeEventListener('click', onClick, true);
    };
  }, [dirty, navigate]);

  const confirmThen = useCallback((proceed: () => void) => (dirty ? setPending(() => proceed) : proceed()), [dirty]);

  const discard = () => { const go = pending; setPending(null); go?.(); };
  const dialog = pending ? renderDialog ? renderDialog({ onConfirm: discard, onClose: () => setPending(null) }) : (
    <ConfirmDialog title="Discard unsaved changes?" confirmLabel="Discard changes" busyLabel="Discarding…" busy={false} error={null} danger
      onConfirm={() => { const go = pending; setPending(null); go(); }} onClose={() => setPending(null)}>
      <p>You have unsaved changes. If you leave now they are lost.</p>
    </ConfirmDialog>
  ) : null;

  return { confirmThen, dialog };
}
