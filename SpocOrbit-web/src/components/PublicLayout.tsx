import { Outlet, useLocation } from 'react-router-dom';
import { PublicHeader } from './PublicHeader';
import { PublicFooter } from './PublicFooter';
import { ErrorBoundary } from './ErrorBoundary';
import { ServerErrorPage } from '../features/servererror/ServerErrorPage';

/** FE-HOME-001: layout for signed-out marketing pages. Separate from AppShell; renders without waiting for the session check. */
export function PublicLayout() {
  const { pathname } = useLocation();
  return (
    <div className="so-public">
      <a href="#main" className="so-public__skip">Skip to content</a>
      <PublicHeader />
      <main id="main" className="so-public__main" tabIndex={-1}>
        {/* FE-500-001: a page that crashes shows the branded 500 page between the shared header and footer. */}
        <ErrorBoundary
          resetKey={pathname}
          fallback={({ retry, failedRetries }) => <ServerErrorPage variant="public" onRetry={retry} failedRetries={failedRetries} />}
        >
          <Outlet />
        </ErrorBoundary>
      </main>
      <PublicFooter />
    </div>
  );
}
