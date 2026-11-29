import { useEffect } from 'react';
import { BrowserRouter } from 'react-router-dom';
import { AppRoutes } from './routes/AppRoutes';
import { useSessionExpiry } from './hooks/useSessionExpiry';
import { useAppDispatch } from './app/hooks';
import { bootstrap } from './features/auth/authSlice';
import { ErrorBoundary } from './components/ErrorBoundary';
import { CookiePreferenceHost } from './consent/CookiePreferenceHost';

function AppInner() {
  const dispatch = useAppDispatch();
  useSessionExpiry();

  // Establish the session from the HttpOnly cookie on first load.
  useEffect(() => {
    void dispatch(bootstrap());
  }, [dispatch]);

  return (
    <>
      <AppRoutes />
      {/* FE-LEGAL-003: the single cookie preference center, shared by public and authenticated pages. */}
      <CookiePreferenceHost />
    </>
  );
}

export default function App() {
  return (
    <ErrorBoundary>
      <BrowserRouter>
        <AppInner />
      </BrowserRouter>
    </ErrorBoundary>
  );
}
