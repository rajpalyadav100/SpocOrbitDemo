import { MAINTENANCE_HAPPENING as H } from './maintenanceContent';

/** FE-MNT-001 §6: tinted panel with three columns split by vertical separators (stacked on small screens). */
export function MaintenanceHappening() {
  return (
    <section className="so-mnt-happening" aria-labelledby="so-mnt-happening-title">
      <div className="so-public-container">
        <div className="so-mnt-happening__panel">
          <h2 id="so-mnt-happening-title" className="so-mnt-happening__title">{H.title}</h2>
          <p className="so-mnt-happening__description">{H.description}</p>
          <ul className="so-mnt-happening__list">
            {H.items.map(({ title, description, icon: Icon }) => (
              <li key={title} className="so-mnt-happening__item">
                <span className="so-mnt-happening__icon" aria-hidden="true">
                  <Icon size={52} strokeWidth={1.8} />
                </span>
                <h3 className="so-mnt-happening__item-title">{title}</h3>
                <p className="so-mnt-happening__item-text">{description}</p>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
