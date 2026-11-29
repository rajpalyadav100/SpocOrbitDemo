import { useEffect, type ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { MAINTENANCE_EVENT } from '../../api/client';
import { MAINTENANCE_PATH } from '../../components/publicNav';
import { checkSystemStatus, maintenanceDetected } from '../ui/uiSlice';
import { isAllowedDuringMaintenance } from './maintenanceContent';

/**
 * FE-MNT-001: application-wide maintenance routing. Reads the backend status once on load and reacts to any
 * 503 SYSTEM.MAINTENANCE from the API client. While maintenance is active, every route outside the allowed public
 * pages goes to MAINTENANCE_PATH (with `?from=` for the way back); MAINTENANCE_PATH itself is allowed, so there is
 * no redirect loop. When the backend reports maintenance has ended, routing is untouched again.
 * The backend enforces maintenance on the API; this only keeps visitors out of workflows that can't work.
 */
export function MaintenanceGate({ children }: { children: ReactNode }) {
  const dispatch = useAppDispatch();
  const active = useAppSelector((s) => s.ui.maintenance.info?.active === true);
  const { pathname, search } = useLocation();

  useEffect(() => {
    void dispatch(checkSystemStatus());
    const onMaintenance = () => {
      dispatch(maintenanceDetected());
      void dispatch(checkSystemStatus());
    };
    window.addEventListener(MAINTENANCE_EVENT, onMaintenance);
    return () => window.removeEventListener(MAINTENANCE_EVENT, onMaintenance);
  }, [dispatch]);

  if (active && !isAllowedDuringMaintenance(pathname)) {
    return <Navigate to={`${MAINTENANCE_PATH}?from=${encodeURIComponent(pathname + search)}`} replace />;
  }
  return <>{children}</>;
}
