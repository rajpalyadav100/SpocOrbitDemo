import { MAINTENANCE_HERO as H } from './maintenanceContent';

/** React 18 only passes the lowercase attribute through (same approach as AboutImage). */
const HIGH_PRIORITY = { fetchpriority: 'high' };

/** FE-MNT-001 §4: centred illustration, heading (accent word in the purple gradient) and description. */
export function MaintenanceHero() {
  const art = H.illustration;
  return (
    <section className="so-mnt-hero" aria-labelledby="so-mnt-title">
      <div className="so-public-container">
        <img
          className="so-mnt-hero__art"
          src={art.src}
          width={art.width}
          height={art.height}
          alt={art.alt}
          {...HIGH_PRIORITY}
        />
        <h1 id="so-mnt-title" className="so-mnt-hero__title">
          {H.titleLead} <span className="so-mnt-hero__accent">{H.titleAccent}</span>
        </h1>
        <p className="so-mnt-hero__description">{H.description}</p>
      </div>
    </section>
  );
}
