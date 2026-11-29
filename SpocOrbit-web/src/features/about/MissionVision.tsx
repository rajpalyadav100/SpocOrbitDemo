import { MISSION_ANCHOR, MISSION_VISION } from './aboutContent';
import { AboutDashboardIllustration } from './AboutDashboardIllustration';

/** FE-ABOUT-001 §4: dashboard illustration on the left; Our Mission and Our Vision (icon tile + copy) on the right. */
export function MissionVision() {
  return (
    <section id={MISSION_ANCHOR} className="so-home-section so-about-mission" aria-label="Our mission and vision">
      <div className="so-public-container so-about-mission__inner">
        <div className="so-about-mission__visual">
          <AboutDashboardIllustration />
        </div>
        <ul className="so-about-mission__list">
          {MISSION_VISION.map(({ title, description, icon: Icon }) => (
            <li key={title} className="so-about-mission__item">
              <span className="so-about-mission__icon" aria-hidden="true"><Icon size={30} strokeWidth={1.9} /></span>
              <div>
                <h2 className="so-about-mission__title">{title}</h2>
                <p className="so-about-mission__description">{description}</p>
              </div>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
