import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { titleForPath } from '../routes/routeTitles';

/** Keeps document.title in step with the current route ("{Page} · SpocOrbit"). */
export function useDocumentTitle(): void {
  const { pathname } = useLocation();
  useEffect(() => {
    document.title = titleForPath(pathname);
  }, [pathname]);
}
