import { useEffect, useRef } from 'react';
import { Outlet, useLocation } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../app/hooks';
import { closeSidebar } from '../features/ui/uiSlice';
import { verificationStatusOf } from '../features/auth/verificationMessages';
import { refreshCurrentUser } from '../features/auth/authSlice';
import { EMAIL_VERIFICATION_REQUIRED_EVENT } from '../api/client';
import { SidebarNav } from './SidebarNav';
import { Navbar } from './Navbar';
import { RenameNotice } from './RenameNotice';
import { VerificationRequiredDialog } from './VerificationRequiredDialog';
import { ErrorBoundary } from './ErrorBoundary';
import { ServerErrorPage } from '../features/servererror/ServerErrorPage';

/** The signed-in frame: plain sidebar (drawer on mobile), top navbar, scrolling content. */
export function AppShell() {
  const sidebarOpen = useAppSelector((state) => state.ui.sidebarOpen);
  const dispatch = useAppDispatch();
  const location = useLocation();

  useEffect(() => {
    dispatch(closeSidebar());
  }, [location.pathname, dispatch]);

  // AUTH-002 Screen 9 (PO decision, 2026-11-21): the whole app is blocked while the account is unverified.
  // The block follows the backend account state only. It re-reads that state when the backend refuses a feature
  // (403 AUTH.EMAIL_NOT_VERIFIED, e.g. stale state) and when the tab regains focus, so verifying in another tab
  // unblocks this one.
  const user = useAppSelector((state) => state.auth.user);
  const blocked = !!user && verificationStatusOf(user) !== 'verified';
  useEffect(() => {
    const refresh = () => void dispatch(refreshCurrentUser());
    window.addEventListener(EMAIL_VERIFICATION_REQUIRED_EVENT, refresh);
    return () => window.removeEventListener(EMAIL_VERIFICATION_REQUIRED_EVENT, refresh);
  }, [dispatch]);
  useEffect(() => {
    if (!blocked) return;
    const refresh = () => void dispatch(refreshCurrentUser());
    window.addEventListener('focus', refresh);
    return () => window.removeEventListener('focus', refresh);
  }, [blocked, dispatch]);

  // While blocked, no page is rendered (so deleting the dialog in devtools reveals nothing and no page loads data),
  // and the frame behind the dialog is inert: not clickable, focusable or read out. `inert` is set through the DOM
  // because React 18's types don't know the attribute.
  const frameRef = useRef<HTMLDivElement>(null);
  useEffect(() => {
    frameRef.current?.toggleAttribute('inert', blocked);
  }, [blocked]);

  return (
    <>
      <div
        ref={frameRef}
        className={`so-shell ${sidebarOpen ? 'so-shell--drawer-open' : ''}`.trim()}
        aria-hidden={blocked || undefined}
      >
        <SidebarNav />

        <button
          type="button"
          className="so-backdrop"
          aria-label="Close navigation"
          hidden={!sidebarOpen}
          onClick={() => dispatch(closeSidebar())}
        />

        <div className="so-main">
          <Navbar />
          <div className="so-scroll">
            <div className="so-container">
              <RenameNotice />
              {blocked ? null : (
                // FE-500-001: a page that crashes shows the 500 content inside the app frame (no marketing chrome).
                <ErrorBoundary
                  resetKey={location.pathname}
                  fallback={({ retry, failedRetries }) => <ServerErrorPage variant="app" onRetry={retry} failedRetries={failedRetries} />}
                >
                  <Outlet />
                </ErrorBoundary>
              )}
            </div>
          </div>
        </div>
      </div>
      {blocked ? <VerificationRequiredDialog /> : null}
    </>
  );
}
