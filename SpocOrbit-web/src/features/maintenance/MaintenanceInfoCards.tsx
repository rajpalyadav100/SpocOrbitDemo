import { CalendarCheck, Clock } from '../../components/icons';
import type { MaintenanceInfo } from '../../types';
import { MAINTENANCE_CARDS as C, formatMaintenanceDuration, formatMaintenanceWindow } from './maintenanceContent';

/** FE-MNT-001 §5: Expected Downtime and Estimated Duration, from the backend's maintenance window (never hard-coded). */
export function MaintenanceInfoCards({ info, loading }: { info: MaintenanceInfo | null; loading: boolean }) {
  const pending = loading && !info;
  const windowText = formatMaintenanceWindow(info);
  const duration = formatMaintenanceDuration(info);
  const cards = [
    { title: C.downtimeTitle, icon: CalendarCheck, value: pending ? C.loading : windowText ?? C.downtimeMissing },
    { title: C.durationTitle, icon: Clock, value: pending ? C.loading : duration ?? C.durationMissing },
  ];

  return (
    <section className="so-mnt-info" aria-label="Maintenance schedule">
      <div className="so-public-container">
        <ul className="so-mnt-info__list">
          {cards.map(({ title, icon: Icon, value }) => (
            <li key={title} className="so-mnt-info__card">
              <span className="so-mnt-info__icon" aria-hidden="true">
                <Icon size={44} strokeWidth={1.8} />
              </span>
              <div>
                <h2 className="so-mnt-info__title">{title}</h2>
                <p className="so-mnt-info__value">{value}</p>
              </div>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
