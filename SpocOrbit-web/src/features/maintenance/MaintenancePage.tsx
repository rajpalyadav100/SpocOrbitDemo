import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { ChartBarsUp } from '../../components/icons';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { safeReturnPath } from '../servererror/serverErrorContent';
import { MaintenanceHero } from './MaintenanceHero';
import { MaintenanceInfoCards } from './MaintenanceInfoCards';
import { MaintenanceHappening } from './MaintenanceHappening';
import { MaintenanceActions } from './MaintenanceActions';
import { NotifyMeDialog } from './NotifyMeDialog';
import { MAINTENANCE_CTA, MAINTENANCE_CTA_UNAVAILABLE } from './maintenanceContent';
import { useSystemStatusCheck } from './useSystemStatusCheck';

/**
 * FE-MNT-001: branded maintenance page at MAINTENANCE_PATH, inside PublicLayout (shared header and footer).
 * The schedule comes from the backend status endpoint (loaded by MaintenanceGate); this page never redirects by
 * itself, so it can't loop with the gate. Registration (final CTA) stays unavailable until the backend reports
 * that maintenance has ended.
 */
export function MaintenancePage() {
  const [params] = useSearchParams();
  const [notifyOpen, setNotifyOpen] = useState(false);
  const status = useSystemStatusCheck();

  useEffect(() => {
    const meta = document.createElement('meta');
    meta.name = 'robots';
    meta.content = 'noindex';
    document.head.appendChild(meta);
    return () => meta.remove();
  }, []);

  return (
    <div className="so-home so-mkt so-mnt">
      <MaintenanceHero />
      <MaintenanceInfoCards info={status.info} loading={status.loading} />
      <MaintenanceHappening />
      <MaintenanceActions
        onNotify={() => setNotifyOpen(true)}
        onCheck={status.check}
        loading={status.loading}
        failed={status.failed}
        checked={status.checked}
        restored={status.restored}
        continueTo={safeReturnPath(params.get('from')) ?? '/'}
      />
      <FeatureFinalCta
        content={MAINTENANCE_CTA}
        icon={
          <>
            <ChartBarsUp size={60} strokeWidth={1.6} />
            <span className="so-mnt-cta__divider" />
          </>
        }
        art={<CtaGrowthArt />}
        unavailableNote={status.restored ? undefined : MAINTENANCE_CTA_UNAVAILABLE}
      />
      {notifyOpen && <NotifyMeDialog onClose={() => setNotifyOpen(false)} />}
    </div>
  );
}
