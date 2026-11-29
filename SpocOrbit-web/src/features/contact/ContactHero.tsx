import { Check, Mail } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { CONTACT_HERO as H } from './contactContent';

/**
 * FE-CONTACT-001 §2: category label, heading, description and trust indicators, with the customer-support
 * illustration (chat bubble and typing indicator included) bleeding to the right edge of the hero, as in the reference.
 */
export function ContactHero() {
  return (
    <section className="so-contact-hero" aria-labelledby="so-contact-hero-title">
      <div className="so-public-container so-contact-hero__inner">
        <div className="so-contact-hero__copy">
          <p className="so-home-hero__eyebrow so-contact-hero__label">
            <Mail size={14} /> {H.label}
          </p>
          <h1 id="so-contact-hero-title" className="so-home-hero__title so-contact-hero__title">
            {H.titleLead} <span className="so-home-accent so-contact-hero__accent">{H.titleAccent}</span>
          </h1>
          <p className="so-home-hero__description so-contact-hero__description">{H.description}</p>
          <ul className="so-contact-hero__trust" aria-label="Why contact SpocOrbit">
            {H.trust.map((t) => (
              <li key={t}>
                <span className="so-contact-tick" aria-hidden="true"><Check size={12} strokeWidth={3} /></span>
                {t}
              </li>
            ))}
          </ul>
        </div>
      </div>
      <div className="so-contact-hero__visual">
        <AboutImage {...H.image} priority />
      </div>
    </section>
  );
}
