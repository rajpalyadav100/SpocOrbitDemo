import { TEAM } from './aboutContent';
import { AboutImage } from './AboutImage';

/** FE-ABOUT-001 §6: team copy on the left, four approved portraits (each image carries its slanted lavender tile) on the right. */
export function TeamSection() {
  return (
    <section className="so-home-section so-about-team" aria-labelledby="so-about-team-title">
      <div className="so-public-container so-about-team__inner">
        <div className="so-about-team__copy">
          <h2 id="so-about-team-title" className="so-about-team__title">
            <span className="so-about-team__line">{TEAM.titleLead} </span>
            <span className="so-about-team__line so-home-accent">{TEAM.titleAccent}</span>
          </h2>
          <p className="so-about-team__description">{TEAM.description}</p>
        </div>
        <ul className="so-about-team__portraits" aria-label={TEAM.groupLabel}>
          {TEAM.portraits.map((p) => (
            <li key={p.src} className="so-about-team__tile">
              <AboutImage src={p.src} alt={p.alt} width={175} height={138} className="so-about-team__photo" />
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
