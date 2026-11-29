import { AboutImage } from '../about/AboutImage';
import { ResetPasswordCard } from './ResetPasswordCard';
import { RESET_ALMOST_DONE as D, RESET_HERO as H, RESET_IMAGE } from './resetPasswordContent';

/** FE-AUTH-RP-001 §4–7: centred heading, then the Create New Password card beside the approved illustration. */
export function ResetPasswordHero() {
  return (
    <section className="so-forgot-hero so-reset-hero" aria-labelledby="so-reset-title">
      <div className="so-public-container">
        <h1 id="so-reset-title" className="so-forgot-hero__title">
          {H.titleLead}
          <span className="so-forgot-hero__accent">{H.titleAccent}</span>
        </h1>
        <p className="so-forgot-hero__description">{H.description}</p>
        <div className="so-forgot-hero__grid">
          <ResetPasswordCard />
          <div className="so-forgot-hero__visual so-reset-hero__visual">
            <AboutImage {...RESET_IMAGE} priority className="so-reset-hero__img" />
            {/* Static helper copy from the design; the confirmed-success state is shown in the card only. */}
            <p className="so-reset-hero__done-title">{D.title}</p>
            <p className="so-reset-hero__done-text">{D.description}</p>
          </div>
        </div>
      </div>
    </section>
  );
}
